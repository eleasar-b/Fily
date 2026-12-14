using Microsoft.AspNetCore.Http;

namespace EByte.Fily.Contracts.Identity;

/// <summary>Finds the account of the person who sent a request.</summary>
public static class UserAccountHttpContextExtensions
{
    /// <summary>
    /// Returns the account of the signed-in person. The host looks it up (and creates it at the first
    /// sign-in) before any endpoint runs, and refuses requests of disabled accounts.
    /// </summary>
    /// <param name="httpContext">A request of a signed-in person.</param>
    /// <returns>The person's account.</returns>
    /// <exception cref="InvalidOperationException">The request is not signed in.</exception>
    public static UserAccount GetUserAccount(this HttpContext httpContext)
    {
        return httpContext.Features.Get<UserAccount>()
            ?? throw new InvalidOperationException("The request is not signed in.");
    }
}
