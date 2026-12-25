namespace OBD.Mobile.Lib.UnitTests.TestInfrastructure;

public static class TestDatabaseHelper
{
    public static async Task<DatabaseContext> CreateCleanDatabaseContextAsync()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"obd-tests-{Guid.NewGuid():N}.db3");
        var db = new DatabaseContext(databasePath);

        _ = await db.GetAllAsync<Sector>();

        return db;
    }

    /// <summary>The photos of the notes, in a temp folder of its own.</summary>
    public static NotePhotoStore CreatePhotoStore() =>
        new(Path.Combine(Path.GetTempPath(), $"obd-tests-photos-{Guid.NewGuid():N}"));

    public static NoteService Notes(DatabaseContext db, INotePhotoStore? photos = null) => new(db, photos ?? CreatePhotoStore());

    public static SectorService Sectors(DatabaseContext db, INotePhotoStore? photos = null) => new(db, photos ?? CreatePhotoStore());

    public static DataExportService Export(DatabaseContext db, INotePhotoStore? photos = null) => new(db, photos ?? CreatePhotoStore());

    public static async Task<(Sector sector, Note note, Person person)> SeedBasicDataAsync(DatabaseContext db)
    {
        var sector = new Sector { Name = "Engineering" };
        _ = await db.InsertAsync(sector);

        var note = new Note
        {
            SectorId = sector.Id,
            Type = TypeNote.Text,
            Title = "Welcome",
            Content = "Team onboarding note",
            Keywords = "onboarding,team"
        };
        _ = await db.InsertAsync(note);

        var person = new Person
        {
            Name = "Alice Martin",
            Position = "Developer",
            SectorId = sector.Id,
            Memo = "Main contact"
        };
        _ = await db.InsertAsync(person);

        return (sector, note, person);
    }
}
