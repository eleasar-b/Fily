namespace EByte.Fily.Contracts.Mail;

/// <summary>A plain text mail to one person.</summary>
/// <param name="ToAddress">The recipient's email address, such as <c>ada@example.com</c>.</param>
/// <param name="ToName">The recipient's name; <see langword="null"/> if unknown.</param>
/// <param name="Subject">The subject.</param>
/// <param name="Text">The text.</param>
public sealed record Mail(string ToAddress, string? ToName, string Subject, string Text);
