using EByte.Fily.Contracts.Sharing;

namespace EByte.Fily.Plugins.Files.Sharing;

/// <summary>A folder's or file's share link as the API shows it to people who may share the node.</summary>
/// <param name="NodeId">The shared folder or file.</param>
/// <param name="Path">The link's path, such as <c>/s/abc</c>; the web UI puts its own origin in front.</param>
/// <param name="Created">When the link was created.</param>
/// <param name="Expires">When the link stops working; <see langword="null"/> for never.</param>
/// <param name="HasPassword">Whether visitors must enter a password.</param>
public sealed record ShareLinkItem(Guid NodeId, string Path, DateTimeOffset Created, DateTimeOffset? Expires, bool HasPassword)
{
    /// <summary>Shows a share link.</summary>
    /// <param name="shareLink">The link.</param>
    /// <returns>The item.</returns>
    public static ShareLinkItem From(ShareLink shareLink)
    {
        return new ShareLinkItem(shareLink.NodeId, "/s/" + shareLink.Token, shareLink.Created, shareLink.Expires, shareLink.PasswordHash is not null);
    }
}
