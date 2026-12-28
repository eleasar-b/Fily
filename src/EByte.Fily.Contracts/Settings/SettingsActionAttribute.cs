namespace EByte.Fily.Contracts.Settings;

/// <summary>
/// Adds a button to the section of a <see cref="SettingsAttribute"/> class, such as "Send test mail". It works
/// with the saved values, so the page disables it while there are unsaved changes.
/// </summary>
/// <param name="title">The button's text, such as <c>Send test mail</c>.</param>
/// <param name="path">
/// The API path the button sends a <c>POST</c> without a body to, such as <c>/api/smtp/test-mail</c>. The action
/// checks itself that the person is an administrator; the page shows its error.
/// </param>
/// <param name="successMessage">What the page shows when the action succeeds.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class SettingsActionAttribute(string title, string path, string successMessage) : Attribute
{
    /// <summary>Gets the button's text.</summary>
    public string Title { get; } = title;

    /// <summary>Gets the API path the button posts to.</summary>
    public string Path { get; } = path;

    /// <summary>Gets what the page shows when the action succeeds.</summary>
    public string SuccessMessage { get; } = successMessage;
}
