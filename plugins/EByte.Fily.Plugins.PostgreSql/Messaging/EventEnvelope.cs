using System.Text;
using System.Text.Json;
using EByte.Fily.Contracts.Messaging;

namespace EByte.Fily.Plugins.PostgreSql.Messaging;

/// <summary>
/// The text of a notification on the bus's channel: <c>{"topic":"…","payload":…}</c>, with the
/// payload as raw JSON.
/// </summary>
internal static class EventEnvelope
{
    /// <summary>Writes the notification text of an event.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload, valid JSON.</param>
    /// <returns>The notification text.</returns>
    public static string Write(string topic, string payload)
    {
        using var memoryStream = new MemoryStream();
        using (var utf8JsonWriter = new Utf8JsonWriter(memoryStream))
        {
            utf8JsonWriter.WriteStartObject();
            utf8JsonWriter.WriteString("topic", topic);
            utf8JsonWriter.WritePropertyName("payload");
            utf8JsonWriter.WriteRawValue(payload);
            utf8JsonWriter.WriteEndObject();
        }

        return Encoding.UTF8.GetString(memoryStream.ToArray());
    }

    /// <summary>Reads an event from a notification text.</summary>
    /// <param name="text">The notification text.</param>
    /// <returns>The event, or <see langword="null"/> if the text is not an envelope.</returns>
    public static EventMessage? Read(string text)
    {
        try
        {
            using var jsonDocument = JsonDocument.Parse(text);
            var root = jsonDocument.RootElement;
            return root.TryGetProperty("topic", out var topic) && topic.ValueKind == JsonValueKind.String
                && root.TryGetProperty("payload", out var payload)
                ? new EventMessage(topic.GetString()!, payload.GetRawText())
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
