namespace EByte.Fily.Contracts.Messaging;

/// <summary>An event that <see cref="IEventBus"/> delivers.</summary>
/// <param name="Topic">The topic it was published on.</param>
/// <param name="Payload">Its data as JSON text.</param>
public sealed record EventMessage(string Topic, string Payload);
