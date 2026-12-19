namespace EByte.Fily.Plugins.PostgreSql.Metadata;

/// <summary>A row of a query that sums bytes per owner.</summary>
/// <param name="OwnerId">The owning account.</param>
/// <param name="Bytes">The summed bytes.</param>
internal sealed record OwnerBytes(Guid OwnerId, long Bytes);
