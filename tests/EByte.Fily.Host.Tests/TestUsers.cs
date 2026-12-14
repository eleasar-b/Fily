using EByte.Fily.Host.Tests.Fakes;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EByte.Fily.Host.Tests;

/// <summary>Clients that act as other test users than Ada Lovelace.</summary>
internal static class TestUsers
{
    /// <summary>The admin group if none is configured.</summary>
    public const string AdminGroup = "fily-admins";

    /// <summary>Creates a client whose requests are signed in as <paramref name="subject"/>.</summary>
    /// <param name="webApplicationFactory">The test server.</param>
    /// <param name="subject">The user's subject, which is also their name.</param>
    /// <param name="groups">The user's groups.</param>
    /// <returns>The client.</returns>
    public static HttpClient CreateClient<TEntryPoint>(WebApplicationFactory<TEntryPoint> webApplicationFactory, string subject, params string[] groups)
        where TEntryPoint : class
    {
        var httpClient = webApplicationFactory.CreateClient();
        httpClient.DefaultRequestHeaders.Add(TestAuthenticationHandler.UserHeader, subject);
        if (groups.Length > 0)
        {
            httpClient.DefaultRequestHeaders.Add(TestAuthenticationHandler.GroupsHeader, string.Join(',', groups));
        }

        return httpClient;
    }
}
