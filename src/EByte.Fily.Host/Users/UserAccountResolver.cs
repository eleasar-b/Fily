using System.Security.Claims;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Host.Roles;
using Microsoft.Extensions.Options;

namespace EByte.Fily.Host.Users;

/// <summary>
/// Finds the account of a session's principal: the first sign-in of a new person creates it, and later
/// ones bring its name, email, groups and admin flag in step with the session's claims.
/// </summary>
internal sealed class UserAccountResolver
{
    private readonly IUserStore _userStore;
    private readonly FeatureRoleLookup _featureRoleLookup;
    private readonly TimeProvider _timeProvider;
    private readonly string _adminGroup;

    /// <summary>Creates the resolver.</summary>
    /// <param name="userStore">The user store.</param>
    /// <param name="featureRoleLookup">Finds the sign-in provider.</param>
    /// <param name="timeProvider">The clock for creation times.</param>
    /// <param name="userSettings">The settings of accounts, for the admin group.</param>
    public UserAccountResolver(IUserStore userStore, FeatureRoleLookup featureRoleLookup, TimeProvider timeProvider, IOptions<UserSettings> userSettings)
    {
        _userStore = userStore;
        _featureRoleLookup = featureRoleLookup;
        _timeProvider = timeProvider;
        _adminGroup = userSettings.Value.AdminGroup is { Length: > 0 } adminGroup ? adminGroup : UserSettings.DefaultAdminGroup;
    }

    /// <summary>
    /// Returns the account of a session's principal, created at the person's first sign-in, with the
    /// name, email, groups and admin flag of the principal's claims.
    /// </summary>
    /// <param name="claimsPrincipal">The session's principal.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The account.</returns>
    public async Task<UserAccount> GetUserAccountAsync(ClaimsPrincipal claimsPrincipal, CancellationToken cancellationToken)
    {
        var externalId = claimsPrincipal.FindFirstValue(FilyClaimTypes.ExternalId)
            ?? throw new InvalidOperationException($"The session has no '{FilyClaimTypes.ExternalId}' claim.");

        // Sessions from before the claim existed came from the one sign-in provider there is.
        var signInPluginKey = claimsPrincipal.FindFirstValue(FilyClaimTypes.SignInPlugin)
            ?? (_featureRoleLookup.Find<ISignInProvider>() is { } signInProvider ? FeatureRoleLookup.PluginKeyOf(signInProvider) : null)
            ?? throw new InvalidOperationException($"The session has no '{FilyClaimTypes.SignInPlugin}' claim.");
        var name = claimsPrincipal.FindFirstValue(FilyClaimTypes.Name) ?? claimsPrincipal.Identity?.Name ?? externalId;
        var email = claimsPrincipal.FindFirstValue(FilyClaimTypes.Email);
        string[] groups = [.. claimsPrincipal.FindAll(FilyClaimTypes.Groups).Select(c => c.Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        var isAdmin = groups.Contains(_adminGroup, StringComparer.Ordinal);

        var now = _timeProvider.GetUtcNow();
        var candidate = new UserAccount(Guid.NewGuid(), signInPluginKey, externalId, name, email, groups, isAdmin, false, Quota.Default, now, now);
        var userAccount = await _userStore.GetOrAddUserAsync(candidate, cancellationToken);
        if (userAccount.Name != name || userAccount.Email != email || userAccount.IsAdmin != isAdmin || !userAccount.Groups.SequenceEqual(groups))
        {
            userAccount = userAccount with { Name = name, Email = email, Groups = groups, IsAdmin = isAdmin };
            await _userStore.UpdateProfileAsync(userAccount, cancellationToken);
        }

        return userAccount;
    }
}
