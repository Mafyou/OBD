namespace OBD.Mobile.Lib.UnitTests.Services;

[Collection("DatabaseTests")]
public class NoteServiceTests
{
    [Fact]
    public async Task Lists_ShouldShowTheNewestNotesFirst()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var day = new DateTime(2026, 3, 3, 12, 0, 0, DateTimeKind.Utc);
        foreach (var sensitive in (bool[])[false, true])
        {
            _ = await db.InsertAsync(new Note { SectorId = 1, Type = TypeNote.Photo, Title = "p middle", IsSensitive = sensitive, CreatedAt = day });
            _ = await db.InsertAsync(new Note { SectorId = 1, Type = TypeNote.Photo, Title = "p new", IsSensitive = sensitive, CreatedAt = day.AddDays(1) });
            _ = await db.InsertAsync(new Note { SectorId = 1, Type = TypeNote.Photo, Title = "p old", IsSensitive = sensitive, CreatedAt = day.AddDays(-1) });
        }

        var service = TestDatabaseHelper.Notes(db);

        string[] expected = ["p new", "p middle", "p old"];
        (await service.GetBySectorAsync(1)).Select(note => note.Title).ShouldBe(expected);
        (await service.GetSensitiveAsync()).Select(note => note.Title).ShouldBe(expected);
        (await service.SearchAsync("p ")).Select(note => note.Title).ShouldBe(expected);
        (await service.GetVisualsAsync()).Where(note => !note.IsSensitive).Select(note => note.Title).ShouldBe(expected);
    }

    [Fact]
    public async Task GetBySectorAsync_ShouldReturnOnlyNonSensitiveNotesForSector()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var sector = new Sector { Name = "Engineering" };
        _ = await db.InsertAsync(sector);

        _ = await db.InsertAsync(new Note { SectorId = sector.Id, Content = "Visible", Keywords = "abc", IsSensitive = false });
        _ = await db.InsertAsync(new Note { SectorId = sector.Id, Content = "Secret", Keywords = "abc", IsSensitive = true });

        var service = TestDatabaseHelper.Notes(db);

        var notes = await service.GetBySectorAsync(sector.Id);

        notes.Count.ShouldBe(1);
        notes[0].Content.ShouldBe("Visible");
    }

    [Fact]
    public async Task GetSensitiveAsync_ShouldReturnOnlySensitiveNotes()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        _ = await db.InsertAsync(new Note { Content = "Visible", Keywords = "x", IsSensitive = false });
        _ = await db.InsertAsync(new Note { Content = "Hidden", Keywords = "x", IsSensitive = true });

        var service = TestDatabaseHelper.Notes(db);

        var notes = await service.GetSensitiveAsync();

        notes.Count.ShouldBe(1);
        notes[0].Content.ShouldBe("Hidden");
    }

    [Fact]
    public async Task SearchAsync_ShouldSearchTitleContentAndKeywords_AndExcludeSensitive()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        _ = await db.InsertAsync(new Note { Title = "Topic", Content = "x", Keywords = "x", IsSensitive = false });
        _ = await db.InsertAsync(new Note { Title = "x", Content = "Keyword in content", Keywords = "x", IsSensitive = false });
        _ = await db.InsertAsync(new Note { Title = "x", Content = "x", Keywords = "magic", IsSensitive = false });
        _ = await db.InsertAsync(new Note { Title = "Topic", Content = "Sensitive hit", Keywords = "magic", IsSensitive = true });

        var service = TestDatabaseHelper.Notes(db);

        var titleMatches = await service.SearchAsync("Topic");
        var contentMatches = await service.SearchAsync("content");
        var keywordMatches = await service.SearchAsync("magic");

        titleMatches.Count.ShouldBe(1);
        contentMatches.Count.ShouldBe(1);
        keywordMatches.Count.ShouldBe(1);
        keywordMatches[0].IsSensitive.ShouldBeFalse();
    }

    [Fact]
    public async Task CrudMethods_ShouldInsertUpdateGetAndDelete()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var service = TestDatabaseHelper.Notes(db);
        var note = new Note { Content = "Before", Keywords = "k" };

        var insertCount = await service.InsertAsync(note);
        note.Content = "After";
        var updateCount = await service.UpdateAsync(note);
        var saved = await service.GetAsync(note.Id);
        var deleteCount = await service.DeleteAsync(note);
        var deleted = await service.GetAsync(note.Id);

        insertCount.ShouldBe(1);
        updateCount.ShouldBe(1);
        saved.ShouldNotBeNull();
        saved.Content.ShouldBe("After");
        deleteCount.ShouldBe(1);
        deleted.ShouldBeNull();
    }

    [Fact]
    public async Task Lists_ShouldLeaveSketchImagesOut_AndKeepTextContent()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var sector = new Sector { Name = "Engineering" };
        _ = await db.InsertAsync(sector);
        _ = await db.InsertAsync(new Note { SectorId = sector.Id, Type = TypeNote.Text, Content = "Daily at 9:30" });
        var sketch = new Note { SectorId = sector.Id, Type = TypeNote.Sketch, Title = "Plan", Content = "iVBORw0KGgo=" };
        _ = await db.InsertAsync(sketch);

        var service = TestDatabaseHelper.Notes(db);

        var notes = await service.GetBySectorAsync(sector.Id);
        var visuals = await service.GetVisualsAsync();

        notes.Count.ShouldBe(2);
        notes.Single(n => n.Type is TypeNote.Text).Content.ShouldBe("Daily at 9:30");
        var listed = notes.Single(n => n.Type is TypeNote.Sketch);
        listed.Content.ShouldBeEmpty();
        listed.Title.ShouldBe("Plan");
        visuals.ShouldHaveSingleItem().Id.ShouldBe(sketch.Id);
        (await service.GetAsync(sketch.Id))!.Content.ShouldBe("iVBORw0KGgo=");
    }

    [Fact]
    public async Task SearchAsync_ShouldNotMatchTheBase64OfASketch()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        _ = await db.InsertAsync(new Note { Type = TypeNote.Sketch, Title = "Plan", Content = "iVBORw0KGgoAAAANSUhEUg==" });

        var notes = await TestDatabaseHelper.Notes(db).SearchAsync("KGgo");

        notes.ShouldBeEmpty();
    }

    [Fact]
    public async Task SearchAsync_ShouldSearchPercentAndUnderscoreAsThemselves()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        _ = await db.InsertAsync(new Note { Content = "Bonus of 10% in March" });
        _ = await db.InsertAsync(new Note { Content = "Bonus of 10 euros" });
        _ = await db.InsertAsync(new Note { Content = "file_name.txt" });
        _ = await db.InsertAsync(new Note { Content = "filename.txt" });

        var service = TestDatabaseHelper.Notes(db);

        (await service.SearchAsync("10%")).ShouldHaveSingleItem().Content.ShouldBe("Bonus of 10% in March");
        (await service.SearchAsync("e_n")).ShouldHaveSingleItem().Content.ShouldBe("file_name.txt");
    }

    [Fact]
    public async Task SetSensitiveAsync_ShouldOnlyChangeTheFlag()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var sketch = new Note { Type = TypeNote.Sketch, Title = "Plan", Content = "iVBORw0KGgo=" };
        _ = await db.InsertAsync(sketch);
        var service = TestDatabaseHelper.Notes(db);

        await service.SetSensitiveAsync(sketch.Id, isSensitive: true);

        var saved = await service.GetAsync(sketch.Id);
        saved!.IsSensitive.ShouldBeTrue();
        saved.Content.ShouldBe("iVBORw0KGgo=");
        (await service.GetSensitiveAsync()).ShouldHaveSingleItem().Id.ShouldBe(sketch.Id);
    }

    [Fact]
    public async Task DeleteAsync_ShouldDeleteTheLinksFromAndToTheNote()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var text = new Note { Content = "See #plan" };
        var sketch = new Note { Type = TypeNote.Sketch, Title = "Plan" };
        var other = new Note { Content = "Another #plan" };
        _ = await db.InsertAsync(text);
        _ = await db.InsertAsync(sketch);
        _ = await db.InsertAsync(other);
        _ = await db.InsertAsync(new NoteLink { NoteId = text.Id, Word = "plan", SketchId = sketch.Id });
        _ = await db.InsertAsync(new NoteLink { NoteId = other.Id, Word = "plan", SketchId = sketch.Id });
        var unrelated = new NoteLink { NoteId = other.Id, Word = "map", SketchId = 999 };
        _ = await db.InsertAsync(unrelated);

        var deleted = await TestDatabaseHelper.Notes(db).DeleteAsync(sketch);

        deleted.ShouldBe(1);
        (await db.GetAsync<Note>(sketch.Id)).ShouldBeNull();
        (await db.GetAllAsync<NoteLink>()).ShouldHaveSingleItem().Id.ShouldBe(unrelated.Id);
    }

    [Fact]
    public async Task TakeAsync_ShouldDeleteTheNoteAndItsLinks_AndBringThemBackAsTheyWere()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (sector, _, _) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        var written = new DateTime(2026, 3, 3, 14, 5, 0, DateTimeKind.Utc);
        var sketch = new Note { SectorId = sector.Id, Type = TypeNote.Sketch, Title = "Plan", Content = "iVBORw0KGgo=", CreatedAt = written };
        var text = new Note { SectorId = sector.Id, Title = "Accès", Content = "Voir #plan", Keywords = "badge", IsSensitive = true, CreatedAt = written };
        _ = await db.InsertAsync(sketch);
        _ = await db.InsertAsync(text);
        var link = new NoteLink { NoteId = text.Id, Word = "plan", SketchId = sketch.Id };
        _ = await db.InsertAsync(link);
        var service = TestDatabaseHelper.Notes(db);

        var change = await service.TakeAsync(text.Id);
        var whileDeleted = await db.GetAsync<Note>(text.Id);
        var linksWhileDeleted = await db.GetAllAsync<NoteLink>();
        var takenBack = await change.ShouldNotBeNull().TakeBackAsync();

        whileDeleted.ShouldBeNull();
        linksWhileDeleted.ShouldBeEmpty();
        takenBack.ShouldBeTrue();
        var back = (await db.GetAsync<Note>(text.Id)).ShouldNotBeNull();
        back.SectorId.ShouldBe(sector.Id);
        back.Type.ShouldBe(TypeNote.Text);
        back.Title.ShouldBe("Accès");
        back.Content.ShouldBe("Voir #plan");
        back.Keywords.ShouldBe("badge");
        back.IsSensitive.ShouldBeTrue();
        back.CreatedAt.ShouldBe(written);
        var linkBack = (await db.GetAllAsync<NoteLink>()).ShouldHaveSingleItem();
        linkBack.Id.ShouldBe(link.Id);
        linkBack.Word.ShouldBe("plan");
        linkBack.SketchId.ShouldBe(sketch.Id);
    }

    [Fact]
    public async Task TakeAsync_ShouldBringASketchBackWithItsImage_AndTheLinksThatLedToIt()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var sketch = new Note { Type = TypeNote.Sketch, Title = "Plan", Content = "iVBORw0KGgo=" };
        var text = new Note { Content = "Voir #plan" };
        _ = await db.InsertAsync(sketch);
        _ = await db.InsertAsync(text);
        _ = await db.InsertAsync(new NoteLink { NoteId = text.Id, Word = "plan", SketchId = sketch.Id });
        var service = TestDatabaseHelper.Notes(db);

        var change = await service.TakeAsync(sketch.Id);
        var takenBack = await change.ShouldNotBeNull().TakeBackAsync();

        takenBack.ShouldBeTrue();
        (await db.GetAsync<Note>(sketch.Id)).ShouldNotBeNull().Content.ShouldBe("iVBORw0KGgo=");
        (await db.GetAllAsync<NoteLink>()).ShouldHaveSingleItem().SketchId.ShouldBe(sketch.Id);
    }

    [Fact]
    public async Task TakeAsync_ShouldKeepTheIdFree_ForTheNoteToComeBackUnderIt()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var note = new Note { Content = "Première" };
        _ = await db.InsertAsync(note);
        var service = TestDatabaseHelper.Notes(db);

        var change = await service.TakeAsync(note.Id);
        var writtenSince = new Note { Content = "Écrite depuis" };
        _ = await service.InsertAsync(writtenSince);
        var takenBack = await change.ShouldNotBeNull().TakeBackAsync();

        takenBack.ShouldBeTrue();
        writtenSince.Id.ShouldNotBe(note.Id);
        (await db.GetAsync<Note>(note.Id)).ShouldNotBeNull().Content.ShouldBe("Première");
        (await db.GetAsync<Note>(writtenSince.Id)).ShouldNotBeNull().Content.ShouldBe("Écrite depuis");
        (await db.GetAllAsync<Note>()).Count.ShouldBe(2);
    }

    [Fact]
    public async Task TakeAsync_ShouldNotBringBackALink_WhoseOtherNoteWasDeletedSince()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var sketch = new Note { Type = TypeNote.Sketch, Title = "Plan" };
        var text = new Note { Content = "Voir #plan" };
        _ = await db.InsertAsync(sketch);
        _ = await db.InsertAsync(text);
        _ = await db.InsertAsync(new NoteLink { NoteId = text.Id, Word = "plan", SketchId = sketch.Id });
        var service = TestDatabaseHelper.Notes(db);

        var change = await service.TakeAsync(text.Id);
        _ = await service.DeleteAsync(sketch);
        var takenBack = await change.ShouldNotBeNull().TakeBackAsync();

        takenBack.ShouldBeTrue();
        (await db.GetAsync<Note>(text.Id)).ShouldNotBeNull();
        (await db.GetAllAsync<NoteLink>()).ShouldBeEmpty();
    }

    [Fact]
    public async Task TakeAsync_ShouldGiveNothingToTakeBack_ForANoteThatDoesNotExist()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();

        var change = await TestDatabaseHelper.Notes(db).TakeAsync(404);

        change.ShouldBeNull();
    }

    [Fact]
    public async Task DeleteAsync_ShouldTellNothingWasDeleted_ForANoteThatDoesNotExist()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();

        var deleted = await TestDatabaseHelper.Notes(db).DeleteAsync(new Note { Id = 404 });

        deleted.ShouldBe(0);
    }

    [Fact]
    public async Task MoveAsync_ShouldOnlyChangeTheSector_AndTakeTheNoteBackWhereItWas()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (sector, _, _) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        var target = new Sector { Name = "Design" };
        _ = await db.InsertAsync(target);
        var written = new DateTime(2026, 3, 3, 14, 5, 0, DateTimeKind.Utc);
        var sketch = new Note { SectorId = sector.Id, Type = TypeNote.Sketch, Title = "Plan", Content = "iVBORw0KGgo=", IsSensitive = true, CreatedAt = written };
        _ = await db.InsertAsync(sketch);
        var service = TestDatabaseHelper.Notes(db);

        var move = await service.MoveAsync(sketch.Id, target.Id);
        var moved = (await db.GetAsync<Note>(sketch.Id)).ShouldNotBeNull();
        var takenBack = await move.ShouldNotBeNull().TakeBackAsync();

        moved.SectorId.ShouldBe(target.Id);
        moved.Title.ShouldBe("Plan");
        moved.Content.ShouldBe("iVBORw0KGgo=");
        moved.IsSensitive.ShouldBeTrue();
        moved.CreatedAt.ShouldBe(written);
        takenBack.ShouldBeTrue();
        (await db.GetAsync<Note>(sketch.Id)).ShouldNotBeNull().SectorId.ShouldBe(sector.Id);
    }

    [Fact]
    public async Task MoveAsync_ShouldMoveNothing_ToTheSameSectorOrOneThatDoesNotExist_NorANoteThatDoesNotExist()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (sector, note, _) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        var service = TestDatabaseHelper.Notes(db);

        var toItsOwn = await service.MoveAsync(note.Id, sector.Id);
        var toNowhere = await service.MoveAsync(note.Id, 404);
        var ofNothing = await service.MoveAsync(404, sector.Id);

        toItsOwn.ShouldBeNull();
        toNowhere.ShouldBeNull();
        ofNothing.ShouldBeNull();
        (await db.GetAsync<Note>(note.Id)).ShouldNotBeNull().SectorId.ShouldBe(sector.Id);
    }

    [Fact]
    public async Task MoveAsync_ShouldNotTakeTheNoteBack_OnceItWasMovedAgain()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (_, note, _) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        var design = new Sector { Name = "Design" };
        var product = new Sector { Name = "Product" };
        _ = await db.InsertAsync(design);
        _ = await db.InsertAsync(product);
        var service = TestDatabaseHelper.Notes(db);

        var first = await service.MoveAsync(note.Id, design.Id);
        _ = await service.MoveAsync(note.Id, product.Id);
        var takenBack = await first.ShouldNotBeNull().TakeBackAsync();

        takenBack.ShouldBeFalse();
        (await db.GetAsync<Note>(note.Id)).ShouldNotBeNull().SectorId.ShouldBe(product.Id);
    }

    [Fact]
    public async Task MoveAsync_ShouldLeaveTheNoteWhereItIs_WhenTheSectorItLeftWasDeletedSince()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (sector, note, _) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        var design = new Sector { Name = "Design" };
        _ = await db.InsertAsync(design);
        var service = TestDatabaseHelper.Notes(db);

        var move = await service.MoveAsync(note.Id, design.Id);
        _ = await TestDatabaseHelper.Sectors(db).DeleteAsync(sector);
        var takenBack = await move.ShouldNotBeNull().TakeBackAsync();

        takenBack.ShouldBeFalse();
        (await db.GetAsync<Note>(note.Id)).ShouldNotBeNull().SectorId.ShouldBe(design.Id);
    }

    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

    private static Task<string> SavePhotoAsync(INotePhotoStore photos) =>
        photos.SaveAsync(new MemoryStream(JpegBytes), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Lists_ShouldCarryThePhotoOfEachNote()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (sector, note, _) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        var service = TestDatabaseHelper.Notes(db);
        _ = await service.InsertAsync(new Note { SectorId = sector.Id, Title = "Badge", Photo = "badge.jpg" });

        var bySector = await service.GetBySectorAsync(sector.Id);

        bySector.Single(n => n.Title == "Badge").Photo.ShouldBe("badge.jpg");
        bySector.Single(n => n.Id == note.Id).Photo.ShouldBeEmpty();
        (await service.GetAsync(note.Id)).ShouldNotBeNull().Photo.ShouldBeEmpty();
    }

    [Fact]
    public async Task TakeAsync_ShouldKeepThePhotoOnThePhone_AndBringTheNoteBackWithIt()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var photos = TestDatabaseHelper.CreatePhotoStore();
        var service = TestDatabaseHelper.Notes(db, photos);
        var note = new Note { Title = "Badge", Content = "Porte B", IsSensitive = true, Photo = await SavePhotoAsync(photos) };
        _ = await service.InsertAsync(note);

        var change = (await service.TakeAsync(note.Id)).ShouldNotBeNull();
        var isKeptWhileDeleted = photos.Exists(note.Photo);
        var takenBack = await change.TakeBackAsync();
        await change.ForgetAsync();

        isKeptWhileDeleted.ShouldBeTrue();
        takenBack.ShouldBeTrue();
        var back = (await service.GetAsync(note.Id)).ShouldNotBeNull();
        back.Photo.ShouldBe(note.Photo);
        back.IsSensitive.ShouldBeTrue();
        File.ReadAllBytes(photos.PathOf(back.Photo)).ShouldBe(JpegBytes);
    }

    [Fact]
    public async Task TakeAsync_ShouldEraseThePhoto_OnceTheWayBackIsLetGo()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var photos = TestDatabaseHelper.CreatePhotoStore();
        var service = TestDatabaseHelper.Notes(db, photos);
        var note = new Note { Title = "Badge", Photo = await SavePhotoAsync(photos) };
        var kept = new Note { Title = "Plan", Photo = await SavePhotoAsync(photos) };
        _ = await service.InsertAsync(note);
        _ = await service.InsertAsync(kept);

        var change = (await service.TakeAsync(note.Id)).ShouldNotBeNull();
        await change.ForgetAsync();

        photos.Names().ShouldBe([kept.Photo]);
        (await change.TakeBackAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteAsync_ShouldEraseThePhotoOfTheNote()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var photos = TestDatabaseHelper.CreatePhotoStore();
        var service = TestDatabaseHelper.Notes(db, photos);
        var note = new Note { Title = "Badge", Photo = await SavePhotoAsync(photos) };
        _ = await service.InsertAsync(note);

        var deleted = await service.DeleteAsync(note);

        deleted.ShouldBe(1);
        photos.Names().ShouldBeEmpty();
    }

    [Fact]
    public async Task SweepPhotosAsync_ShouldEraseOnlyThePhotosNoNoteHolds()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var photos = TestDatabaseHelper.CreatePhotoStore();
        var service = TestDatabaseHelper.Notes(db, photos);
        var held = await SavePhotoAsync(photos);
        var heldBySensitive = await SavePhotoAsync(photos);
        _ = await SavePhotoAsync(photos);
        _ = await SavePhotoAsync(photos);
        _ = await service.InsertAsync(new Note { Title = "Badge", Photo = held });
        _ = await service.InsertAsync(new Note { Title = "Paie", IsSensitive = true, Photo = heldBySensitive });
        _ = await service.InsertAsync(new Note { Title = "Sans photo" });

        var swept = await service.SweepPhotosAsync();
        var sweptAgain = await service.SweepPhotosAsync();

        swept.ShouldBe(2);
        sweptAgain.ShouldBe(0);
        photos.Names().ShouldBe([held, heldBySensitive], ignoreOrder: true);
    }

    [Fact]
    public async Task SweepPhotosAsync_ShouldDoNothing_WithoutAnyPhoto()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        _ = await TestDatabaseHelper.SeedBasicDataAsync(db);

        var swept = await TestDatabaseHelper.Notes(db).SweepPhotosAsync();

        swept.ShouldBe(0);
    }

    [Fact]
    public async Task SearchAsync_ShouldAlsoFindTheSensitiveNotes_OnlyWhenAskedTo()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        _ = await db.InsertAsync(new Note { Title = "Budget", Content = "Enveloppe du trimestre" });
        _ = await db.InsertAsync(new Note { Title = "Paie", Content = "Budget des augmentations", IsSensitive = true });
        _ = await db.InsertAsync(new Note { Title = "Entretien", Keywords = "budget", IsSensitive = true });
        _ = await db.InsertAsync(new Note { Type = TypeNote.Sketch, Title = "Budget en image", Content = "iVBORw0KGgo=", IsSensitive = true });
        _ = await db.InsertAsync(new Note { Title = "Congés", Content = "Rien à voir", IsSensitive = true });
        var service = TestDatabaseHelper.Notes(db);

        var locked = await service.SearchAsync("budget");
        var lockedExplicitly = await service.SearchAsync("budget", includeSensitive: false);
        var unlocked = await service.SearchAsync("budget", includeSensitive: true);

        locked.ShouldHaveSingleItem().Title.ShouldBe("Budget");
        lockedExplicitly.ShouldHaveSingleItem().Title.ShouldBe("Budget");
        unlocked.Select(note => note.Title).ShouldBe(["Budget", "Paie", "Entretien", "Budget en image"], ignoreOrder: true);
        unlocked.Count(note => note.IsSensitive).ShouldBe(3);
        unlocked.Single(note => note.Type is TypeNote.Sketch).Content.ShouldBeEmpty();
    }

    [Fact]
    public async Task SearchAsync_ShouldNotMatchTheBase64OfASensitiveSketch_EvenUnlocked()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        _ = await db.InsertAsync(new Note { Type = TypeNote.Sketch, Title = "Organigramme", Content = "iVBORw0KGgo=", IsSensitive = true });

        var found = await TestDatabaseHelper.Notes(db).SearchAsync("KGgo", includeSensitive: true);

        found.ShouldBeEmpty();
    }

    [Fact]
    public async Task TakeAsync_ShouldBringASketchBackWithoutItsLink_WhenTheWordWasLinkedToAnotherSince()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var note = new Note { Content = "Voir #plan" };
        var sketch = new Note { Type = TypeNote.Sketch, Title = "A", Content = "iVBORw0KGgo=" };
        var other = new Note { Type = TypeNote.Sketch, Title = "B" };
        _ = await db.InsertAsync(note);
        _ = await db.InsertAsync(sketch);
        _ = await db.InsertAsync(other);
        _ = await db.InsertAsync(new NoteLink { NoteId = note.Id, Word = "plan", SketchId = sketch.Id });
        var service = TestDatabaseHelper.Notes(db);

        var change = (await service.TakeAsync(sketch.Id)).ShouldNotBeNull();
        _ = await db.InsertAsync(new NoteLink { NoteId = note.Id, Word = "Plan", SketchId = other.Id });
        var takenBack = await change.TakeBackAsync();

        takenBack.ShouldBeTrue();
        (await service.GetAsync(sketch.Id)).ShouldNotBeNull().Content.ShouldBe("iVBORw0KGgo=");
        (await db.GetAllAsync<NoteLink>()).ShouldHaveSingleItem().SketchId.ShouldBe(other.Id);
    }
}
