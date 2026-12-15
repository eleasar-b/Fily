using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Previews;

namespace EByte.Fily.Plugins.Files.Previews;

/// <summary>Tells, for one listing, which files can have a thumbnail, by the generators loaded when it was made.</summary>
public sealed class ThumbnailCheck
{
    private readonly IReadOnlyList<IThumbnailGenerator> _thumbnailGenerators;

    /// <summary>Creates the check.</summary>
    /// <param name="thumbnailGenerators">The generators loaded now; the check must not outlive the request.</param>
    internal ThumbnailCheck(IReadOnlyList<IThumbnailGenerator> thumbnailGenerators)
    {
        _thumbnailGenerators = thumbnailGenerators;
    }

    /// <summary>Returns whether at least one generator can make a thumbnail of a node by its name and size.</summary>
    /// <param name="node">The node; folders never have one.</param>
    /// <returns>True if a thumbnail can be made.</returns>
    public bool HasThumbnail(Node node)
    {
        return node.Kind == NodeKind.File && _thumbnailGenerators.Any(g => g.GetPriority(node.Name, node.Size) is not null);
    }
}
