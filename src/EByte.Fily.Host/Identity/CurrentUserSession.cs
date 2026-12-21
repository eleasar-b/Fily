namespace EByte.Fily.Host.Identity;

/// <summary>One of the signed-in person's sessions, as My account lists it.</summary>
/// <param name="Id">The session's id, to end it with <c>DELETE /api/me/sessions/{id}</c>.</param>
/// <param name="Created">When the session signed in.</param>
/// <param name="LastActive">When the session was last used, to within a few minutes.</param>
/// <param name="Client">The client's User-Agent, if it sent one.</param>
/// <param name="IsCurrent">Whether it is the session of the request: this browser.</param>
internal sealed record CurrentUserSession(Guid Id, DateTimeOffset Created, DateTimeOffset LastActive, string? Client, bool IsCurrent);
