using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>A key in <see cref="InMemoryXmlRepository"/> that the key manager may choose to delete.</summary>
internal sealed class InMemoryDeletableElement : IDeletableElement
{
    /// <summary>Creates the element.</summary>
    /// <param name="element">The stored element itself.</param>
    public InMemoryDeletableElement(XElement element)
    {
        Element = element;
    }

    /// <inheritdoc />
    public XElement Element { get; }

    /// <inheritdoc />
    public int? DeletionOrder { get; set; }
}
