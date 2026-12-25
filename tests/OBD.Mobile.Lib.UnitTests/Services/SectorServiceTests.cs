namespace OBD.Mobile.Lib.UnitTests.Services;

[Collection("DatabaseTests")]
public class SectorServiceTests
{
    [Fact]
    public async Task GetAllAsyncAndSearchAsync_ShouldFollowTheAlphabet_WhateverTheCaseAndTheAccents()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        _ = await db.InsertAsync(new Sector { Name = "Zoé" });
        _ = await db.InsertAsync(new Sector { Name = "bruno" });
        _ = await db.InsertAsync(new Sector { Name = "Élodie" });
        _ = await db.InsertAsync(new Sector { Name = "Alice" });
        var service = TestDatabaseHelper.Sectors(db);

        var all = await service.GetAllAsync();
        var found = await service.SearchAsync("o");

        all.Select(item => item.Name).ShouldBe(["Alice", "bruno", "Élodie", "Zoé"]);
        found.Select(item => item.Name).ShouldBe(["bruno", "Élodie", "Zoé"]);
    }

    [Fact]
    public async Task SearchAsync_ShouldFilterByName()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        _ = await db.InsertAsync(new Sector { Name = "Engineering" });
        _ = await db.InsertAsync(new Sector { Name = "Product" });

        var service = TestDatabaseHelper.Sectors(db);

        var matches = await service.SearchAsync("Prod");

        matches.Count.ShouldBe(1);
        matches[0].Name.ShouldBe("Product");
    }

    [Fact]
    public async Task CrudMethods_ShouldInsertUpdateGetAndDelete()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var service = TestDatabaseHelper.Sectors(db);
        var sector = new Sector { Name = "Ops" };

        var insertCount = await service.InsertAsync(sector);
        sector.Name = "Operations";
        var updateCount = await service.UpdateAsync(sector);
        var saved = await service.GetAsync(sector.Id);
        var deleteCount = await service.DeleteAsync(sector);
        var deleted = await service.GetAsync(sector.Id);

        insertCount.ShouldBe(1);
        updateCount.ShouldBe(1);
        saved.ShouldNotBeNull();
        saved.Name.ShouldBe("Operations");
        deleteCount.ShouldBe(1);
        deleted.ShouldBeNull();
    }

    [Fact]
    public async Task GetContentsAsync_ShouldCountTheNotesSensitiveOnesIncluded_AndThePeopleOfTheSectorOnly()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (sector, _, _) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        _ = await db.InsertAsync(new Note { SectorId = sector.Id, Content = "secret", IsSensitive = true });
        var other = new Sector { Name = "Other" };
        _ = await db.InsertAsync(other);
        _ = await db.InsertAsync(new Note { SectorId = other.Id, Content = "elsewhere" });
        _ = await db.InsertAsync(new Person { Name = "Bob", SectorId = other.Id });

        var contents = await TestDatabaseHelper.Sectors(db).GetContentsAsync(sector.Id);

        contents.ShouldBe(new SectorContents(Notes: 2, Persons: 1));
    }

    [Fact]
    public async Task GetContentsAsync_ShouldBeEmpty_ForASectorWithNothingInIt()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var sector = new Sector { Name = "Empty" };
        _ = await db.InsertAsync(sector);

        var contents = await TestDatabaseHelper.Sectors(db).GetContentsAsync(sector.Id);

        contents.IsEmpty.ShouldBeTrue();
    }

    [Fact]
    public async Task DeleteAsync_ShouldDeleteTheNotesAndPeopleOfTheSector_AndLeaveTheOthers()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (sector, note, person) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        var sensitive = new Note { SectorId = sector.Id, Content = "secret", IsSensitive = true };
        _ = await db.InsertAsync(sensitive);
        var other = new Sector { Name = "Other" };
        _ = await db.InsertAsync(other);
        var otherNote = new Note { SectorId = other.Id, Content = "kept" };
        _ = await db.InsertAsync(otherNote);
        var otherPerson = new Person { Name = "Bob", SectorId = other.Id };
        _ = await db.InsertAsync(otherPerson);

        var deleted = await TestDatabaseHelper.Sectors(db).DeleteAsync(sector);

        deleted.ShouldBe(1);
        (await db.GetAsync<Sector>(sector.Id)).ShouldBeNull();
        (await db.GetAsync<Note>(note.Id)).ShouldBeNull();
        (await db.GetAsync<Note>(sensitive.Id)).ShouldBeNull();
        (await db.GetAsync<Person>(person.Id)).ShouldBeNull();
        (await db.GetAsync<Sector>(other.Id)).ShouldNotBeNull();
        (await db.GetAsync<Note>(otherNote.Id)).ShouldNotBeNull();
        (await db.GetAsync<Person>(otherPerson.Id)).ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteAsync_ShouldDeleteTheLinksFromAndToTheNotesOfTheSector_Only()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (sector, note, _) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        var other = new Sector { Name = "Other" };
        _ = await db.InsertAsync(other);
        var otherNote = new Note { SectorId = other.Id, Content = "#plan" };
        _ = await db.InsertAsync(otherNote);
        var otherSketch = new Note { SectorId = other.Id, Type = TypeNote.Sketch };
        _ = await db.InsertAsync(otherSketch);
        var sketch = new Note { SectorId = sector.Id, Type = TypeNote.Sketch };
        _ = await db.InsertAsync(sketch);
        _ = await db.InsertAsync(new NoteLink { NoteId = note.Id, Word = "plan", SketchId = otherSketch.Id });
        _ = await db.InsertAsync(new NoteLink { NoteId = otherNote.Id, Word = "plan", SketchId = sketch.Id });
        var kept = new NoteLink { NoteId = otherNote.Id, Word = "map", SketchId = otherSketch.Id };
        _ = await db.InsertAsync(kept);

        _ = await TestDatabaseHelper.Sectors(db).DeleteAsync(sector);

        var links = await db.GetAllAsync<NoteLink>();
        links.Count.ShouldBe(1);
        links[0].Id.ShouldBe(kept.Id);
    }

    [Fact]
    public async Task DeleteAsync_ShouldClearTheManager_WhenTheManagerWasInTheSector()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (sector, _, person) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        _ = await db.InsertAsync(new WorkHabits { RegularMeetings = "Daily", ManagerId = person.Id });

        _ = await TestDatabaseHelper.Sectors(db).DeleteAsync(sector);

        var habits = await new WorkHabitsService(db).GetAsync();
        habits.ShouldNotBeNull();
        habits.ManagerId.ShouldBe(0);
        habits.RegularMeetings.ShouldBe("Daily");
    }

    [Fact]
    public async Task DeleteAsync_ShouldKeepTheManager_WhenTheManagerWasInAnotherSector()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (sector, _, _) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        var other = new Sector { Name = "Management" };
        _ = await db.InsertAsync(other);
        var manager = new Person { Name = "Sophie", SectorId = other.Id };
        _ = await db.InsertAsync(manager);
        _ = await db.InsertAsync(new WorkHabits { ManagerId = manager.Id });

        _ = await TestDatabaseHelper.Sectors(db).DeleteAsync(sector);

        (await new WorkHabitsService(db).GetAsync())!.ManagerId.ShouldBe(manager.Id);
    }

    [Fact]
    public async Task TakeAsync_ShouldDeleteAsDeleteAsyncDoes_AndBringEverythingBackAsItWas()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (sector, note, person) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        var sketch = new Note { SectorId = sector.Id, Type = TypeNote.Sketch, Title = "Plan", Content = "iVBORw0KGgo=", IsSensitive = true };
        _ = await db.InsertAsync(sketch);
        var other = new Sector { Name = "Other" };
        _ = await db.InsertAsync(other);
        var otherNote = new Note { SectorId = other.Id, Content = "Voir #plan" };
        _ = await db.InsertAsync(otherNote);
        _ = await db.InsertAsync(new NoteLink { NoteId = note.Id, Word = "plan", SketchId = sketch.Id });
        _ = await db.InsertAsync(new NoteLink { NoteId = otherNote.Id, Word = "plan", SketchId = sketch.Id });
        _ = await db.InsertAsync(new WorkHabits { RegularMeetings = "Daily", ManagerId = person.Id });
        var service = TestDatabaseHelper.Sectors(db);

        var change = await service.TakeAsync(sector);
        var sectorsWhileDeleted = await service.GetAllAsync();
        var notesWhileDeleted = await db.GetAllAsync<Note>();
        var linksWhileDeleted = await db.GetAllAsync<NoteLink>();
        var personsWhileDeleted = await db.GetAllAsync<Person>();
        var managerWhileDeleted = (await new WorkHabitsService(db).GetAsync())!.ManagerId;
        var takenBack = await change.ShouldNotBeNull().TakeBackAsync();

        sectorsWhileDeleted.ShouldHaveSingleItem().Id.ShouldBe(other.Id);
        notesWhileDeleted.ShouldHaveSingleItem().Id.ShouldBe(otherNote.Id);
        linksWhileDeleted.ShouldBeEmpty();
        personsWhileDeleted.ShouldBeEmpty();
        managerWhileDeleted.ShouldBe(0);
        takenBack.ShouldBeTrue();
        (await service.GetAsync(sector.Id)).ShouldNotBeNull().Name.ShouldBe("Engineering");
        var noteBack = (await db.GetAsync<Note>(note.Id)).ShouldNotBeNull();
        noteBack.SectorId.ShouldBe(sector.Id);
        noteBack.Title.ShouldBe("Welcome");
        noteBack.Content.ShouldBe("Team onboarding note");
        noteBack.Keywords.ShouldBe("onboarding,team");
        noteBack.CreatedAt.ShouldBe(note.CreatedAt);
        var sketchBack = (await db.GetAsync<Note>(sketch.Id)).ShouldNotBeNull();
        sketchBack.Content.ShouldBe("iVBORw0KGgo=");
        sketchBack.IsSensitive.ShouldBeTrue();
        (await db.GetAsync<Person>(person.Id)).ShouldNotBeNull().Name.ShouldBe("Alice Martin");
        (await db.GetAllAsync<NoteLink>()).Select(link => link.NoteId).ShouldBe([note.Id, otherNote.Id], ignoreOrder: true);
        (await new WorkHabitsService(db).GetAsync())!.ManagerId.ShouldBe(person.Id);
        (await db.GetAllAsync<Note>()).Count.ShouldBe(3);
    }

    [Fact]
    public async Task TakeAsync_ShouldBringTheSectorBackOnce()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var (sector, _, _) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        var service = TestDatabaseHelper.Sectors(db);

        var change = (await service.TakeAsync(sector)).ShouldNotBeNull();
        var first = await change.TakeBackAsync();
        var second = await change.TakeBackAsync();

        first.ShouldBeTrue();
        second.ShouldBeFalse();
        (await service.GetAllAsync()).Count.ShouldBe(1);
        (await db.GetAllAsync<Note>()).Count.ShouldBe(1);
        (await db.GetAllAsync<Person>()).Count.ShouldBe(1);
    }

    [Fact]
    public async Task TakeAsync_ShouldGiveNothingToTakeBack_ForASectorThatDoesNotExist()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();

        var change = await TestDatabaseHelper.Sectors(db).TakeAsync(new Sector { Id = 404 });

        change.ShouldBeNull();
    }

    [Fact]
    public async Task TakeAsync_ShouldKeepThePhotosOfItsNotes_AndBringThemBackWithTheSector()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var photos = TestDatabaseHelper.CreatePhotoStore();
        var (sector, note, _) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        note.Photo = await photos.SaveAsync(new MemoryStream([0xFF, 0xD8, 1]), TestContext.Current.CancellationToken);
        _ = await db.UpdateAsync(note);
        var service = TestDatabaseHelper.Sectors(db, photos);

        var change = (await service.TakeAsync(sector)).ShouldNotBeNull();
        var isKeptWhileDeleted = photos.Exists(note.Photo);
        var takenBack = await change.TakeBackAsync();
        await change.ForgetAsync();

        isKeptWhileDeleted.ShouldBeTrue();
        takenBack.ShouldBeTrue();
        (await db.GetAsync<Note>(note.Id)).ShouldNotBeNull().Photo.ShouldBe(note.Photo);
        photos.Exists(note.Photo).ShouldBeTrue();
    }

    [Fact]
    public async Task DeleteAsync_ShouldEraseThePhotosOfItsNotes_AndLeaveTheOthers()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var photos = TestDatabaseHelper.CreatePhotoStore();
        var (sector, note, _) = await TestDatabaseHelper.SeedBasicDataAsync(db);
        note.Photo = await photos.SaveAsync(new MemoryStream([0xFF, 0xD8, 1]), TestContext.Current.CancellationToken);
        _ = await db.UpdateAsync(note);
        var other = new Sector { Name = "Other" };
        _ = await db.InsertAsync(other);
        var kept = new Note { SectorId = other.Id, Title = "Plan", Photo = await photos.SaveAsync(new MemoryStream([0xFF, 0xD8, 2]), TestContext.Current.CancellationToken) };
        _ = await db.InsertAsync(kept);

        await TestDatabaseHelper.Sectors(db, photos).DeleteAsync(sector);

        photos.Names().ShouldBe([kept.Photo]);
    }
}
