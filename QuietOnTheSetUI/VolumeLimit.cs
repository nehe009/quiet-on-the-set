namespace QuietOnTheSetUI;

internal static class VolumeLimit
{
    public static bool NeedsCorrection(float volume, int? maximum) =>
        maximum is int percentage && volume > percentage / 100f;
}
