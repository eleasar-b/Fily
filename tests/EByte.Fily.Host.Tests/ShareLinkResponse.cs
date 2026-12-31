namespace EByte.Fily.Host.Tests;

/// <summary>A share link as the API returns it to people who may share its node.</summary>
/// <param name="NodeId">The shared node's id.</param>
/// <param name="Path">The link's path, /s/{token}.</param>
/// <param name="Expires">When the link stops working.</param>
/// <param name="HasPassword">Whether the link has a password.</param>
internal sealed record ShareLinkResponse(Guid NodeId, string Path, DateTimeOffset? Expires, bool HasPassword)
{
    /// <summary>Gets the link's token.</summary>
    public string Token => Path["/s/".Length..];

    /// <summary>Gets the path of the link's public API.</summary>
    public string Api => "/api/ebyte.fily.files/public/" + Token;
}
