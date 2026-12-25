namespace OBD.Mobile.Lib.UnitTests.Services;

[Collection("DatabaseTests")]
public class NoteLinkServiceTests
{
    [Fact]
    public async Task GetByNoteAsync_ShouldReturnLinksForMatchingNoteOnly()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var note1 = new Note { Content = "n1", Keywords = "k" };
        var note2 = new Note { Content = "n2", Keywords = "k" };
        _ = await db.InsertAsync(note1);
        _ = await db.InsertAsync(note2);

        _ = await db.InsertAsync(new NoteLink { NoteId = note1.Id, Word = "alpha", SketchId = 1 });
        _ = await db.InsertAsync(new NoteLink { NoteId = note2.Id, Word = "beta", SketchId = 2 });

        var service = new NoteLinkService(db);

        var links = await service.GetByNoteAsync(note1.Id);

        links.Count.ShouldBe(1);
        links[0].Word.ShouldBe("alpha");
    }

    [Fact]
    public async Task DropDeadAsync_ShouldDropTheLinksOfALostWordOrALostSketch_AndKeepTheOthers()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var sketch = new Note { Type = TypeNote.Sketch, Title = "Plan" };
        var note = new Note { Content = "Voir #Plan et #autre" };
        var other = new Note { Content = "rien" };
        _ = await db.InsertAsync(sketch);
        _ = await db.InsertAsync(note);
        _ = await db.InsertAsync(other);
        _ = await db.InsertAsync(new NoteLink { NoteId = note.Id, Word = "plan", SketchId = sketch.Id });
        _ = await db.InsertAsync(new NoteLink { NoteId = note.Id, Word = "parti", SketchId = sketch.Id });
        _ = await db.InsertAsync(new NoteLink { NoteId = note.Id, Word = "autre", SketchId = 9999 });
        _ = await db.InsertAsync(new NoteLink { NoteId = other.Id, Word = "ailleurs", SketchId = sketch.Id });
        var service = new NoteLinkService(db);

        await service.DropDeadAsync(note);

        (await service.GetByNoteAsync(note.Id)).ShouldHaveSingleItem().Word.ShouldBe("plan");
        (await service.GetByNoteAsync(other.Id)).Count.ShouldBe(1);
    }

    [Fact]
    public async Task InsertAndDeleteAsync_ShouldPersistThenRemoveLink()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var note = new Note { Content = "n", Keywords = "k" };
        _ = await db.InsertAsync(note);

        var service = new NoteLinkService(db);
        var link = new NoteLink { NoteId = note.Id, Word = "bridge", SketchId = 10 };

        var insertCount = await service.InsertAsync(link);
        var afterInsert = await service.GetByNoteAsync(note.Id);
        var deleteCount = await service.DeleteAsync(link);
        var afterDelete = await service.GetByNoteAsync(note.Id);

        insertCount.ShouldBe(1);
        afterInsert.Count.ShouldBe(1);
        deleteCount.ShouldBe(1);
        afterDelete.ShouldBeEmpty();
    }

    [Fact]
    public async Task TakeAsync_ShouldRemoveTheLink_AndBringItBack()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var note = new Note { Content = "Voir #plan" };
        var sketch = new Note { Type = TypeNote.Sketch, Title = "Plan" };
        _ = await db.InsertAsync(note);
        _ = await db.InsertAsync(sketch);
        var service = new NoteLinkService(db);
        var link = new NoteLink { NoteId = note.Id, Word = "plan", SketchId = sketch.Id };
        _ = await service.InsertAsync(link);

        var change = await service.TakeAsync(link);
        var whileRemoved = await service.GetByNoteAsync(note.Id);
        var takenBack = await change.ShouldNotBeNull().TakeBackAsync();

        whileRemoved.ShouldBeEmpty();
        takenBack.ShouldBeTrue();
        var back = (await service.GetByNoteAsync(note.Id)).ShouldHaveSingleItem();
        back.Id.ShouldBe(link.Id);
        back.Word.ShouldBe("plan");
        back.SketchId.ShouldBe(sketch.Id);
    }

    [Fact]
    public async Task TakeAsync_ShouldNotBringTheLinkBack_WhenItsSketchWasDeletedSince()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var note = new Note { Content = "Voir #plan" };
        var sketch = new Note { Type = TypeNote.Sketch, Title = "Plan" };
        _ = await db.InsertAsync(note);
        _ = await db.InsertAsync(sketch);
        var service = new NoteLinkService(db);
        var link = new NoteLink { NoteId = note.Id, Word = "plan", SketchId = sketch.Id };
        _ = await service.InsertAsync(link);

        var change = await service.TakeAsync(link);
        _ = await db.DeleteAsync(sketch);
        var takenBack = await change.ShouldNotBeNull().TakeBackAsync();

        takenBack.ShouldBeFalse();
        (await service.GetByNoteAsync(note.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task TakeAsync_ShouldGiveNothingToTakeBack_ForALinkThatDoesNotExist()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();

        var change = await new NoteLinkService(db).TakeAsync(new NoteLink { Id = 404 });

        change.ShouldBeNull();
    }

    [Theory]
    [InlineData("plan", "plan")]
    [InlineData("Équipe", "équipe")]
    public async Task TakeAsync_ShouldNotBringTheLinkBack_WhenItsWordWasLinkedAgainSince(string word, string wordLinkedAgain)
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var note = new Note { Content = $"Voir #{word}" };
        var first = new Note { Type = TypeNote.Sketch, Title = "A" };
        var second = new Note { Type = TypeNote.Sketch, Title = "B" };
        _ = await db.InsertAsync(note);
        _ = await db.InsertAsync(first);
        _ = await db.InsertAsync(second);
        var link = new NoteLink { NoteId = note.Id, Word = word, SketchId = first.Id };
        _ = await db.InsertAsync(link);
        var service = new NoteLinkService(db);

        var change = (await service.TakeAsync(link)).ShouldNotBeNull();
        _ = await service.InsertAsync(new NoteLink { NoteId = note.Id, Word = wordLinkedAgain, SketchId = second.Id });
        var takenBack = await change.TakeBackAsync();

        takenBack.ShouldBeFalse();
        (await service.GetByNoteAsync(note.Id)).ShouldHaveSingleItem().SketchId.ShouldBe(second.Id);
    }

    [Fact]
    public async Task TakeAsync_ShouldBringTheLinkBack_WhenAnotherWordOrAnotherNoteWasLinkedSince()
    {
        var db = await TestDatabaseHelper.CreateCleanDatabaseContextAsync();
        var note = new Note { Content = "Voir #plan et #charte" };
        var other = new Note { Content = "Voir #plan" };
        var sketch = new Note { Type = TypeNote.Sketch, Title = "A" };
        _ = await db.InsertAsync(note);
        _ = await db.InsertAsync(other);
        _ = await db.InsertAsync(sketch);
        var link = new NoteLink { NoteId = note.Id, Word = "plan", SketchId = sketch.Id };
        _ = await db.InsertAsync(link);
        var service = new NoteLinkService(db);

        var change = (await service.TakeAsync(link)).ShouldNotBeNull();
        _ = await service.InsertAsync(new NoteLink { NoteId = note.Id, Word = "charte", SketchId = sketch.Id });
        _ = await service.InsertAsync(new NoteLink { NoteId = other.Id, Word = "plan", SketchId = sketch.Id });
        var takenBack = await change.TakeBackAsync();

        takenBack.ShouldBeTrue();
        (await service.GetByNoteAsync(note.Id)).Select(l => l.Word).ShouldBe(["plan", "charte"], ignoreOrder: true);
        (await service.GetByNoteAsync(other.Id)).ShouldHaveSingleItem();
    }
}
