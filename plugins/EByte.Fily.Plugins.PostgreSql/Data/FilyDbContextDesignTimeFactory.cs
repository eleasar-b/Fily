using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EByte.Fily.Plugins.PostgreSql.Data;

/// <summary>Lets <c>dotnet ef migrations add</c> build the model; it never connects.</summary>
internal sealed class FilyDbContextDesignTimeFactory : IDesignTimeDbContextFactory<FilyDbContext>
{
    /// <inheritdoc />
    public FilyDbContext CreateDbContext(string[] args)
    {
        return new FilyDbContext(new DbContextOptionsBuilder<FilyDbContext>().UseNpgsql("Host=localhost").Options);
    }
}
