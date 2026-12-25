namespace OBD.Mobile.Lib.Services;

public class NoteService(DatabaseContext db, INotePhotoStore photos) : INoteService
{
    // The image of a sketch (its Content, in base64) often weighs hundreds of kilobytes: lists only show its title, so
    // it stays in the database. 0 is TypeNote.Text, stored as a number.
    private const string ListColumns =
        "Id, SectorId, Type, Title, CASE WHEN Type = 0 THEN Content ELSE '' END AS Content, Keywords, IsSensitive, CreatedAt, Photo";

    // The last written on top; two written in the same instant (the examples of the first launch) in the order of their ids
    private const string NewestFirst = "ORDER BY CreatedAt DESC, Id DESC";

    public Task<IReadOnlyList<Note>> GetBySectorAsync(int sectorId)
        => db.QueryAsync<Note>($"SELECT {ListColumns} FROM Note WHERE SectorId = ? AND IsSensitive = 0 {NewestFirst}", sectorId);

    public Task<IReadOnlyList<Note>> GetSensitiveAsync()
        => db.QueryAsync<Note>($"SELECT {ListColumns} FROM Note WHERE IsSensitive = 1 {NewestFirst}");

    public Task<IReadOnlyList<Note>> GetVisualsAsync()
        => db.QueryAsync<Note>($"SELECT {ListColumns} FROM Note WHERE Type <> 0 {NewestFirst}");

    // The content of a sketch is its image in base64: a search matched its letters at random
    public Task<IReadOnlyList<Note>> SearchAsync(string query, bool includeSensitive = false)
    {
        var pattern = SqlLike.Contains(query);
        return db.QueryAsync<Note>(
            $"""
            SELECT {ListColumns} FROM Note
            WHERE ((Type = 0 AND Content LIKE ? {SqlLike.EscapeClause})
                OR Keywords LIKE ? {SqlLike.EscapeClause}
                OR Title LIKE ? {SqlLike.EscapeClause})
              AND (IsSensitive = 0 OR ?)
            {NewestFirst}
            """,
            pattern, pattern, pattern, includeSensitive);
    }

    public Task<Note?> GetAsync(int id) => db.GetAsync<Note>(id);

    public Task<int> InsertAsync(Note note) => db.InsertAsync(note);

    public Task<int> UpdateAsync(Note note) => db.UpdateAsync(note);

    public Task<int> SetSensitiveAsync(int noteId, bool isSensitive)
        => db.ExecuteAsync("UPDATE Note SET IsSensitive = ? WHERE Id = ?", isSensitive, noteId);

    // Only the sector, as SetSensitiveAsync only the flag: the image of a sketch is not read to be written again
    public async Task<UndoableChange?> MoveAsync(int noteId, int sectorId)
    {
        const string Move =
            "UPDATE Note SET SectorId = ? WHERE Id = ? AND SectorId = ? AND EXISTS (SELECT 1 FROM Sector WHERE Id = ?)";

        if (await db.QueryScalarsAsync<int>("SELECT SectorId FROM Note WHERE Id = ?", noteId) is not [var origin] || origin == sectorId)
            return null;

        if (await db.ExecuteAsync(Move, sectorId, noteId, origin, sectorId) is 0)
            return null;

        // Back only from where the move left it, to a sector that is still there
        return new UndoableChange(async () => await db.ExecuteAsync(Move, origin, noteId, sectorId, origin) > 0);
    }

    public async Task<int> DeleteAsync(Note note)
    {
        if (await TakeAsync(note.Id) is not { } change)
            return 0;

        await change.ForgetAsync();
        return 1;
    }

    // A link left behind pointed at a sketch that no longer exists, and opened an empty one
    public async Task<UndoableChange?> TakeAsync(int noteId)
    {
        Note? taken = null;
        List<NoteLink> links = [];
        await db.RunInTransactionAsync(conn =>
        {
            // Read whole, the image of a sketch included: it comes back exactly as it was
            taken = conn.Find<Note>(noteId);
            if (taken is null)
                return;

            links = conn.Query<NoteLink>("SELECT * FROM NoteLink WHERE NoteId = ? OR SketchId = ?", noteId, noteId);
            conn.Execute("DELETE FROM NoteLink WHERE NoteId = ? OR SketchId = ?", noteId, noteId);
            conn.Delete(taken);
        });

        // The file of the photo outlives the row for as long as the note can come back
        return taken is { } note
            ? new UndoableChange(() => PutBackAsync(note, links), () => PhotoCleanup.EraseUnheldAsync(db, photos, [note.Photo]))
            : null;
    }

    public async Task<int> SweepPhotosAsync()
    {
        // The files first, then the notes: a photo saved to a note meanwhile is among the ones held
        var files = photos.Names();
        var held = (await db.QueryScalarsAsync<string>("SELECT Photo FROM Note WHERE Photo IS NOT NULL AND Photo <> ''"))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var swept = 0;
        foreach (var file in files.Where(file => !held.Contains(file)))
        {
            photos.Delete(file);
            swept++;
        }

        return swept;
    }

    private async Task<bool> PutBackAsync(Note note, IReadOnlyList<NoteLink> links)
    {
        var isBack = false;
        await db.RunInTransactionAsync(conn =>
        {
            isBack = RowRestore.PutBack(conn, note, note.Id);
            if (isBack)
                RowRestore.PutBackLinks(conn, links);
        });
        return isBack;
    }
}
