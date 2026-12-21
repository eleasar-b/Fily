namespace EByte.Fily.Host.Users;

/// <summary>A member of a group, as the group list shows it.</summary>
/// <param name="Id">The account's id.</param>
/// <param name="Name">The name to show.</param>
internal sealed record AdminGroupMember(Guid Id, string Name);
