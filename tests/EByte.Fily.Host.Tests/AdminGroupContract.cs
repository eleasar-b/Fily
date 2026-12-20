namespace EByte.Fily.Host.Tests;

/// <summary>A group as <c>/api/admin/groups</c> returns it.</summary>
/// <param name="Name">The group's name.</param>
/// <param name="IsAdminGroup">Whether its members administer Fily.</param>
/// <param name="MemberCount">The number of members.</param>
/// <param name="FirstMembers">The first members by name.</param>
/// <param name="UsedBytes">The storage the members use.</param>
internal sealed record AdminGroupContract(string Name, bool IsAdminGroup, int MemberCount, System.Text.Json.JsonElement[] FirstMembers, long UsedBytes);
