namespace EByte.Fily.Host.Users;

/// <summary>A group at the identity provider, as the administration page lists it.</summary>
/// <param name="Name">The group's name.</param>
/// <param name="IsAdminGroup">Whether its members administer Fily.</param>
/// <param name="MemberCount">The number of accounts in the group.</param>
/// <param name="FirstMembers">The first members by name, for their avatars.</param>
/// <param name="UsedBytes">The storage the members use together.</param>
internal sealed record AdminGroup(string Name, bool IsAdminGroup, int MemberCount, IReadOnlyList<AdminGroupMember> FirstMembers, long UsedBytes);
