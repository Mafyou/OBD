namespace OBD.Mobile.Lib.Abstractions;

/// <summary>
/// The notes of the notebook. The lists (<see cref="GetBySectorAsync"/>, <see cref="GetSensitiveAsync"/>,
/// <see cref="GetVisualsAsync"/>, <see cref="SearchAsync"/>) leave the image of a sketch out: they only show its title. The newest notes come first.
/// Open a note with <see cref="GetAsync"/> before changing it, never save a note of a list.
/// </summary>
public interface INoteService
{
    Task<IReadOnlyList<Note>> GetBySectorAsync(int sectorId);
    Task<IReadOnlyList<Note>> GetSensitiveAsync();

    /// <summary>Every sketch and photo, sensitive ones included, without their images.</summary>
    Task<IReadOnlyList<Note>> GetVisualsAsync();

    /// <summary>
    /// The notes whose title, words or keywords hold <paramref name="query"/>. The sensitive ones stay out of it, unless
    /// <paramref name="includeSensitive"/>: only for whoever just passed the check that opens them.
    /// </summary>
    Task<IReadOnlyList<Note>> SearchAsync(string query, bool includeSensitive = false);
    Task<Note?> GetAsync(int id);
    Task<int> InsertAsync(Note note);
    Task<int> UpdateAsync(Note note);

    /// <summary>Moves a note into the sensitive section, or out of it, without rewriting the rest of it.</summary>
    Task<int> SetSensitiveAsync(int noteId, bool isSensitive);

    /// <summary>
    /// Moves a note to another sector without rewriting the rest of it, and gives the way back: taken back, the note is
    /// in the sector it left, unless it was moved again or that sector deleted since. Null when nothing moved: no such
    /// note, no such sector, or the sector it is in already.
    /// </summary>
    Task<UndoableChange?> MoveAsync(int noteId, int sectorId);

    /// <summary>Deletes the note, the hashtag links from it or to it and the file of its photo, for good.</summary>
    Task<int> DeleteAsync(Note note);

    /// <summary>
    /// Deletes the note and the hashtag links from it or to it, and gives the way back: taken back, the note is as it
    /// was (text or image, photo, date, sector, sensitivity), under the same id, with its links. The file of its photo
    /// stays on the phone until the way back is let go. Null when there is no such note.
    /// </summary>
    Task<UndoableChange?> TakeAsync(int noteId);

    /// <summary>
    /// Erases the photos no note holds: picked and never saved, or left by an app closed before a deletion was final.
    /// How many went. For the launch of the app, before a note is opened: a photo picked in a note not saved yet is one
    /// of them.
    /// </summary>
    Task<int> SweepPhotosAsync();
}