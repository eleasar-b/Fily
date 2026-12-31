using EByte.Fily.Contracts.Problems;

namespace EByte.Fily.Plugins.Files;

/// <summary>The expected errors of the Files plug-in; the general ones are <see cref="FilyProblems"/>.</summary>
internal static class FilesProblems
{
    /// <summary>A folder or file needs a name.</summary>
    public static readonly ProblemType NameMissing = new ProblemType("files.name-missing", 400, "Enter a name.");

    /// <summary>A name is too long.</summary>
    public static readonly ProblemType NameTooLong = new ProblemType("files.name-too-long", 400, "A name can’t be longer than {max} characters.");

    /// <summary>A name is reserved or has white space around it.</summary>
    public static readonly ProblemType NameNotAllowed = new ProblemType("files.name-not-allowed", 400, "A name can’t be . or .. and can’t start or end with a space.");

    /// <summary>A name holds a character that is not allowed.</summary>
    public static readonly ProblemType NameCharacters = new ProblemType("files.name-characters", 400, "A name can’t contain / or \\ or control characters.");

    /// <summary>The folder already holds something with that name.</summary>
    public static readonly ProblemType NameTaken = new ProblemType("files.name-taken", 409, "This name is already taken. Choose another one.");

    /// <summary>The person sees the folder or file but may not do this with it.</summary>
    public static readonly ProblemType AccessNeeded = new ProblemType("files.access-needed", 403, "You need {accessLevel} access to “{name}” for this.");

    /// <summary>The person may not change the folder that holds the folder or file.</summary>
    public static readonly ProblemType ParentAccessNeeded = new ProblemType("files.parent-access-needed", 403, "You need Write access to the folder that holds “{name}” for this.");

    /// <summary>Home folders stay where they are and are not shared by link.</summary>
    public static readonly ProblemType HomeFolder = new ProblemType("files.home-folder", 400, "A home folder can’t be renamed, moved, copied, deleted or shared by link; choose something in it.");

    /// <summary>The target is the folder itself or below it.</summary>
    public static readonly ProblemType IntoItself = new ProblemType("files.into-itself", 400, "A folder can’t go into itself or into a folder below it.");

    /// <summary>A move would change the owner.</summary>
    public static readonly ProblemType OtherSpace = new ProblemType("files.other-space", 400, "Folders and files can only move within one person’s space; copy them instead.");

    /// <summary>A folder holds too much for one copy.</summary>
    public static readonly ProblemType CopyTooLarge = new ProblemType("files.copy-too-large", 400, "“{name}” holds more than {max} folders and files; copy its parts one by one.");

    /// <summary>A download names nothing or too much.</summary>
    public static readonly ProblemType DownloadSelection = new ProblemType("files.download-selection", 400, "Choose 1 to {max} folders or files.");

    /// <summary>The chosen folders hold too much for one download.</summary>
    public static readonly ProblemType DownloadTooLarge = new ProblemType("files.download-too-large", 400, "A download holds at most {max} folders and files. Download fewer at a time.");

    /// <summary>A group's name is empty or too long.</summary>
    public static readonly ProblemType GroupNameLength = new ProblemType("files.group-name-length", 400, "A group name has 1 to {max} characters.");

    /// <summary>The person to give access to does not exist.</summary>
    public static readonly ProblemType UnknownPerson = new ProblemType("files.unknown-person", 400, "There is no such person.");

    /// <summary>The owner's access cannot be changed.</summary>
    public static readonly ProblemType OwnerAccess = new ProblemType("files.owner-access", 400, "The owner always has Manage access.");

    /// <summary>A share link's expiry is over already.</summary>
    public static readonly ProblemType ExpiryPassed = new ProblemType("files.expiry-passed", 400, "The expiry date must be in the future.");

    /// <summary>A share link is to get a password, but there is none.</summary>
    public static readonly ProblemType PasswordMissing = new ProblemType("files.password-missing", 400, "Enter a password.");

    /// <summary>A share link's new password is empty or too long.</summary>
    public static readonly ProblemType PasswordLength = new ProblemType("files.password-length", 400, "A password has 1 to {max} characters.");

    /// <summary>A share link does not work, for whatever reason.</summary>
    public static readonly ProblemType LinkNotFound = new ProblemType("files.link-not-found", 404, "This link does not exist or has expired. Ask the person who sent it for a new one.");

    /// <summary>The visitor has not entered the link's password yet.</summary>
    public static readonly ProblemType PasswordRequired = new ProblemType("files.password-required", 403, "Enter the link’s password first.");

    /// <summary>The visitor entered a wrong password.</summary>
    public static readonly ProblemType WrongPassword = new ProblemType("files.wrong-password", 403, "The password is wrong.");

    /// <summary>A link got too many passwords lately.</summary>
    public static readonly ProblemType TooManyAttempts = new ProblemType("files.too-many-attempts", 429, "Too many attempts. Wait a few minutes and try again.");

    /// <summary>No thumbnail generator can make one of the file, or making it failed.</summary>
    public static readonly ProblemType NoThumbnail = new ProblemType("files.no-thumbnail", 404, "This file has no thumbnail.");

    /// <summary>Too many thumbnails are being made right now to make this one; the file's type icon fits meanwhile.</summary>
    public static readonly ProblemType ThumbnailBusy = new ProblemType("files.thumbnail-busy", 503, "The thumbnail is not ready yet. Try again in a moment.");
}
