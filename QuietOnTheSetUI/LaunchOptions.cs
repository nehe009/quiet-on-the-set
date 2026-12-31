using System.Globalization;

namespace QuietOnTheSetUI;

internal sealed record LaunchOptions(bool Lock, bool Minimize, bool Quiet, int? Maximum)
{
    public static LaunchOptions Parse(IEnumerable<string> args)
    {
        bool locked = false;
        bool minimized = false;
        bool quiet = false;
        int? maximum = null;

        foreach (string arg in args)
        {
            var option = arg.TrimStart('-', '/').ToLowerInvariant();
            switch (option)
            {
                case "lock":
                    locked = true;
                    break;
                case "min":
                    minimized = true;
                    break;
                case "quiet":
                    quiet = true;
                    break;
                default:
                    if (option.StartsWith("maxvol=", StringComparison.Ordinal) &&
                        int.TryParse(option.AsSpan(7), NumberStyles.None, CultureInfo.InvariantCulture, out int value))
                    {
                        maximum = Math.Min(value, 100);
                    }
                    break;
            }
        }

        return new LaunchOptions(locked, minimized, quiet, maximum);
    }
}
