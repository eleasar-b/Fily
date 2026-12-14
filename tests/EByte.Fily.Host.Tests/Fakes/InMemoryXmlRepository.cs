using System.Collections.Concurrent;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>Keeps the Data Protection keys in memory, in place of the PostgreSQL plug-in.</summary>
internal sealed class InMemoryXmlRepository : IXmlRepository
{
    private readonly ConcurrentQueue<XElement> _elements = new();

    /// <inheritdoc />
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        return [.. _elements];
    }

    /// <inheritdoc />
    public void StoreElement(XElement element, string friendlyName)
    {
        _elements.Enqueue(element);
    }
}
