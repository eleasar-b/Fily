namespace EByte.Fily.Host.Users;

/// <summary>An account's new quota.</summary>
/// <param name="Kind">Where the quota comes from; required.</param>
/// <param name="Bytes">The quota for <see cref="QuotaKind.Custom"/>; ignored otherwise.</param>
public sealed record SetQuotaRequest(QuotaKind? Kind, long? Bytes);
