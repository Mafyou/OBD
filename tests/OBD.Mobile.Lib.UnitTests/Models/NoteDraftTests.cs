namespace OBD.Mobile.Lib.UnitTests.Models;

public class NoteDraftTests
{
    [Fact]
    public void Draft_ShouldComeBackAsItWasTyped_FromTheTextItIsKeptAs()
    {
        var note = new Note { Id = 7, SectorId = 3, Title = "Accès « B »", Content = "Ligne 1\nÉté #plan", Keywords = "badge, porte", Photo = "a.jpg" };

        var read = NoteDraft.FromText(NoteDraft.Of(note).ToText()).ShouldNotBeNull();
        var reopened = new Note { Id = 7, SectorId = 3, Title = "Accès", Content = "Avant", Photo = "saved.jpg", IsSensitive = true };
        read.PutIn(reopened);

        read.ShouldBe(new NoteDraft(7, 3, "Accès « B »", "Ligne 1\nÉté #plan", "badge, porte"));
        reopened.Title.ShouldBe("Accès « B »");
        reopened.Content.ShouldBe("Ligne 1\nÉté #plan");
        reopened.Keywords.ShouldBe("badge, porte");
        reopened.Photo.ShouldBe("saved.jpg");
        reopened.IsSensitive.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a draft")]
    [InlineData("{ \"NoteId\": ")]
    public void FromText_ShouldGiveNothing_ForNoDraftOrOneThatCannotBeRead(string? text) =>
        NoteDraft.FromText(text).ShouldBeNull();

    [Fact]
    public void PutIn_ShouldLeaveNoNullBehind_ForADraftWithAMissingField()
    {
        var note = new Note { Title = "Avant", Content = "Avant", Keywords = "avant" };

        NoteDraft.FromText("""{"NoteId":1,"SectorId":2,"Title":"Seul"}""").ShouldNotBeNull().PutIn(note);

        note.Title.ShouldBe("Seul");
        note.Content.ShouldBeEmpty();
        note.Keywords.ShouldBeEmpty();
    }

    [Theory]
    // A saved note: by its id, wherever it was moved
    [InlineData(7, 3, 7, 3, true)]
    [InlineData(7, 3, 7, 9, true)]
    [InlineData(7, 3, 8, 3, false)]
    [InlineData(7, 3, 0, 3, false)]
    // A new note: by the sector it was started in
    [InlineData(0, 3, 0, 3, true)]
    [InlineData(0, 3, 0, 4, false)]
    [InlineData(0, 3, 7, 3, false)]
    public void IsOf_ShouldTellTheNoteTheDraftWasTypedIn(int draftNote, int draftSector, int noteId, int sectorId, bool expected) =>
        new NoteDraft(draftNote, draftSector, "t", "c", "k").IsOf(noteId, sectorId).ShouldBe(expected);
}
