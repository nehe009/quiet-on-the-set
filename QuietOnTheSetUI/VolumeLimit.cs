namespace QuietOnTheSetUI;

internal enum LimitSource { General, Device, Session, Schedule }

internal readonly record struct VolumeSetting(int Maximum, LimitSource Source, DayPart? Period = null);

internal static class VolumeLimit
{
    public static bool NeedsCorrection(float volume, int? maximum, float tolerance = 0f) =>
        maximum is int percentage && volume > percentage / 100f + (percentage == 0 ? 0f : tolerance);
}
