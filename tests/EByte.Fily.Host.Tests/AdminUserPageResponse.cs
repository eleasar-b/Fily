namespace EByte.Fily.Host.Tests;

/// <summary>A page of accounts, as <c>/api/admin/users</c> returns it.</summary>
/// <param name="Users">The accounts.</param>
/// <param name="NextCursor">Asks for the next page.</param>
internal sealed record AdminUserPageResponse(AdminUserResponse[] Users, string? NextCursor);
