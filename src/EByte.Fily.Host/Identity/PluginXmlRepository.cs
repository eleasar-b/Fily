using System.Xml.Linq;
using EByte.Fily.Host.Hosting;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace EByte.Fily.Host.Identity;

/// <summary>
/// Keeps the Data Protection keys, which protect the session cookie, in the store a plug-in provides
/// (such as the PostgreSQL plug-in), so every pod uses the same keys and accepts every pod's cookies.
/// </summary>
internal sealed class PluginXmlRepository : IDeletableXmlRepository
{
    private readonly FilyStores _filyStores;

    /// <summary>Creates the repository.</summary>
    /// <param name="filyStores">Finds the plug-in's key store.</param>
    public PluginXmlRepository(FilyStores filyStores)
    {
        _filyStores = filyStores;
    }

    /// <inheritdoc />
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        return _filyStores.DataProtectionKeys.GetAllElements();
    }

    /// <inheritdoc />
    public void StoreElement(XElement element, string friendlyName)
    {
        _filyStores.DataProtectionKeys.StoreElement(element, friendlyName);
    }

    /// <inheritdoc />
    public bool DeleteElements(Action<IReadOnlyCollection<IDeletableElement>> chooseElements)
    {
        return _filyStores.DataProtectionKeys is IDeletableXmlRepository deletableXmlRepository
            && deletableXmlRepository.DeleteElements(chooseElements);
    }
}
