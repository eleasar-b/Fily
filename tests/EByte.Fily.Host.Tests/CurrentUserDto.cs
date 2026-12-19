using EByte.Fily.Contracts.Metadata;

namespace EByte.Fily.Host.Tests;

/// <summary>The signed-in person as <c>/api/me</c> returns it.</summary>
/// <param name="Id">Fily's id of the account.</param>
/// <param name="Name">The name to show.</param>
/// <param name="Email">The email address.</param>
/// <param name="IsAdmin">Whether the person administers Fily.</param>
/// <param name="Groups">The person's groups.</param>
/// <param name="Created">When the person first signed in.</param>
/// <param name="QuotaBytes">The storage the person may use; <see langword="null"/> for no limit.</param>
/// <param name="Storage">The storage the person uses.</param>
/// <param name="SignedIn">When the session started.</param>
/// <param name="AccountPageUrl">The identity provider's account page.</param>
internal sealed record CurrentUserDto(
    Guid Id,
    string Name,
    string? Email,
    bool IsAdmin,
    string[] Groups,
    DateTimeOffset Created,
    long? QuotaBytes,
    StorageUsage Storage,
    DateTimeOffset? SignedIn,
    Uri? AccountPageUrl);
