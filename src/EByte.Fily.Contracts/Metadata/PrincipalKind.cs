namespace EByte.Fily.Contracts.Metadata;

/// <summary>Whom a grant gives access to.</summary>
public enum PrincipalKind
{
    /// <summary>One person, by <see cref="Identity.UserAccount.Id"/>.</summary>
    User = 0,

    /// <summary>Every member of a group at the identity provider, by group name.</summary>
    Group = 1,
}
