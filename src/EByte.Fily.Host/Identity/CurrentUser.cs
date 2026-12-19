using EByte.Fily.Contracts.Metadata;

namespace EByte.Fily.Host.Identity;

/// <summary>The signed-in person, as the web UI shows them in the sidebar and on My account.</summary>
/// <param name="Id">Fily's id of the person's account.</param>
/// <param name="Name">The name to show.</param>
/// <param name="Email">The email address, if the identity provider gives one.</param>
/// <param name="IsAdmin">Whether the person administers Fily.</param>
/// <param name="Groups">The person's groups at the identity provider, sorted.</param>
/// <param name="Created">When the person first signed in.</param>
/// <param name="QuotaBytes">The storage the person may use; <see langword="null"/> for no limit.</param>
/// <param name="Storage">The storage the person uses, split as the quota counts it.</param>
/// <param name="Sessions">The person's sessions, this browser's first, then the most recently used.</param>
/// <param name="AccountPageUrl">The identity provider's page where the person manages their account, if any.</param>
internal sealed record CurrentUser(
    Guid Id,
    string Name,
    string? Email,
    bool IsAdmin,
    IReadOnlyList<string> Groups,
    DateTimeOffset Created,
    long? QuotaBytes,
    StorageUsage Storage,
    IReadOnlyList<CurrentUserSession> Sessions,
    Uri? AccountPageUrl);
