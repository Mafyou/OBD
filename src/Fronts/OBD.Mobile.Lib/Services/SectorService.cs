namespace OBD.Mobile.Lib.Services;

public class SectorService(DatabaseContext db, INotePhotoStore photos) : ISectorService
{
    // Sorted here and not by SQLite, which puts « Équipe » after « Ventes »
    public async Task<IReadOnlyList<Sector>> GetAllAsync() => ByName(await db.GetAllAsync<Sector>().ConfigureAwait(false));

    public Task<Sector?> GetAsync(int id) => db.GetAsync<Sector>(id);

    private static IReadOnlyList<Sector> ByName(IReadOnlyList<Sector> sectors) =>
        [.. sectors.OrderBy(sector => sector.Name, StringComparer.CurrentCultureIgnoreCase)];

    public async Task<IReadOnlyList<Sector>> SearchAsync(string query)
        => ByName(await db.QueryAsync<Sector>($"SELECT * FROM Sector WHERE Name LIKE ? {SqlLike.EscapeClause}", SqlLike.Contains(query)).ConfigureAwait(false));

    public Task<int> InsertAsync(Sector sector) => db.InsertAsync(sector);

    public Task<int> UpdateAsync(Sector sector) => db.UpdateAsync(sector);

    public async Task<SectorContents> GetContentsAsync(int sectorId)
    {
        var notes = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Note WHERE SectorId = ?", sectorId).ConfigureAwait(false);
        var persons = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Person WHERE SectorId = ?", sectorId).ConfigureAwait(false);
        return new(notes, persons);
    }

    public async Task<int> DeleteAsync(Sector sector)
    {
        if (await TakeAsync(sector).ConfigureAwait(false) is not { } change)
            return 0;

        await change.ForgetAsync().ConfigureAwait(false);
        return 1;
    }

    // The notes and people of a deleted sector stayed behind, filed under a sector that no longer existed
    public async Task<UndoableChange?> TakeAsync(Sector sector)
    {
        Sector? taken = null;
        List<Note> notes = [];
        List<NoteLink> links = [];
        List<Person> persons = [];
        var manager = 0;
        await db.RunInTransactionAsync(conn =>
        {
            taken = conn.Find<Sector>(sector.Id);
            if (taken is null)
                return;

            // Read whole before they go, the images of the sketches included: they come back exactly as they were
            notes = conn.Query<Note>("SELECT * FROM Note WHERE SectorId = ?", sector.Id);
            links = conn.Query<NoteLink>(
                """
                SELECT * FROM NoteLink
                WHERE NoteId IN (SELECT Id FROM Note WHERE SectorId = ?)
                   OR SketchId IN (SELECT Id FROM Note WHERE SectorId = ?)
                """,
                sector.Id, sector.Id);
            persons = conn.Query<Person>("SELECT * FROM Person WHERE SectorId = ?", sector.Id);
            manager = conn.ExecuteScalar<int>(
                "SELECT COALESCE(MAX(ManagerId), 0) FROM WorkHabits WHERE ManagerId IN (SELECT Id FROM Person WHERE SectorId = ?)",
                sector.Id);

            conn.Execute(
                """
                DELETE FROM NoteLink
                WHERE NoteId IN (SELECT Id FROM Note WHERE SectorId = ?)
                   OR SketchId IN (SELECT Id FROM Note WHERE SectorId = ?)
                """,
                sector.Id, sector.Id);
            conn.Execute("DELETE FROM Note WHERE SectorId = ?", sector.Id);
            conn.Execute("UPDATE WorkHabits SET ManagerId = 0 WHERE ManagerId IN (SELECT Id FROM Person WHERE SectorId = ?)", sector.Id);
            conn.Execute("DELETE FROM Person WHERE SectorId = ?", sector.Id);
            conn.Delete(taken);
        }).ConfigureAwait(false);

        // The files of the photos outlive their notes for as long as the sector can come back
        return taken is { } row
            ? new UndoableChange(
                () => PutBackAsync(row, notes, links, persons, manager),
                () => PhotoCleanup.EraseUnheldAsync(db, photos, notes.Select(note => note.Photo)))
            : null;
    }

    private async Task<bool> PutBackAsync(Sector sector, IReadOnlyList<Note> notes, IReadOnlyList<NoteLink> links, IReadOnlyList<Person> persons, int manager)
    {
        var isBack = false;
        await db.RunInTransactionAsync(conn =>
        {
            isBack = RowRestore.PutBack(conn, sector, sector.Id);
            if (!isBack)
                return;

            foreach (var note in notes)
                _ = RowRestore.PutBack(conn, note, note.Id);
            foreach (var person in persons)
                _ = RowRestore.PutBack(conn, person, person.Id);
            RowRestore.PutBackLinks(conn, links);
            if (manager is not 0)
                RowRestore.PutBackManager(conn, manager);
        });
        return isBack;
    }
}
