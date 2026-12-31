namespace QuietOnTheSetUI;

internal sealed record ScheduledPeriod(bool Enabled, TimeOnly Start, TimeOnly End, int Maximum)
{
    public bool Includes(TimeOnly time) => Enabled && Start != End && (Start < End
        ? time >= Start && time < End
        : time >= Start || time < End);

    public bool Overlaps(ScheduledPeriod other) => Enabled && other.Enabled &&
        Start != End && other.Start != other.End && (Includes(other.Start) || other.Includes(Start));
}

internal enum DayPart { Morning, Afternoon, Night }

internal sealed record DailySchedule(ScheduledPeriod? Morning, ScheduledPeriod? Afternoon, ScheduledPeriod? Night)
{
    public static DailySchedule Default { get; } = new(
        new ScheduledPeriod(false, new TimeOnly(6, 0), new TimeOnly(12, 0), 100),
        new ScheduledPeriod(false, new TimeOnly(12, 0), new TimeOnly(22, 0), 100),
        new ScheduledPeriod(false, new TimeOnly(22, 0), new TimeOnly(6, 0), 100));

    public VolumeSetting Apply(VolumeSetting limit, TimeOnly localTime)
    {
        limit = ApplyPeriod(limit, Morning, DayPart.Morning, localTime);
        limit = ApplyPeriod(limit, Afternoon, DayPart.Afternoon, localTime);
        return ApplyPeriod(limit, Night, DayPart.Night, localTime);
    }

    private static VolumeSetting ApplyPeriod(VolumeSetting limit, ScheduledPeriod? period, DayPart part, TimeOnly localTime)
    {
        if (period is not null && period.Includes(localTime))
        {
            int maximum = Math.Clamp(period.Maximum, 0, 100);
            if (maximum < limit.Maximum || (maximum == limit.Maximum && limit.Source != LimitSource.Schedule))
            {
                return new VolumeSetting(maximum, LimitSource.Schedule, part);
            }
        }

        return limit;
    }
}
