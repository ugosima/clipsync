using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClipSyncTray;

/// <summary>
/// Wire format for clipboard sync messages. Must stay structurally identical
/// to the Android side's ClipMessage (same field names, same JSON shape) -
/// both ends parse with simple property names, no custom converters needed.
/// </summary>
public class ClipMessage
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "clip";

    [JsonPropertyName("content")]
    public string Content { get; set; } = "";

    [JsonPropertyName("origin")]
    public string Origin { get; set; } = "laptop";

    [JsonPropertyName("timestamp")]
    public long Timestamp { get; set; }

    public string ToJson()
    {
        return JsonSerializer.Serialize(this);
    }

    public static ClipMessage? FromJson(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        try
        {
            return JsonSerializer.Deserialize<ClipMessage>(line);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static ClipMessage Clip(string content)
    {
        return new ClipMessage
        {
            Type = "clip",
            Content = content,
            Origin = "laptop",
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };
    }

    public static ClipMessage Ping()
    {
        return new ClipMessage
        {
            Type = "ping",
            Content = "",
            Origin = "laptop",
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };
    }
}
