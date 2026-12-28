namespace EByte.Fily.Contracts.Problems;

/// <summary>General errors that the host answers with and that plug-ins may throw instead of declaring their own.</summary>
public static class FilyProblems
{
    /// <summary>Something unexpected failed; the log has the details.</summary>
    public static readonly ProblemType Unexpected = new ProblemType("fily.unexpected", 500, "Something went wrong. Try again later.");

    /// <summary>The request cannot be read, for example because its JSON is malformed.</summary>
    public static readonly ProblemType InvalidRequest = new ProblemType("fily.invalid-request", 400, "Fily could not read the request.");

    /// <summary>Some values of the request are wrong; the field problems say which.</summary>
    public static readonly ProblemType InvalidInput = new ProblemType("fily.invalid-input", 400, "Some values are not valid.");

    /// <summary>One value is missing or wrong, without more to say about it.</summary>
    public static readonly ProblemType InvalidValue = new ProblemType("fily.invalid-value", 400, "This value is missing or not valid.");

    /// <summary>The request needs a session.</summary>
    public static readonly ProblemType SignInRequired = new ProblemType("fily.sign-in-required", 401, "Sign in to continue.");

    /// <summary>The person's account is disabled; the host answers every request with it.</summary>
    public static readonly ProblemType AccountDisabled = new ProblemType("fily.account-disabled", 403, "Your Fily account is disabled. Ask an administrator to enable it.");

    /// <summary>The person may not do this.</summary>
    public static readonly ProblemType Forbidden = new ProblemType("fily.forbidden", 403, "You are not allowed to do this.");

    /// <summary>What the request is about does not exist, or the person may not know that it does.</summary>
    public static readonly ProblemType NotFound = new ProblemType("fily.not-found", 404, "This does not exist, or you have no access to it.");

    /// <summary>Someone else changed the same data at the same time.</summary>
    public static readonly ProblemType Conflict = new ProblemType("fily.conflict", 409, "Someone else changed this at the same time. Try again.");

    /// <summary>Something does not fit into the storage quota of the person who sent the request.</summary>
    public static readonly ProblemType QuotaExceeded = new ProblemType("fily.quota-exceeded", 507, "This does not fit into your storage quota.");

    /// <summary>Something does not fit into the storage quota of the owner of the folder it goes to.</summary>
    public static readonly ProblemType OwnerQuotaExceeded = new ProblemType("fily.owner-quota-exceeded", 507, "This does not fit into the storage quota of the folder’s owner.");

    /// <summary>No plug-in can send mail, or its settings are not complete.</summary>
    public static readonly ProblemType MailNotReady = new ProblemType("fily.mail-not-ready", 503, "Sending mail is not set up yet.");

    /// <summary>The mail server could not be reached or refused the mail.</summary>
    public static readonly ProblemType MailNotSent = new ProblemType("fily.mail-not-sent", 502, "The mail could not be sent: {reason}");

    /// <summary>Gets the errors that every action may answer with, so none has to declare them.</summary>
    public static IReadOnlyList<ProblemType> Always { get; } = [Unexpected, InvalidRequest, InvalidInput, InvalidValue, SignInRequired, AccountDisabled];
}
