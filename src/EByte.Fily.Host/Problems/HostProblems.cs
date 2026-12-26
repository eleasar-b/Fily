using EByte.Fily.Contracts.Problems;

namespace EByte.Fily.Host.Problems;

/// <summary>Errors that only the host answers with; the general ones are <see cref="FilyProblems"/>.</summary>
internal static class HostProblems
{
    /// <summary>The person's account is disabled.</summary>
    public static readonly ProblemType AccountDisabled = new ProblemType("fily.account-disabled", 403, "Your Fily account is disabled. Ask an administrator to enable it.");

    /// <summary>Administrators cannot disable themselves.</summary>
    public static readonly ProblemType OwnAccount = new ProblemType("fily.own-account", 400, "You cannot disable your own account.");

    /// <summary>A search text is empty or too long.</summary>
    public static readonly ProblemType SearchTextLength = new ProblemType("fily.search-text-length", 400, "Search for 1 to {max} characters.");

    /// <summary>A page size is out of range.</summary>
    public static readonly ProblemType PageSize = new ProblemType("fily.page-size", 400, "A page has 1 to {max} entries.");

    /// <summary>A custom quota has no number of bytes.</summary>
    public static readonly ProblemType QuotaBytes = new ProblemType("fily.quota-bytes", 400, "A custom quota needs a size of zero or more.");

    /// <summary>An upload sent more than it announced.</summary>
    public static readonly ProblemType UploadTooLong = new ProblemType("fily.upload-too-long", 400, "The upload is longer than announced.");

    /// <summary>An infrastructure plug-in cannot be loaded or unloaded while Fily runs.</summary>
    public static readonly ProblemType InfrastructurePlugin = new ProblemType("fily.infrastructure-plugin", 409, "Infrastructure plug-ins are always loaded; a new version needs a restart.");

    /// <summary>The deployment's configuration switches the plug-in off.</summary>
    public static readonly ProblemType PluginSwitchedOff = new ProblemType("fily.plugin-switched-off", 409, "The deployment switches this plug-in off with {setting}.");

    /// <summary>The role selection leaves the plug-in out.</summary>
    // shortcut: the reason is an English sentence the plug-ins page shows too; give the reasons codes when that page is translated.
    public static readonly ProblemType PluginInactive = new ProblemType("fily.plugin-inactive", 409, "{reason}");

    /// <summary>An unloaded plug-in cannot be reloaded.</summary>
    public static readonly ProblemType PluginUnloaded = new ProblemType("fily.plugin-unloaded", 409, "The plug-in is unloaded; load it instead.");

    /// <summary>The plug-in needs others that are not loaded.</summary>
    public static readonly ProblemType PluginNeedsOthers = new ProblemType("fily.plugin-needs-others", 409, "The plug-in needs {plugins}; load that first.");

    /// <summary>Others need what the plug-in provides.</summary>
    // shortcut: an English reason, as for PluginInactive.
    public static readonly ProblemType PluginInUse = new ProblemType("fily.plugin-in-use", 409, "{reason}");
}
