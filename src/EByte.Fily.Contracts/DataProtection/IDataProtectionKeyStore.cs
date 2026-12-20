using EByte.Fily.Contracts.Roles;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace EByte.Fily.Contracts.DataProtection;

/// <summary>
/// Keeps the Data Protection keys that all instances share, which protect the session cookie and
/// stored secrets. The host encrypts the keys before it stores them. Only the host uses it.
/// </summary>
[FilyRole("Fily.MetadataStore", "Metadata store", RoleCardinality.ExactlyOne)]
[HostOnly]
public interface IDataProtectionKeyStore : IDeletableXmlRepository
{
}
