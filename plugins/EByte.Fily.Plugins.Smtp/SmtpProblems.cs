using EByte.Fily.Contracts.Problems;

namespace EByte.Fily.Plugins.Smtp;

/// <summary>The errors of the SMTP plug-in's API.</summary>
public static class SmtpProblems
{
    /// <summary>The administrator who asks for a test mail has no address to send it to.</summary>
    public static readonly ProblemType NoEmailAddress = new ProblemType("smtp.no-email-address", 409, "Your account has no email address to send the test mail to.");
}
