namespace OBD.Mobile.Lib.Abstractions;

public interface INoteLinkService
{
    Task<IReadOnlyList<NoteLink>> GetByNoteAsync(int noteId);
    Task<int> InsertAsync(NoteLink link);
    Task<int> DeleteAsync(NoteLink link);

    /// <summary>Drops the links of <paramref name="note"/> that lead nowhere any more: their #word is no longer in its
    /// text, or their sketch no longer exists.</summary>
    Task DropDeadAsync(Note note);
}
