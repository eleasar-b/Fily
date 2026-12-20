namespace EByte.Fily.Host.Tests;

/// <summary>A session as <c>/api/me</c> lists it.</summary>
/// <param name="Id">The session's id.</param>
/// <param name="Created">When the session signed in.</param>
/// <param name="LastActive">When the session was last used.</param>
/// <param name="Client">The client's User-Agent.</param>
/// <param name="IsCurrent">Whether it is the session of the request.</param>
internal sealed record CurrentUserSessionContract(Guid Id, DateTimeOffset Created, DateTimeOffset LastActive, string? Client, bool IsCurrent);
