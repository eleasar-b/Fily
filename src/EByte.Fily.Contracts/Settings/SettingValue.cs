namespace EByte.Fily.Contracts.Settings;

/// <summary>The value a setting has on this pod and where it comes from.</summary>
/// <param name="Value">The value as configuration text; <see langword="null"/> when nobody set one.</param>
/// <param name="Source">Where the value comes from.</param>
/// <param name="LockedBy">What sets it in the deployment, such as the environment variable <c>Fily__S3Blobs__Bucket</c>; <see langword="null"/> unless <paramref name="Source"/> is <see cref="SettingSource.Deployment"/>.</param>
public sealed record SettingValue(string? Value, SettingSource Source, string? LockedBy);
