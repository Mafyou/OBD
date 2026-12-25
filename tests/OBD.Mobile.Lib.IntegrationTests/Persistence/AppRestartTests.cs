namespace OBD.Mobile.Lib.IntegrationTests.Persistence;

/// <summary>
/// What the user wrote is still there the next time the app starts: the database file is read again by a new
/// <see cref="DatabaseContext"/> once every connection of the previous run is closed.
/// </summary>
[Collection(SqliteCollection.Name)]
public class AppRestartTests
{
    [Fact]
    public async Task Notebook_ShouldSurviveAnAppRestart()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        int sectorId, personId, noteId, sketchId;
        using (var firstRun = workspace.BuildServices())
        {
            var sector = new Sector { Name = "Qualité" };
            _ = await firstRun.GetRequiredService<ISectorService>().InsertAsync(sector);
            var person = new Person { Name = "Élodie Carré", Position = "QA", SectorId = sector.Id, Memo = "Tests de non-régression" };
            _ = await firstRun.GetRequiredService<IPersonService>().InsertAsync(person);
            var note = new Note { SectorId = sector.Id, Content = "Voir #plan", Keywords = "qa" };
            var sketch = new Note { SectorId = sector.Id, Type = TypeNote.Sketch, Title = "plan", Content = Convert.ToBase64String([1, 2, 3]) };
            var notes = firstRun.GetRequiredService<INoteService>();
            _ = await notes.InsertAsync(note);
            _ = await notes.InsertAsync(sketch);
            _ = await firstRun.GetRequiredService<INoteLinkService>().InsertAsync(new NoteLink { NoteId = note.Id, Word = "plan", SketchId = sketch.Id });
            await firstRun.GetRequiredService<IWorkHabitsService>().SaveAsync(new WorkHabits { RegularMeetings = "Lundi 9h", ManagerId = person.Id });
            (sectorId, personId, noteId, sketchId) = (sector.Id, person.Id, note.Id, sketch.Id);
        }

        // Act
        TempWorkspace.SimulateAppRestart();
        using var secondRun = workspace.BuildServices();

        // Assert
        (await secondRun.GetRequiredService<ISectorService>().GetAsync(sectorId)).ShouldNotBeNull().Name.ShouldBe("Qualité");
        var savedPerson = (await secondRun.GetRequiredService<IPersonService>().GetAsync(personId)).ShouldNotBeNull();
        savedPerson.Name.ShouldBe("Élodie Carré");
        savedPerson.Memo.ShouldBe("Tests de non-régression");
        var savedSketch = (await secondRun.GetRequiredService<INoteService>().GetAsync(sketchId)).ShouldNotBeNull();
        Convert.FromBase64String(savedSketch.Content).ShouldBe(new byte[] { 1, 2, 3 });
        var link = (await secondRun.GetRequiredService<INoteLinkService>().GetByNoteAsync(noteId)).ShouldHaveSingleItem();
        link.SketchId.ShouldBe(sketchId);
        var habits = (await secondRun.GetRequiredService<IWorkHabitsService>().GetAsync()).ShouldNotBeNull();
        habits.ManagerId.ShouldBe(personId);
        habits.RegularMeetings.ShouldBe("Lundi 9h");
    }

    [Fact]
    public async Task WorkHabits_ShouldStayASingleRow_WhenSavedAgainAfterARestart()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        using (var firstRun = workspace.BuildServices())
            await firstRun.GetRequiredService<IWorkHabitsService>().SaveAsync(new WorkHabits { RemoteWorkDays = "Lundi" });
        TempWorkspace.SimulateAppRestart();
        using var secondRun = workspace.BuildServices();
        var service = secondRun.GetRequiredService<IWorkHabitsService>();

        // Act
        var habits = (await service.GetAsync()).ShouldNotBeNull();
        habits.RemoteWorkDays = "Lundi et jeudi";
        await service.SaveAsync(habits);

        // Assert
        var rows = await secondRun.GetRequiredService<DatabaseContext>().GetAllAsync<WorkHabits>();
        rows.ShouldHaveSingleItem().RemoteWorkDays.ShouldBe("Lundi et jeudi");
    }

    [Fact]
    public async Task Seeder_ShouldNotSeedAgain_WhenTheAppStartsOnANotebookAlreadySeeded()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        using (var firstRun = workspace.BuildServices())
            await firstRun.GetRequiredService<DataSeeder>().SeedAsync();
        TempWorkspace.SimulateAppRestart();
        using var secondRun = workspace.BuildServices();

        // Act
        await secondRun.GetRequiredService<DataSeeder>().SeedAsync();

        // Assert
        (await secondRun.GetRequiredService<ISectorService>().GetAllAsync()).Count.ShouldBe(5);
        (await secondRun.GetRequiredService<IPersonService>().GetAllAsync()).Count.ShouldBe(6);
    }

    [Fact]
    public void CrashState_ShouldReachTheNextLaunch_WhenTheAppCrashed()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        var crashedRun = new AppCrashStateService(workspace.Root);
        crashedRun.MarkAppStarted();
        crashedRun.RecordCrash(new InvalidOperationException("Sketch could not be saved"), "AppDomain.UnhandledException");

        // Act
        var nextLaunch = new AppCrashStateService(workspace.Root);
        var wasUnclean = nextLaunch.WasPreviousRunUnclean();
        var details = nextLaunch.GetLastCrashDetails();

        // Assert
        wasUnclean.ShouldBeTrue();
        details.ShouldNotBeNull();
        details.ShouldContain("Source: AppDomain.UnhandledException");
        details.ShouldContain("System.InvalidOperationException");
        details.ShouldContain("Sketch could not be saved");
    }

    [Fact]
    public void CrashState_ShouldBeCleanOnTheNextLaunch_WhenTheAppClosedCleanly()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        var run = new AppCrashStateService(workspace.Root);
        run.MarkAppStarted();

        // Act
        run.MarkAppClosedCleanly();
        var nextLaunch = new AppCrashStateService(workspace.Root);

        // Assert
        nextLaunch.WasPreviousRunUnclean().ShouldBeFalse();
        nextLaunch.GetLastCrashDetails().ShouldBeNull();
    }

    [Fact]
    public void CrashState_ShouldBeGoneForEveryLaunch_OnceCleared()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        var run = new AppCrashStateService(workspace.Root);
        run.MarkAppStarted();
        run.RecordCrash(new TimeoutException("Slow disk"), "TaskScheduler.UnobservedTaskException");

        // Act
        new AppCrashStateService(workspace.Root).ClearCrashData();

        // Assert
        var later = new AppCrashStateService(workspace.Root);
        later.WasPreviousRunUnclean().ShouldBeFalse();
        later.GetLastCrashDetails().ShouldBeNull();
        Directory.EnumerateFiles(workspace.Root).ShouldBeEmpty();
    }

    [Fact]
    public async Task PhotoOfANote_ShouldSurviveAnAppRestart_AndTheOnesLeftBehindGoAtTheNextLaunch()
    {
        // Arrange
        using var workspace = new TempWorkspace();
        int noteId;
        string photo, leftBehind;
        using (var firstRun = workspace.BuildServices())
        {
            var photos = firstRun.GetRequiredService<INotePhotoStore>();
            photo = await photos.SaveAsync(new MemoryStream([0xFF, 0xD8, 1, 2]), TestContext.Current.CancellationToken);
            // Chosen for a note that was never saved
            leftBehind = await photos.SaveAsync(new MemoryStream([0xFF, 0xD8, 3, 4]), TestContext.Current.CancellationToken);
            var note = new Note { Title = "Badge", Photo = photo };
            _ = await firstRun.GetRequiredService<INoteService>().InsertAsync(note);
            noteId = note.Id;
        }

        // Act
        TempWorkspace.SimulateAppRestart();
        using var secondRun = workspace.BuildServices();
        var swept = await secondRun.GetRequiredService<INoteService>().SweepPhotosAsync();

        // Assert
        swept.ShouldBe(1);
        var saved = (await secondRun.GetRequiredService<INoteService>().GetAsync(noteId)).ShouldNotBeNull();
        saved.Photo.ShouldBe(photo);
        var store = secondRun.GetRequiredService<INotePhotoStore>();
        File.ReadAllBytes(store.PathOf(saved.Photo)).ShouldBe(new byte[] { 0xFF, 0xD8, 1, 2 });
        store.Exists(leftBehind).ShouldBeFalse();
    }

    /// <summary>The notes table as version 3.2 wrote it, before a note could hold a photo.</summary>
    [Table("Note")]
    private sealed class NoteOf32
    {
        [PrimaryKey, AutoIncrement] public int Id { get; set; }
        public int SectorId { get; set; }
        public TypeNote Type { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string Keywords { get; set; } = string.Empty;
        public bool IsSensitive { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    [Fact]
    public async Task Notebook_WrittenBeforePhotosExisted_ShouldBeReadAsItWas_AndTakeAPhoto()
    {
        // Arrange: the database of the installed version, without the Photo column
        using var workspace = new TempWorkspace();
        var writtenAt = new DateTime(2026, 3, 3, 14, 5, 0, DateTimeKind.Utc);
        var old = new SQLiteAsyncConnection(workspace.DatabasePath, SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.SharedCache);
        _ = await old.CreateTableAsync<NoteOf32>();
        _ = await old.InsertAsync(new NoteOf32 { SectorId = 4, Title = "Accès", Content = "Voir #plan", Keywords = "badge", CreatedAt = writtenAt });
        _ = await old.InsertAsync(new NoteOf32 { SectorId = 4, Type = TypeNote.Sketch, Title = "plan", Content = Convert.ToBase64String([1, 2, 3]), IsSensitive = true, CreatedAt = writtenAt });
        (await old.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM pragma_table_info('Note') WHERE name = 'Photo'")).ShouldBe(0);
        TempWorkspace.SimulateAppRestart();

        // Act: the new version opens it
        using var provider = workspace.BuildServices();
        var notes = provider.GetRequiredService<INoteService>();
        var listed = await notes.GetBySectorAsync(4);
        var sensitive = await notes.GetSensitiveAsync();
        var note = (await notes.GetAsync(listed.ShouldHaveSingleItem().Id)).ShouldNotBeNull();
        var swept = await notes.SweepPhotosAsync();
        note.Photo = await provider.GetRequiredService<INotePhotoStore>().SaveAsync(new MemoryStream([0xFF, 0xD8, 1]), TestContext.Current.CancellationToken);
        _ = await notes.UpdateAsync(note);

        // Assert: nothing lost, nothing twice
        swept.ShouldBe(0);
        listed.ShouldHaveSingleItem().Photo.ShouldBeEmpty();
        note.Title.ShouldBe("Accès");
        note.Content.ShouldBe("Voir #plan");
        note.Keywords.ShouldBe("badge");
        note.SectorId.ShouldBe(4);
        note.CreatedAt.ShouldBe(writtenAt);
        var sketch = (await notes.GetAsync(sensitive.ShouldHaveSingleItem().Id)).ShouldNotBeNull();
        sketch.Photo.ShouldBeEmpty();
        sketch.IsSensitive.ShouldBeTrue();
        Convert.FromBase64String(sketch.Content).ShouldBe(new byte[] { 1, 2, 3 });
        var all = await provider.GetRequiredService<DatabaseContext>().GetAllAsync<Note>();
        all.Count.ShouldBe(2);
        all.Single(n => n.Id == note.Id).Photo.ShouldBe(note.Photo);
    }
}
