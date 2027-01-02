using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace QuietOnTheSetUI;

internal enum DiagnosticLevel { Off, Events, Detailed }

internal sealed class DiagnosticLog(string path, string context, Func<IDisposable>? protectDirectory = null, long maximumBytes = 512 * 1024)
    : IDisposable
{
    private Channel<LogEntry>? entries;
    private Task? writer;
    private bool disposed;
    private volatile bool hasWriteError;

    public DiagnosticLevel Level { get; private set; }
    public bool HasWriteError => hasWriteError;

    public void Configure(DiagnosticLevel requested)
    {
        DiagnosticLevel level = Enum.IsDefined(requested) ? requested : DiagnosticLevel.Off;
        if (disposed || level == Level)
        {
            return;
        }

        if (level == DiagnosticLevel.Off)
        {
            Write("loggingStopped");
            hasWriteError = false;
        }

        Level = level;
        if (level != DiagnosticLevel.Off)
        {
            if (entries is null)
            {
                var channel = Channel.CreateBounded<LogEntry>(new BoundedChannelOptions(128)
                {
                    SingleReader = true,
                    FullMode = BoundedChannelFullMode.DropOldest
                });
                entries = channel;
                writer = Task.Run(() => WriteAsync(channel.Reader));
            }
            Write("loggingConfigured", new { level = level.ToString(), windowsVersion = Environment.OSVersion.Version.ToString() });
        }
    }

    public void Write(string kind, object? details = null)
    {
        if (!disposed && Level != DiagnosticLevel.Off)
        {
            entries?.Writer.TryWrite(new LogEntry(DateTimeOffset.UtcNow, context, kind, details));
        }
    }

    private async Task WriteAsync(ChannelReader<LogEntry> reader)
    {
        long retryAfter = 0;
        await foreach (LogEntry entry in reader.ReadAllAsync().ConfigureAwait(false))
        {
            if (Environment.TickCount64 < retryAfter)
            {
                continue;
            }

            try
            {
                string line = JsonSerializer.Serialize(entry, JsonSerializerOptions.Web) + Environment.NewLine;
                using var guard = protectDirectory?.Invoke();
                if (protectDirectory is null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                }

                var file = new FileInfo(path);
                if (file.Exists && file.Length + Encoding.UTF8.GetByteCount(line) > maximumBytes)
                {
                    File.Move(path, Path.ChangeExtension(path, ".previous.jsonl"), overwrite: true);
                }

                // Readers can open the current log between writes.
                File.AppendAllText(path, line);
                hasWriteError = false;
                retryAfter = 0;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or
                System.Security.SecurityException or System.ComponentModel.Win32Exception or JsonException or NotSupportedException)
            {
                hasWriteError = true;
                retryAfter = Environment.TickCount64 + 10000;
                Debug.WriteLine(exception.GetType().Name);
            }
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        entries?.Writer.TryComplete();
        // Logging must not prolong an ordinary process or service stop.
        try
        {
            writer?.Wait(TimeSpan.FromMilliseconds(500));
        }
        catch (AggregateException)
        {
            hasWriteError = true;
        }
    }

    private sealed record LogEntry(DateTimeOffset Utc, string Context, string Kind, object? Details);
}
