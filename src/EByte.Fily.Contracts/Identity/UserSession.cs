namespace EByte.Fily.Contracts.Identity;

/// <summary>A signed-in browser or client of a person: one session cookie.</summary>
/// <param name="Id">The session's id, kept in the session cookie (<see cref="FilyClaimTypes.SessionId"/>).</param>
/// <param name="UserId">The account the session belongs to.</param>
/// <param name="Created">When the session was first used, right after sign-in.</param>
/// <param name="LastActive">When the session was last used, to within a few minutes.</param>
/// <param name="Client">The client's description, such as the browser's User-Agent; <see langword="null"/> if it sent none.</param>
public sealed record UserSession(
    Guid Id,
    Guid UserId,
    DateTimeOffset Created,
    DateTimeOffset LastActive,
    string? Client);
