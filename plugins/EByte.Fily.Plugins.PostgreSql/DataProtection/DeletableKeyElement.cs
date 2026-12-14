using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace EByte.Fily.Plugins.PostgreSql.DataProtection;

/// <summary>A stored key the key manager may choose to delete.</summary>
internal sealed class DeletableKeyElement : IDeletableElement
{
    /// <summary>Creates the element.</summary>
    /// <param name="dataProtectionKey">The row.</param>
    public DeletableKeyElement(DataProtectionKey dataProtectionKey)
    {
        DataProtectionKey = dataProtectionKey;
        Element = XElement.Parse(dataProtectionKey.Xml);
    }

    /// <summary>Gets the row.</summary>
    public DataProtectionKey DataProtectionKey { get; }

    /// <inheritdoc />
    public XElement Element { get; }

    /// <inheritdoc />
    public int? DeletionOrder { get; set; }
}
