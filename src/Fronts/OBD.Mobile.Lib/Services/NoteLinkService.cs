namespace OBD.Mobile.Lib.Services;

public class NoteLinkService(DatabaseContext db) : INoteLinkService
{
    public Task<IReadOnlyList<NoteLink>> GetByNoteAsync(int noteId)
        => db.QueryAsync<NoteLink>("SELECT * FROM NoteLink WHERE NoteId = ?", noteId);

    public Task<int> InsertAsync(NoteLink link) => db.InsertAsync(link);

    public Task<int> DeleteAsync(NoteLink link) => db.DeleteAsync(link);

    public async Task<UndoableChange?> TakeAsync(NoteLink link)
    {
        if (await db.DeleteAsync(link) is 0)
            return null;

        return new UndoableChange(async () =>
        {
            await db.RunInTransactionAsync(conn => RowRestore.PutBackLinks(conn, [link]));
            return await db.GetAsync<NoteLink>(link.Id) is not null;
        });
    }

    public async Task DropDeadAsync(Note note)
    {
        var words = HashtagParser.Words(note.Content);
        foreach (var link in await GetByNoteAsync(note.Id).ConfigureAwait(false))
        {
            if (!words.Contains(link.Word))
                await db.DeleteAsync(link).ConfigureAwait(false);
        }

        await db.ExecuteAsync("DELETE FROM NoteLink WHERE NoteId = ? AND SketchId NOT IN (SELECT Id FROM Note)", note.Id).ConfigureAwait(false);
    }
}
