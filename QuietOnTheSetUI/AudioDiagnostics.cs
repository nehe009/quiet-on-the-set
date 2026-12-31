using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;

namespace QuietOnTheSetUI;

internal static class AudioDiagnostics
{
    private const int SampleIntervalMs = 500;

    public static int Run(DiagnosticOptions options)
    {
        try
        {
            using var output = new FileStream(options.LogPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            using var log = new StreamWriter(output) { AutoFlush = true };
            try
            {
                Collect(options, log);
                return 0;
            }
            catch (Exception exception) when (exception is not IOException and not UnauthorizedAccessException)
            {
                Write(log, new { kind = "fatal", utc = DateTimeOffset.UtcNow, hresult = FormatHResult(exception.HResult) });
                return 1;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return 1;
        }
    }

    private static void Collect(DiagnosticOptions options, StreamWriter log)
    {
        using var identity = WindowsIdentity.GetCurrent();
        using var process = Process.GetCurrentProcess();
        uint consoleSession = WTSGetActiveConsoleSessionId();
        Write(log, new
        {
            kind = "start",
            schema = 1,
            utc = DateTimeOffset.UtcNow,
            appVersion = typeof(AudioDiagnostics).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
            windowsVersion = Environment.OSVersion.Version.ToString(),
            architecture = RuntimeInformation.ProcessArchitecture.ToString(),
            session = process.SessionId,
            consoleSession = consoleSession == uint.MaxValue ? (uint?)null : consoleSession,
            interactive = Environment.UserInteractive,
            system = identity.IsSystem,
            administrator = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator),
            endpointRole = "Render/Multimedia",
            capPercent = options.Maximum,
            durationSeconds = options.Seconds,
            intervalMs = SampleIntervalMs
        });

        using var audio = new WindowsAudio(subscribeToNotifications: false);
        VolumeSetting? limit = options.Maximum is int maximum ? new VolumeSetting(maximum, LimitSource.Session) : null;
        var stopwatch = Stopwatch.StartNew();
        int sampleCount = 0;
        int endpointSamples = 0;
        int correctionSamples = 0;
        int errorSamples = 0;
        var endpoints = new HashSet<string>(StringComparer.Ordinal);
        while (stopwatch.Elapsed.TotalSeconds < options.Seconds)
        {
            var timestamp = DateTimeOffset.UtcNow;
            long elapsedMs = stopwatch.ElapsedMilliseconds;
            AudioReading? reading = audio.ReadVolume(_ => limit);
            sampleCount++;
            if (reading is { } sample)
            {
                string endpoint = DeviceReference(sample.Output.Id);
                endpoints.Add(endpoint);
                endpointSamples++;
                bool set = VolumeLimit.NeedsCorrection(sample.VolumeBefore, options.Maximum);
                if (set)
                {
                    correctionSamples++;
                }

                Write(log, new
                {
                    kind = "sample", utc = timestamp, elapsedMs, state = "available", endpoint,
                    beforePercent = Percent(sample.VolumeBefore), afterPercent = Percent(sample.Volume), set
                });
            }
            else if (audio.LastFailure is { } failure)
            {
                errorSamples++;
                Write(log, new
                {
                    kind = "sample", utc = timestamp, elapsedMs, state = "audioError",
                    operation = failure.Operation.ToString(), hresult = FormatHResult(failure.HResult),
                    endpoint = failure.OutputId is { } id ? DeviceReference(id) : null,
                    beforePercent = failure.VolumeBefore is { } before ? Percent(before) : null
                });
            }
            else
            {
                Write(log, new { kind = "sample", utc = timestamp, elapsedMs, state = "noDefaultEndpoint" });
            }

            long remainingMs = options.Seconds * 1000L - stopwatch.ElapsedMilliseconds;
            if (remainingMs > 0)
            {
                Thread.Sleep((int)Math.Min(remainingMs, SampleIntervalMs));
            }
        }

        Write(log, new
        {
            kind = "complete", utc = DateTimeOffset.UtcNow, sampleCount, endpointSamples,
            correctionSamples, errorSamples, distinctEndpoints = endpoints.Count
        });
    }

    private static void Write<T>(StreamWriter log, T record) => log.WriteLine(JsonSerializer.Serialize(record));

    private static double? Percent(float level) => float.IsFinite(level) ? Math.Round(level * 100d, 3) : null;

    private static string DeviceReference(string id) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id.ToUpperInvariant())))[..24];

    private static string FormatHResult(int hresult) => $"0x{hresult:X8}";

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint WTSGetActiveConsoleSessionId();
}
