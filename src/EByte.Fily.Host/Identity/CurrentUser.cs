namespace EByte.Fily.Host.Identity;

/// <summary>The signed-in person, as the web UI shows them.</summary>
/// <param name="Subject">The identity provider's id of the person.</param>
/// <param name="Name">The name to show.</param>
/// <param name="Email">The email address, if the identity provider gives one.</param>
internal sealed record CurrentUser(string Subject, string Name, string? Email);
