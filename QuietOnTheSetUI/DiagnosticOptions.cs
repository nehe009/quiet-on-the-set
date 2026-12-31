using System.Globalization;

namespace QuietOnTheSetUI;

internal sealed record DiagnosticOptions(string LogPath, int Seconds, int? Maximum)
{
    public const string Switch = "--diagnose-audio";

    public static int FindSwitch(string[] args) =>
        Array.FindIndex(args, argument => string.Equals(argument, Switch, StringComparison.OrdinalIgnoreCase));

    public static DiagnosticOptions? Parse(string[] args)
    {
        int diagnosticIndex = FindSwitch(args);
        if (diagnosticIndex < 0 || diagnosticIndex == args.Length - 1)
        {
            return null;
        }

        string path = args[diagnosticIndex + 1];
        if (string.IsNullOrWhiteSpace(path) || path.StartsWith("--", StringComparison.Ordinal))
        {
            return null;
        }

        int? seconds = null;
        int? maximum = null;
        for (int index = 0; index < args.Length; index++)
        {
            if (index == diagnosticIndex)
            {
                index++;
                continue;
            }

            string argument = args[index];
            int separator = argument.IndexOf('=');
            if (separator < 0 || !int.TryParse(argument.AsSpan(separator + 1), NumberStyles.None,
                    CultureInfo.InvariantCulture, out int value))
            {
                return null;
            }

            switch (argument[..separator].ToLowerInvariant())
            {
                case "--seconds" when seconds is null && value is >= 5 and <= 180:
                    seconds = value;
                    break;
                case "--cap" when maximum is null && value is >= 0 and <= 100:
                    maximum = value;
                    break;
                default:
                    return null;
            }
        }

        return new DiagnosticOptions(path, seconds ?? 45, maximum);
    }
}
