using System.Globalization;

namespace QuietOnTheSetUI;

internal sealed record DiagnosticOptions(string LogPath, int Seconds, int? Maximum)
{
    public const string Switch = "--diagnose-audio";

    public static DiagnosticOptions? Parse(string[] args)
    {
        if (args.Length < 2 || !string.Equals(args[0], Switch, StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(args[1]) || args[1].StartsWith("--", StringComparison.Ordinal))
        {
            return null;
        }

        int? seconds = null;
        int? maximum = null;
        foreach (string argument in args.Skip(2))
        {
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

        return new DiagnosticOptions(args[1], seconds ?? 45, maximum);
    }
}
