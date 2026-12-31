namespace QuietOnTheSetUI;

internal static class StartupCommand
{
    public static string Format(string executable, string? managedEntryPoint) => managedEntryPoint is null
        ? $"\"{executable}\""
        : $"\"{executable}\" \"{managedEntryPoint}\"";

    public static bool Matches(string? registered, string executable, string? managedEntryPoint)
    {
        string? command = registered?.Trim();
        return string.Equals(command, Format(executable, managedEntryPoint), StringComparison.OrdinalIgnoreCase)
            // The previous application wrote the full executable path without quotes.
            || (managedEntryPoint is null && string.Equals(command, executable, StringComparison.OrdinalIgnoreCase));
    }
}
