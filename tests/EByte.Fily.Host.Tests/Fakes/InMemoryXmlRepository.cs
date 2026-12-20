using System.Xml.Linq;
using EByte.Fily.Contracts.DataProtection;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>Keeps the Data Protection keys in memory, in place of the PostgreSQL plug-in.</summary>
internal sealed class InMemoryXmlRepository : IDataProtectionKeyStore
{
    private readonly Lock _lock = new();
    private readonly List<XElement> _elements = [];

    /// <inheritdoc />
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        lock (_lock)
        {
            return [.. _elements.Select(e => new XElement(e))];
        }
    }

    /// <inheritdoc />
    public void StoreElement(XElement element, string friendlyName)
    {
        lock (_lock)
        {
            _elements.Add(new XElement(element));
        }
    }

    /// <inheritdoc />
    public bool DeleteElements(Action<IReadOnlyCollection<IDeletableElement>> chooseElements)
    {
        lock (_lock)
        {
            var deletableElements = _elements.Select(e => new InMemoryDeletableElement(e)).ToList();
            chooseElements(deletableElements);
            foreach (var deletableElement in deletableElements.Where(e => e.DeletionOrder is not null))
            {
                _elements.Remove(deletableElement.Element);
            }

            return true;
        }
    }
}
