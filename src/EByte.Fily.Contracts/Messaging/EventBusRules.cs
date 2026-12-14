using System.Text;
using System.Text.Json;

namespace EByte.Fily.Contracts.Messaging;

/// <summary>
/// The limits every <see cref="IEventBus"/> enforces, chosen so that every transport can carry them:
/// PostgreSQL's NOTIFY takes less than 8000 bytes, and topics are valid NATS subjects.
/// </summary>
public static class EventBusRules
{
    /// <summary>The largest payload, in bytes of UTF-8.</summary>
    public const int MaxPayloadBytes = 4096;

    /// <summary>The longest topic, in characters.</summary>
    public const int MaxTopicLength = 128;

    /// <summary>Throws if <paramref name="topic"/> is not a valid topic.</summary>
    /// <param name="topic">The topic.</param>
    /// <exception cref="ArgumentException">It is empty, too long, or not lowercase tokens of <c>a-z</c>, <c>0-9</c> and <c>-</c> separated by dots.</exception>
    public static void ThrowIfInvalidTopic(string topic)
    {
        ArgumentNullException.ThrowIfNull(topic);
        if (topic.Length is 0 or > MaxTopicLength
            || topic.Split('.').Any(token => token.Length == 0 || !token.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-')))
        {
            throw new ArgumentException(
                $"The event topic '{topic}' is invalid: use at most {MaxTopicLength} characters, lowercase tokens of a-z, 0-9 and '-', separated by dots, such as 'settings.changed'.",
                nameof(topic));
        }
    }

    /// <summary>Throws if <paramref name="payload"/> is not JSON or is too large.</summary>
    /// <param name="payload">The payload.</param>
    /// <exception cref="ArgumentException">It is larger than <see cref="MaxPayloadBytes"/> or not valid JSON.</exception>
    public static void ThrowIfInvalidPayload(string payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        var payloadBytes = Encoding.UTF8.GetByteCount(payload);
        if (payloadBytes > MaxPayloadBytes)
        {
            throw new ArgumentException(
                $"The event payload has {payloadBytes} bytes, but the event bus takes at most {MaxPayloadBytes}. Send an id or a version instead and let subscribers load the data.",
                nameof(payload));
        }

        try
        {
            using var jsonDocument = JsonDocument.Parse(payload);
        }
        catch (JsonException ex)
        {
            throw new ArgumentException($"The event payload is not valid JSON: {ex.Message}", nameof(payload), ex);
        }
    }
}
