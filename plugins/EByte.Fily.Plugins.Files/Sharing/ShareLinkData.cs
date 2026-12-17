using EByte.Fily.Contracts.Data;

namespace EByte.Fily.Plugins.Files.Sharing;

/// <summary>
/// The share links in the plug-in's data store, by token. The PostgreSQL plug-in's migration
/// <c>MoveFeatureDataToPluginStore</c> copied the links from before into this collection, so its name,
/// key and JSON property names must stay.
/// </summary>
internal static class ShareLinkData
{
    /// <summary>The links, keyed by token.</summary>
    public static readonly DataCollection<ShareLink> Links = new("links", link => link.Token);

    /// <summary>The shared node; a node has at most one link.</summary>
    public static readonly DataIndex<ShareLink, Guid> NodeId = Links.AddIndex<Guid>("nodeId", unique: true);

    /// <summary>The account that created the link.</summary>
    public static readonly DataIndex<ShareLink, Guid> CreatedBy = Links.AddIndex<Guid>("createdBy");
}
