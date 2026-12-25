namespace OBD.Mobile.Lib.Models;

public record SearchResult(
    ResultType ResultType,
    string Title,
    string Subtitle,
    int Id,
    int SectorId,
    TypeNote NoteType,
    // A sensitive note, found because the search was unlocked: it leaves the results as soon as it is locked again
    bool IsSensitive = false);
