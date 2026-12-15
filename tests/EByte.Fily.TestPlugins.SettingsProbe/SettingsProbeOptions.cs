using System.ComponentModel.DataAnnotations;
using EByte.Fily.Contracts.Settings;

namespace EByte.Fily.TestPlugins.SettingsProbe;

/// <summary>One setting of every kind the settings page knows.</summary>
[Settings(Section, Title = "Settings probe")]
public sealed class SettingsProbeOptions : IValidatableObject
{
    /// <summary>The configuration section.</summary>
    public const string Section = "Fily:SettingsProbe";

    /// <summary>Gets or sets a value read on every request.</summary>
    [Setting("Greeting")]
    public string Greeting { get; set; } = "Hello";

    /// <summary>Gets or sets a value read once, when the plug-in starts.</summary>
    [Setting("Start greeting")]
    [RequiresRestart]
    public string StartGreeting { get; set; } = "Hi";

    /// <summary>Gets or sets a value indicating whether the API key is used.</summary>
    [Setting("Use API key")]
    public bool UseApiKey { get; set; }

    /// <summary>Gets or sets a secret.</summary>
    [Setting("API key")]
    [VisibleWhen(nameof(UseApiKey), true)]
    [Required]
    [Secret]
    public string ApiKey { get; set; } = "";

    /// <summary>Gets or sets a number with limits.</summary>
    [Setting("Upper limit")]
    [Range(1, 10)]
    public int Limit { get; set; } = 5;

    /// <summary>Gets or sets the largest value <see cref="Limit"/> may have.</summary>
    [Setting("Largest limit")]
    public int MaxLimit { get; set; } = 10;

    /// <summary>Gets or sets a value only the deployment can set.</summary>
    [Setting("Endpoint")]
    [Bootstrap]
    public string Endpoint { get; set; } = "";

    /// <summary>Gets or sets a value the tests set in the deployment, so it is locked.</summary>
    [Setting("Locked")]
    public string Locked { get; set; } = "default";

    /// <inheritdoc />
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Limit > MaxLimit)
        {
            yield return new ValidationResult("Upper limit must not be larger than the largest limit.", [nameof(Limit), nameof(MaxLimit)]);
        }
    }
}
