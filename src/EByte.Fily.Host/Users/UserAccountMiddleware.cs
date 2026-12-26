using System.Security.Claims;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Problems;
using EByte.Fily.Host.Hosting;
using EByte.Fily.Host.Problems;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Net.Http.Headers;

namespace EByte.Fily.Host.Users;

/// <summary>
/// Finds the account of every signed-in request and puts it on the request (see
/// <see cref="UserAccountHttpContextExtensions.GetUserAccount"/>). The first request of a new person
/// creates the account; later ones bring its name, email, groups and admin flag in step with the
/// session's claims. Requests of disabled accounts get 403. It also records the session
/// (<see cref="UserSession"/>) and when it was last used, at most every <see cref="LastActivePrecision"/> per pod.
/// </summary>
internal sealed class UserAccountMiddleware
{
    /// <summary>How stale <see cref="UserSession.LastActive"/> may get: a pod updates it at most this often.</summary>
    public static readonly TimeSpan LastActivePrecision = TimeSpan.FromMinutes(5);

    private const int MaxClientLength = 512;

    /// <summary>Gets the description of a request's client that a session keeps: its User-Agent, shortened.</summary>
    /// <param name="httpContext">The request.</param>
    /// <returns>The client, or <see langword="null"/> if it sent no User-Agent.</returns>
    public static string? ClientOf(HttpContext httpContext)
    {
        return httpContext.Request.Headers[HeaderNames.UserAgent].ToString() is { Length: > 0 } userAgent ? userAgent[..Math.Min(userAgent.Length, MaxClientLength)] : null;
    }

    private readonly RequestDelegate _next;
    private readonly IUserStore _userStore;
    private readonly UserAccountResolver _userAccountResolver;
    private readonly TimeProvider _timeProvider;
    private readonly IMemoryCache _memoryCache;

    /// <summary>Creates the middleware.</summary>
    /// <param name="next">The rest of the pipeline.</param>
    /// <param name="userStore">The user store.</param>
    /// <param name="userAccountResolver">Finds or creates the account of a session.</param>
    /// <param name="timeProvider">The clock for activity times.</param>
    /// <param name="memoryCache">Remembers which sessions this pod has recorded lately, so most requests write nothing.</param>
    public UserAccountMiddleware(RequestDelegate next, IUserStore userStore, UserAccountResolver userAccountResolver, TimeProvider timeProvider, IMemoryCache memoryCache)
    {
        _memoryCache = memoryCache;
        _next = next;
        _userStore = userStore;
        _userAccountResolver = userAccountResolver;
        _timeProvider = timeProvider;
    }

    /// <summary>Handles a request.</summary>
    /// <param name="httpContext">The request.</param>
    /// <returns>A task that completes when the request is handled.</returns>
    public async Task InvokeAsync(HttpContext httpContext)
    {
        if (httpContext.User.Identity?.IsAuthenticated == true)
        {
            // shortcut: one indexed query per request; cache per pod for a few seconds if it shows in profiles.
            var userAccount = await _userAccountResolver.GetUserAccountAsync(httpContext.User, httpContext.RequestAborted);
            if (userAccount.IsDisabled)
            {
                if (httpContext.Request.IsApiRequest())
                {
                    throw new ProblemException(HostProblems.AccountDisabled);
                }

                // A page the browser opened: people see this text itself.
                httpContext.Response.StatusCode = StatusCodes.Status403Forbidden;
                await httpContext.Response.WriteAsync(HostProblems.AccountDisabled.Detail);
                return;
            }

            await TouchSessionAsync(httpContext, userAccount, httpContext.RequestAborted);
            httpContext.Features.Set(userAccount);
        }

        await _next(httpContext);
    }

    private async Task TouchSessionAsync(HttpContext httpContext, UserAccount userAccount, CancellationToken cancellationToken)
    {
        // Sessions from before the claim existed are not recorded; they end within the cookie's lifetime.
        var now = _timeProvider.GetUtcNow();
        if (!Guid.TryParse(httpContext.User.FindFirstValue(FilyClaimTypes.SessionId), out var sessionId)
            || (_memoryCache.TryGetValue(sessionId, out DateTimeOffset touched) && now - touched < LastActivePrecision))
        {
            return;
        }

        // Pods race harmlessly here: each writes a time within the precision.
        // shortcut: a session ended between the record check and this write is added again and stays listed; ending it again works.
        await _userStore.TouchSessionAsync(new UserSession(sessionId, userAccount.Id, now, now, ClientOf(httpContext)), cancellationToken);
        // The entry's own expiry only bounds the cache; the comparison above goes by TimeProvider.
        _memoryCache.Set(sessionId, now, LastActivePrecision);
    }
}
