using System.Security.Claims;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Host.Hosting;

namespace EByte.Fily.Host.Users;

/// <summary>
/// Finds the account of every signed-in request and puts it on the request (see
/// <see cref="UserAccountHttpContextExtensions.GetUserAccount"/>). The first request of a new person
/// creates the account; later ones bring its name, email, groups and admin flag in step with the
/// session's claims. Requests of disabled accounts get 403.
/// </summary>
internal sealed class UserAccountMiddleware
{
    private readonly RequestDelegate _next;
    private readonly FilyStores _filyStores;
    private readonly TimeProvider _timeProvider;
    private readonly string _adminGroup;

    /// <summary>Creates the middleware.</summary>
    /// <param name="next">The rest of the pipeline.</param>
    /// <param name="filyStores">Finds the user store.</param>
    /// <param name="timeProvider">The clock for creation times.</param>
    /// <param name="configuration">The application's configuration, for the admin group.</param>
    public UserAccountMiddleware(RequestDelegate next, FilyStores filyStores, TimeProvider timeProvider, IConfiguration configuration)
    {
        _next = next;
        _filyStores = filyStores;
        _timeProvider = timeProvider;
        _adminGroup = configuration[UserSettings.AdminGroup] is { Length: > 0 } adminGroup ? adminGroup : UserSettings.DefaultAdminGroup;
    }

    /// <summary>Handles a request.</summary>
    /// <param name="httpContext">The request.</param>
    /// <returns>A task that completes when the request is handled.</returns>
    public async Task InvokeAsync(HttpContext httpContext)
    {
        if (httpContext.User.Identity?.IsAuthenticated == true)
        {
            // shortcut: one indexed query per request; cache per pod for a few seconds if it shows in profiles.
            var userAccount = await GetUserAccountAsync(httpContext.User, httpContext.RequestAborted);
            if (userAccount.IsDisabled)
            {
                httpContext.Response.StatusCode = StatusCodes.Status403Forbidden;
                await httpContext.Response.WriteAsync("Your Fily account is disabled. Ask an administrator to enable it.");
                return;
            }

            httpContext.Features.Set(userAccount);
        }

        await _next(httpContext);
    }

    private async Task<UserAccount> GetUserAccountAsync(ClaimsPrincipal claimsPrincipal, CancellationToken cancellationToken)
    {
        var subjectClaim = claimsPrincipal.FindFirst("sub") ?? claimsPrincipal.FindFirst(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("The session has no subject claim.");
        var name = claimsPrincipal.FindFirstValue("name") ?? claimsPrincipal.FindFirstValue("preferred_username") ?? claimsPrincipal.Identity?.Name ?? subjectClaim.Value;
        var email = claimsPrincipal.FindFirstValue("email");
        string[] groups = [.. claimsPrincipal.FindAll(UserSettings.GroupsClaim).Select(c => c.Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        var isAdmin = groups.Contains(_adminGroup, StringComparer.Ordinal);

        var userStore = _filyStores.Users;
        var candidate = new UserAccount(Guid.NewGuid(), subjectClaim.Issuer, subjectClaim.Value, name, email, groups, isAdmin, false, null, _timeProvider.GetUtcNow());
        var userAccount = await userStore.GetOrAddUserAsync(candidate, cancellationToken);
        if (userAccount.Name != name || userAccount.Email != email || userAccount.IsAdmin != isAdmin || !userAccount.Groups.SequenceEqual(groups))
        {
            userAccount = userAccount with { Name = name, Email = email, Groups = groups, IsAdmin = isAdmin };
            await userStore.UpdateProfileAsync(userAccount, cancellationToken);
        }

        return userAccount;
    }
}
