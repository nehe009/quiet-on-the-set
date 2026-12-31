namespace QuietOnTheSetUI;

internal enum LimitSource { General, Device, Session }

internal readonly record struct VolumeSetting(int Maximum, LimitSource Source);

internal static class VolumeLimit
{
    public static bool NeedsCorrection(float volume, int? maximum) =>
        maximum is int percentage && volume > percentage / 100f;
}
