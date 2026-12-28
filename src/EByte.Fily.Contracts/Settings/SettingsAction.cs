namespace EByte.Fily.Contracts.Settings;

/// <summary>A button in a section of the settings page, declared with <see cref="SettingsActionAttribute"/>.</summary>
/// <param name="Title">The button's text.</param>
/// <param name="Path">The API path it sends a <c>POST</c> without a body to.</param>
/// <param name="SuccessMessage">What the page shows when the action succeeds.</param>
public sealed record SettingsAction(string Title, string Path, string SuccessMessage);
