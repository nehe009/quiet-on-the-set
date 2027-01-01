namespace QuietOnTheSetUI;

internal sealed class AudioTrace(DiagnosticLog log)
{
    private string? lastEndpoint;
    private VolumeSetting? lastLimit;
    private (AudioOperation Operation, int Code)? lastFailure;
    private bool observed;
    private long nextSample;
    private long nextCorrection;

    public void Reset()
    {
        observed = false;
        nextSample = nextCorrection = 0;
    }

    public void Observe(AudioReading? reading, AudioFailure? failure)
    {
        if (log.Level == DiagnosticLevel.Off)
        {
            return;
        }

        string? id = reading?.Output.Id ?? failure?.OutputId;
        var limit = reading?.AppliedLimit;
        (AudioOperation, int)? error = failure is { } problem ? (problem.Operation, problem.HResult) : null;
        if (!observed || id != lastEndpoint || limit != lastLimit || error != lastFailure)
        {
            log.Write("audioState", new
            {
                state = failure is not null ? "audioError" : reading is null ? "noDefaultEndpoint" : "available",
                endpoint = Reference(id),
                operation = failure?.Operation.ToString(),
                hresult = failure is { } issue ? $"0x{issue.HResult:X8}" : null,
                beforePercent = failure?.VolumeBefore is { } before ? AudioDiagnostics.Percent(before) : null,
                maximumPercent = limit?.Maximum,
                source = limit?.Source.ToString(),
                period = limit?.Period?.ToString()
            });
            observed = true;
            lastEndpoint = id;
            lastLimit = limit;
            lastFailure = error;
            nextCorrection = 0;
        }

        if (reading is not { } sample)
        {
            return;
        }

        long now = Environment.TickCount64;
        bool correction = sample.CorrectionAttempted && now >= nextCorrection;
        if (correction || (log.Level == DiagnosticLevel.Detailed && now >= nextSample))
        {
            log.Write(correction ? "volumeCorrection" : "volumeSample", new
            {
                endpoint = Reference(sample.Output.Id),
                beforePercent = AudioDiagnostics.Percent(sample.VolumeBefore),
                afterPercent = AudioDiagnostics.Percent(sample.Volume),
                maximumPercent = sample.AppliedLimit?.Maximum,
                attempted = sample.CorrectionAttempted
            });
            nextSample = now + 1000;
            if (correction) nextCorrection = now + 1000;
        }
    }

    private static string? Reference(string? id) => id is null ? null : AudioDiagnostics.DeviceReference(id);
}
