namespace EByte.Fily.Host.Tests;

/// <summary>The signed-in person as <c>/api/me</c> returns it.</summary>
/// <param name="Id">Fily's id of the account.</param>
/// <param name="Subject">The identity provider's id of the person.</param>
/// <param name="Name">The name to show.</param>
/// <param name="Email">The email address.</param>
/// <param name="IsAdmin">Whether the person administers Fily.</param>
internal sealed record CurrentUserDto(Guid Id, string Subject, string Name, string? Email, bool IsAdmin);
