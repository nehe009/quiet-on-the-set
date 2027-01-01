using System.Diagnostics;
using System.ServiceProcess;

namespace QuietOnTheSetUI;

internal sealed class ManagedAudioService : ServiceBase
{
    private const int SampleIntervalMs = 100;
    private const float EndpointRoundingTolerance = 0.000005f;
    private readonly ManualResetEventSlim stopping = new();
    private Thread? worker;

    public const string Name = "QuietOnTheSetManaged";

    public ManagedAudioService()
    {
        ServiceName = Name;
        CanStop = true;
        CanShutdown = true;
    }

    protected override void OnStart(string[] args)
    {
        ManagedAudioPolicy policy = ManagedPolicyStore.Read();
        stopping.Reset();
        var thread = new Thread(() => Enforce(policy.MaximumPercent))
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

    private void StopWorker()
    {
        stopping.Set();
        if (worker is not null && !worker.Join(TimeSpan.FromSeconds(10)))
        {
            // A stuck Core Audio call must not block the Service Control Manager indefinitely.
            Environment.Exit(1);
        }

        worker = null;
    }

    private void Enforce(int maximum)
    {
        try
        {
            using var audio = new WindowsAudio(subscribeToNotifications: false, correctionTolerance: EndpointRoundingTolerance);
            VolumeSetting? limit = new VolumeSetting(maximum, LimitSource.General);
            Func<string, VolumeSetting?> resolveLimit = _ => limit;
            while (!stopping.IsSet)
            {
                audio.ReadVolume(resolveLimit);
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
