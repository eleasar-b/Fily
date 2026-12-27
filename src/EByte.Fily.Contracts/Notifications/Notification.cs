using EByte.Fily.Contracts.Problems;

namespace EByte.Fily.Contracts.Notifications;

/// <summary>Something that happened while the person did something else, such as "Ada shared a folder with you".</summary>
/// <param name="Code">
/// The stable code, <c>owner.reason</c> in kebab case, such as <c>files.shared-with-you</c>; the owner is the
/// plug-in's key. Clients translate it. A published code never changes its meaning.
/// </param>
/// <param name="Detail">The English sentence people read when no translation exists, with every value filled in.</param>
/// <param name="Link">The web UI path that shows what it is about, such as <c>/shared</c>; <see langword="null"/> for none.</param>
/// <param name="Key">
/// What it is about, such as <c>files.node:{id}</c>: a newer notification with the same key takes the place of
/// the older one, so repeated changes do not pile up. <see langword="null"/> if it always stands on its own.
/// No slashes: the key is part of the URL that deletes the notification.
/// </param>
public sealed record Notification(string Code, string Detail, string? Link = null, string? Key = null)
{
    /// <summary>Gets the values in the sentence, for translations.</summary>
    public IReadOnlyList<ProblemParameter> Parameters { get; init; } = [];
}
