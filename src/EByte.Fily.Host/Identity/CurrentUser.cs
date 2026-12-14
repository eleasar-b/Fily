namespace EByte.Fily.Host.Identity;

/// <summary>The signed-in person, as the web UI shows them.</summary>
/// <param name="Id">Fily's id of the person's account.</param>
/// <param name="Subject">The identity provider's id of the person.</param>
/// <param name="Name">The name to show.</param>
/// <param name="Email">The email address, if the identity provider gives one.</param>
/// <param name="IsAdmin">Whether the person administers Fily.</param>
internal sealed record CurrentUser(Guid Id, string Subject, string Name, string? Email, bool IsAdmin);
