namespace EByte.Fily.Contracts.Settings;

/// <summary>
/// Adds a button to the section of a <see cref="SettingsAttribute"/> class, such as "Send test mail". It works
/// with the saved values, so the page disables it while there are unsaved changes.
/// </summary>
/// <param name="title">The button's text, such as <c>Send test mail</c>.</param>
/// <param name="path">
/// The API path the button sends a <c>POST</c> without a body to, such as <c>/api/ebyte.fily.mail.smtp/mail/test</c>. The action
/// checks itself that the person is an administrator and returns a <see cref="SettingsActionResponse"/>; the page
/// shows its message, or the error.
/// </param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class SettingsActionAttribute(string title, string path) : Attribute
{
    /// <summary>Gets the button's text.</summary>
    public string Title { get; } = title;

    /// <summary>Gets the API path the button posts to.</summary>
    public string Path { get; } = path;
}
