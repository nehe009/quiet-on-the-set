using System.Diagnostics;
using System.ServiceProcess;

namespace QuietOnTheSetUI;

internal sealed class ManagedAudioService : ServiceBase
{
    private const int SampleIntervalMs = 100;
    private const float EndpointRoundingTolerance = 0.000005f;
    private readonly ManualResetEventSlim stopping = new();
    private readonly object audioGate = new();
    private Thread? worker;
    private Preferences policy = new();
    private bool paused;
    private int? publishedMaximum;

    public const string Name = "QuietOnTheSetManaged";

    public ManagedAudioService()
    {
        ServiceName = Name;
        CanStop = true;
        CanShutdown = true;
        CanPauseAndContinue = true;
    }

    protected override void OnStart(string[] args)
    {
        policy = ManagedPolicyStore.Read().ToPreferences();
        paused = false;
        Publish(null);
        stopping.Reset();
        var thread = new Thread(Enforce)
        {
            IsBackground = true,
            Name = "Quiet on the Set managed audio"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        worker = thread;
    }

    protected override void OnStop() => StopWorker();

    protected override void OnShutdown() => StopWorker();

    protected override void OnPause()
    {
        lock (audioGate)
        {
            paused = true;
            Publish(null);
        }
    }

    protected override void OnContinue()
    {
        lock (audioGate)
        {
            paused = false;
        }
    }

    protected override void OnCustomCommand(int command)
    {
        if (command == ManagedServiceControl.ReloadPolicyCommand)
        {
            Preferences updated = ManagedPolicyStore.Read().ToPreferences();
            lock (audioGate)
            {
                policy = updated;
            }
        }
    }

    private void StopWorker()
    {
        stopping.Set();
        if (worker is not null && !worker.Join(TimeSpan.FromSeconds(10)))
        {
            // A stuck Core Audio call must not block the Service Control Manager indefinitely.
            Environment.Exit(1);
        }

        worker = null;
        Publish(null);
    }

    private void Enforce()
    {
        try
        {
            using var audio = new WindowsAudio(subscribeToNotifications: false, correctionTolerance: EndpointRoundingTolerance);
            Func<string, VolumeSetting?> resolveLimit = outputId => policy.ResolveLimit(outputId, policy.Maximum, false,
                TimeOnly.FromDateTime(DateTime.Now));
            while (!stopping.IsSet)
            {
                lock (audioGate)
                {
                    if (!paused && !stopping.IsSet)
                    {
                        int? maximum = audio.ReadVolume(resolveLimit)?.AppliedLimit?.Maximum;
                        if (maximum != publishedMaximum)
                        {
                            Publish(maximum);
                        }
                    }
                }
                stopping.Wait(SampleIntervalMs);
            }
        }
        catch (Exception exception)
        {
            try
            {
                EventLog.WriteEntry($"Managed audio worker failed (0x{exception.HResult:X8}).", EventLogEntryType.Error);
            }
            finally
            {
                // Report an unexpected exit so the SCM can apply the configured recovery policy.
                Environment.Exit(1);
            }
        }
    }

    private void Publish(int? maximum)
    {
        publishedMaximum = maximum;
        try
        {
            ManagedServiceControl.PublishMaximum(maximum);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Debug.WriteLine(exception);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (worker is not null)
            {
                StopWorker();
            }

            stopping.Dispose();
        }

        base.Dispose(disposing);
    }
}
