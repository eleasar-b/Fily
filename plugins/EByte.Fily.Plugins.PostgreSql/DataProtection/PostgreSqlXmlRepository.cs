using System.Xml.Linq;
using EByte.Fily.Contracts.DataProtection;
using EByte.Fily.Plugins.PostgreSql.Data;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;

namespace EByte.Fily.Plugins.PostgreSql.DataProtection;

/// <summary>
/// Keeps the Data Protection keys in PostgreSQL, so every pod protects and reads session cookies
/// with the same keys. The key manager calls it rarely (at start, on a new key, about once a day).
/// </summary>
internal sealed class PostgreSqlXmlRepository : IDataProtectionKeyStore
{
    private readonly IDbContextFactory<FilyDbContext> _dbContextFactory;

    /// <summary>Creates the repository.</summary>
    /// <param name="dbContextFactory">Creates the database context.</param>
    public PostgreSqlXmlRepository(IDbContextFactory<FilyDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    /// <inheritdoc />
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var filyDbContext = _dbContextFactory.CreateDbContext();
        return filyDbContext.DataProtectionKeys.AsNoTracking().OrderBy(k => k.Id).Select(k => k.Xml).ToList().Select(XElement.Parse).ToList();
    }

    /// <inheritdoc />
    public void StoreElement(XElement element, string friendlyName)
    {
        using var filyDbContext = _dbContextFactory.CreateDbContext();
        filyDbContext.DataProtectionKeys.Add(new DataProtectionKey { FriendlyName = friendlyName, Xml = element.ToString(SaveOptions.DisableFormatting) });
        filyDbContext.SaveChanges();
    }

    /// <inheritdoc />
    public bool DeleteElements(Action<IReadOnlyCollection<IDeletableElement>> chooseElements)
    {
        using var filyDbContext = _dbContextFactory.CreateDbContext();
        var deletableKeyElements = filyDbContext.DataProtectionKeys.OrderBy(k => k.Id).ToList().Select(k => new DeletableKeyElement(k)).ToList();
        chooseElements(deletableKeyElements);
        filyDbContext.DataProtectionKeys.RemoveRange(deletableKeyElements.Where(e => e.DeletionOrder is not null).Select(e => e.DataProtectionKey));
        filyDbContext.SaveChanges();
        return true;
    }
}
