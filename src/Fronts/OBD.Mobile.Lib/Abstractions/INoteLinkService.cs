namespace OBD.Mobile.Lib.Abstractions;

public interface INoteLinkService
{
    Task<IReadOnlyList<NoteLink>> GetByNoteAsync(int noteId);
    Task<int> InsertAsync(NoteLink link);
    Task<int> DeleteAsync(NoteLink link);

    /// <summary>
    /// Removes the link and gives the way back: taken back, the #word opens its sketch again, as long as the note and
    /// the sketch are both still there. Null when there is no such link.
    /// </summary>
    Task<UndoableChange?> TakeAsync(NoteLink link);

    /// <summary>Drops the links of <paramref name="note"/> that lead nowhere any more: their #word is no longer in its
    /// text, or their sketch no longer exists.</summary>
    Task DropDeadAsync(Note note);
}
