using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>A test that needs PostgreSQL; it is skipped unless <c>FILY_TEST_POSTGRES</c> holds a connection string.</summary>
internal sealed class PostgreSqlFactAttribute : FactAttribute
{
    /// <summary>The environment variable with the connection string.</summary>
    public const string ConnectionStringVariable = "FILY_TEST_POSTGRES";

    public PostgreSqlFactAttribute()
    {
        if (string.IsNullOrEmpty(ConnectionString))
        {
            Skip = $"Set {ConnectionStringVariable} to a PostgreSQL connection string to run this test.";
        }
    }

    /// <summary>Gets the connection string, if set.</summary>
    public static string? ConnectionString => Environment.GetEnvironmentVariable(ConnectionStringVariable);
}
