using EByte.Fily.Contracts.Identity;

namespace EByte.Fily.Host.Users;

/// <summary>An account's new quota.</summary>
/// <param name="Kind">Where the quota comes from; required.</param>
/// <param name="Bytes">The quota for <see cref="QuotaKind.Custom"/>; ignored otherwise.</param>
internal sealed record SetQuotaRequest(QuotaKind? Kind, long? Bytes);
