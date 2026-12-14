namespace EByte.Fily.Host.Tests;

/// <summary>The signed-in person as <c>/api/me</c> returns it.</summary>
/// <param name="Subject">The identity provider's id of the person.</param>
/// <param name="Name">The name to show.</param>
/// <param name="Email">The email address.</param>
internal sealed record CurrentUserDto(string Subject, string Name, string? Email);
