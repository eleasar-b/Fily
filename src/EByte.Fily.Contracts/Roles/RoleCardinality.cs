namespace EByte.Fily.Contracts.Roles;

/// <summary>How many plug-ins fill a role at the same time.</summary>
public enum RoleCardinality
{
    /// <summary>
    /// Exactly one, such as the blob store. If several are installed, the setting
    /// <c>Fily:Roles:&lt;role key&gt;</c> picks one (dots in the key become colons, so
    /// <c>Fily__Roles__Fily__BlobStore</c> as an environment variable), and the others stay switched off.
    /// </summary>
    ExactlyOne,

    /// <summary>At least one, such as sign-in: all of them run, and the last one cannot be unloaded.</summary>
    AtLeastOne,

    /// <summary>Any number, also none, such as search providers: all of them run.</summary>
    Any,
}
