namespace EByte.Fily.Host.Identity;

/// <summary>One of the signed-in person's sessions, as My account lists it. The session's id stays on the server.</summary>
/// <param name="Created">When the session signed in.</param>
/// <param name="LastActive">When the session was last used, to within a few minutes.</param>
/// <param name="Client">The client's User-Agent, if it sent one.</param>
/// <param name="IsCurrent">Whether it is the session of the request: this browser.</param>
internal sealed record CurrentUserSession(DateTimeOffset Created, DateTimeOffset LastActive, string? Client, bool IsCurrent);
