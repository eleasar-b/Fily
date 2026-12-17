using EByte.Fily.Contracts.Data;

namespace EByte.Fily.Host.Tests;

/// <summary>The collections the plug-in data tests declare.</summary>
internal static class TestNoteData
{
    /// <summary>The notes.</summary>
    public static readonly DataCollection<TestNote> Notes = new("notes", note => note.Id);

    /// <summary>The notes' owners.</summary>
    public static readonly DataIndex<TestNote, Guid> OwnerId = Notes.AddIndex<Guid>("ownerId");

    /// <summary>The notes' titles, unique.</summary>
    public static readonly DataIndex<TestNote, string> Title = Notes.AddIndex<string>("title", unique: true);

    /// <summary>The notes' sizes.</summary>
    public static readonly DataIndex<TestNote, int> Size = Notes.AddIndex<int>("size");

    /// <summary>Whether notes are pinned.</summary>
    public static readonly DataIndex<TestNote, bool> Pinned = Notes.AddIndex<bool>("pinned");

    /// <summary>When notes are due.</summary>
    public static readonly DataIndex<TestNote, DateTimeOffset?> Due = Notes.AddIndex<DateTimeOffset?>("due");
}
