using System.Diagnostics;
using System.ServiceProcess;

namespace QuietOnTheSetUI;

internal sealed class ManagedAudioService : ServiceBase
{
    private const int SampleIntervalMs = 100;
    private const int IdleAudioIntervalMs = 500;
    private const float EndpointRoundingTolerance = 0.000005f;
    private readonly AutoResetEvent wakeWorker = new(false);
    private readonly object audioGate = new();
    private readonly DiagnosticLog diagnostics;
    private readonly AudioTrace audioTrace;
    private Thread? worker;
    private Preferences policy = new();
    private bool paused;
    private volatile bool stopping;
    private Guid? loadedRevision;
    private Guid? publishedRevision;
    private long retryRevisionAfter;
    private bool maximumKnown;
    private int? publishedMaximum;
    private long retryMaximumAfter;

    public const string Name = "QuietOnTheSetManaged";

    public ManagedAudioService()
    {
        diagnostics = new DiagnosticLog(ManagedPolicyStore.ServiceLogPath, "service", ManagedPolicyStore.ProtectLogDirectory);
        audioTrace = new AudioTrace(diagnostics);
        ServiceName = Name;
        CanStop = true;
        CanShutdown = true;
        CanPauseAndContinue = true;
    }

    protected override void OnStart(string[] args)
    {
        ManagedAudioPolicy initial = ManagedPolicyStore.Read();
        policy = initial.ToPreferences();
        loadedRevision = initial.Revision;
        diagnostics.Configure(policy.Diagnostics);
        audioTrace.Reset();
        diagnostics.Write("serviceStarted", new { maximumPercent = policy.Maximum });
        paused = false;
        maximumKnown = false;
        publishedRevision = null;
        retryRevisionAfter = retryMaximumAfter = 0;
        stopping = false;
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
            diagnostics.Write("servicePaused");
        }
        wakeWorker.Set();
    }

    protected override void OnContinue()
    {
        lock (audioGate)
        {
            paused = false;
            audioTrace.Reset();
            diagnostics.Write("serviceResumed");
        }
        wakeWorker.Set();
    }

    protected override void OnCustomCommand(int command)
    {
        if (command != ManagedServiceControl.ReloadPolicyCommand)
        {
            return;
        }

        try
        {
            lock (audioGate)
            {
                if (stopping) return;
                ManagedAudioPolicy updated = ManagedPolicyStore.Read();
                if (updated.Revision.HasValue && updated.Revision == loadedRevision) return;

                policy = updated.ToPreferences();
                loadedRevision = updated.Revision;
                retryRevisionAfter = 0;
                diagnostics.Configure(policy.Diagnostics);
                audioTrace.Reset();
                diagnostics.Write("policyReloaded", new { maximumPercent = policy.Maximum });
            }
            wakeWorker.Set();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or
            System.Security.SecurityException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException)
        {
            diagnostics.Write("policyReloadFailed", new { hresult = $"0x{exception.HResult:X8}" });
        }
    }

    private void StopWorker()
    {
        stopping = true;
        wakeWorker.Set();
        if (worker is not null && !worker.Join(TimeSpan.FromSeconds(10)))
        {
            // A stuck Core Audio call must not block the Service Control Manager indefinitely.
            Environment.Exit(1);
        }

        worker = null;
        retryMaximumAfter = 0;
        TryPublishMaximum(null, Environment.TickCount64);
        diagnostics.Write("serviceStopped");
    }

    private void Enforce()
    {
        try
        {
            using var audio = new WindowsAudio(subscribeToNotifications: false, correctionTolerance: EndpointRoundingTolerance,
                endpointProbeIntervalMs: IdleAudioIntervalMs);
            Func<string, VolumeSetting?> resolveLimit = outputId => policy.ResolveLimit(outputId, policy.Maximum, false,
                TimeOnly.FromDateTime(DateTime.Now));
            while (!stopping)
            {
                int delay;
                lock (audioGate)
                {
                    if (stopping) break;

                    int? maximum = null;
                    if (!paused)
                    {
                        AudioReading? reading = audio.ReadVolume(resolveLimit);
                        audioTrace.Observe(reading, audio.LastFailure);
                        maximum = reading?.AppliedLimit?.Maximum;
                    }

                    long now = Environment.TickCount64;
                    bool maximumPublished = TryPublishMaximum(maximum, now);
                    bool revisionPublished = TryPublishRevision(now);
                    if (paused)
                    {
                        delay = maximumPublished && revisionPublished ? Timeout.Infinite : 1000;
                    }
                    else
                    {
                        delay = maximum.HasValue ? SampleIntervalMs : IdleAudioIntervalMs;
                    }
                }
                wakeWorker.WaitOne(delay);
            }
        }
        catch (Exception exception)
        {
            try
            {
                diagnostics.Write("serviceFailure", new { hresult = $"0x{exception.HResult:X8}" });
                diagnostics.Dispose();
                EventLog.WriteEntry($"Managed audio worker failed (0x{exception.HResult:X8}).", EventLogEntryType.Error);
            }
            finally
            {
                // Report an unexpected exit so the SCM can apply the configured recovery policy.
                Environment.Exit(1);
            }
        }
    }

    private bool TryPublishMaximum(int? maximum, long now)
    {
        if (maximumKnown && maximum == publishedMaximum) return true;
        if (now < retryMaximumAfter) return false;

        try
        {
            ManagedServiceControl.PublishMaximum(maximum);
            publishedMaximum = maximum;
            maximumKnown = true;
            return true;
        }
        catch (Exception exception) when (ManagedServiceControl.IsStatusWriteError(exception))
        {
            retryMaximumAfter = now + 1000;
            Debug.WriteLine(exception);
            return false;
        }
    }

    private bool TryPublishRevision(long now)
    {
        if (loadedRevision is not Guid revision || revision == publishedRevision) return true;
        if (now < retryRevisionAfter) return false;

        try
        {
            ManagedServiceControl.PublishPolicyRevision(revision);
            publishedRevision = revision;
            return true;
        }
        catch (Exception exception) when (ManagedServiceControl.IsStatusWriteError(exception))
        {
            retryRevisionAfter = now + 1000;
            Debug.WriteLine(exception);
            return false;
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

            wakeWorker.Dispose();
            diagnostics.Dispose();
        }

        base.Dispose(disposing);
    }
}
