using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuietOnTheSetUI;

internal sealed record ManagedAudioPolicy([property: JsonPropertyName("maximumPercent"), JsonRequired] int MaximumPercent)
{
    public const int InitialMaximum = 25;

    public static ManagedAudioPolicy Parse(string json)
    {
        var policy = JsonSerializer.Deserialize<ManagedAudioPolicy>(json);
        return policy is { MaximumPercent: >= 0 and <= 100 }
            ? policy
            : throw new JsonException("The managed policy must contain a maximumPercent from 0 to 100.");
    }
}
