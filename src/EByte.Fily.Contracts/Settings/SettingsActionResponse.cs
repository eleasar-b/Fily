namespace EByte.Fily.Contracts.Settings;

/// <summary>What the action behind a <see cref="SettingsActionAttribute"/> button returns when it succeeds.</summary>
/// <param name="Message">The text the settings page shows, such as <c>Test mail sent to ada@example.com</c>.</param>
public sealed record SettingsActionResponse(string Message);
