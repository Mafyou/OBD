namespace OBD.Mobile.Lib.Models;

/// <summary>
/// What is typed in a note and not saved yet, put aside while the camera or the photos of the phone are in front:
/// Android may close the app meanwhile, and what was typed only lived on the page. Found again when the same note is
/// opened; a note is still only saved by « Save ».
/// </summary>
public sealed record NoteDraft(int NoteId, int SectorId, string Title, string Content, string Keywords)
{
    /// <summary>The preference it is kept under: one draft at a time, as one note is typed at a time.</summary>
    public const string Key = "NoteDraft";

    public static NoteDraft Of(Note note) => new(note.Id, note.SectorId, note.Title, note.Content, note.Keywords);

    /// <summary>A saved note is found by its id, wherever it was moved; a new one by the sector it was started in.</summary>
    public bool IsOf(int noteId, int sectorId) => noteId is 0 ? NoteId is 0 && SectorId == sectorId : NoteId == noteId;

    public void PutIn(Note note)
    {
        note.Title = Title ?? string.Empty;
        note.Content = Content ?? string.Empty;
        note.Keywords = Keywords ?? string.Empty;
    }

    public string ToText() => JsonSerializer.Serialize(this, NoteDraftJsonContext.Default.NoteDraft);

    /// <summary>Null for no draft, or one that cannot be read.</summary>
    public static NoteDraft? FromText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        try
        {
            return JsonSerializer.Deserialize(text, NoteDraftJsonContext.Default.NoteDraft);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

// Source generated: the reflection serializer may lose this type to trimming in a Release build
[JsonSerializable(typeof(NoteDraft))]
public partial class NoteDraftJsonContext : JsonSerializerContext;
