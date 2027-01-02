using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuietOnTheSetUI;

internal sealed record ManagedAudioPolicy(
    [property: JsonPropertyName("maximumPercent"), JsonRequired] int MaximumPercent,
    [property: JsonPropertyName("deviceMaximums")] Dictionary<string, int>? DeviceMaximums = null,
    [property: JsonPropertyName("schedule")] DailySchedule? Schedule = null,
    [property: JsonPropertyName("diagnostics")] DiagnosticLevel Diagnostics = DiagnosticLevel.Off,
    [property: JsonPropertyName("revision"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? Revision = null)
{
    public const int InitialMaximum = 25;

    public static ManagedAudioPolicy Parse(string json)
    {
        var policy = JsonSerializer.Deserialize<ManagedAudioPolicy>(json);
        if (policy is not { MaximumPercent: >= 0 and <= 100 } ||
            policy.DeviceMaximums?.Any(entry => string.IsNullOrWhiteSpace(entry.Key) || entry.Value is < 0 or > 100) == true)
        {
            throw new JsonException("Managed volume limits must be between 0 and 100.");
        }

        if (!Enum.IsDefined(policy.Diagnostics))
        {
            throw new JsonException("The managed diagnostic logging level is invalid.");
        }

        ScheduledPeriod?[] periods = [policy.Schedule?.Morning, policy.Schedule?.Afternoon, policy.Schedule?.Night];
        var active = periods.OfType<ScheduledPeriod>().Where(period => period.Enabled).ToArray();
        for (int i = 0; i < active.Length; i++)
        {
            ScheduledPeriod period = active[i];
            if (period.Start == period.End || period.Maximum is < 0 or > 100 || active.Skip(i + 1).Any(period.Overlaps))
            {
                throw new JsonException("The managed schedule contains invalid or overlapping periods.");
            }
        }

        return policy;
    }

    public Preferences ToPreferences() => new(Maximum: MaximumPercent, DeviceMaximums: DeviceMaximums, Schedule: Schedule,
        Diagnostics: Diagnostics);
}
