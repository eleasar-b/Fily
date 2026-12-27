namespace EByte.Fily.Host.Messaging;

/// <summary>What <see cref="ClientEvents"/> sends over the event bus.</summary>
/// <param name="Name">The event's name.</param>
/// <param name="UserIds">The accounts whose tabs get it.</param>
internal sealed record ClientEvent(string Name, IReadOnlyCollection<Guid> UserIds);
