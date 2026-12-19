namespace EByte.Fily.Host.Users;

/// <summary>One page of accounts.</summary>
/// <param name="Users">The accounts, by name.</param>
/// <param name="NextCursor">Asks for the next page; <see langword="null"/> on the last one.</param>
internal sealed record AdminUserPage(IReadOnlyList<AdminUser> Users, string? NextCursor);
