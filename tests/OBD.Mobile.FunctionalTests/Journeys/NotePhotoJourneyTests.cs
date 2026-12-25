namespace OBD.Mobile.FunctionalTests.Journeys;

/// <summary>
/// A photo in a note: the user takes or chooses one, sees it on the whole screen, replaces or removes it; it stays on
/// the phone as long as its note, goes with it, and comes back with it when a deletion is taken back.
/// </summary>
[Collection(AppCollection.Name)]
public class NotePhotoJourneyTests
{
    private static readonly byte[] Badge = [0xFF, 0xD8, 0xFF, 0xE0, 1, 1, 1];
    private static readonly byte[] Plan = [0xFF, 0xD8, 0xFF, 0xE0, 2, 2, 2];
    private static readonly byte[] Board = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 3, 3];

    [Fact]
    public async Task PhotoChosenOnThePhone_ShouldBeKeptWithTheNote_AndOpenOnTheWholeScreen()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Accueil");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Title = "Badge";
        note.Note.Content = "Porte B, bureau 12";
        AppPlatform.PickNotePhoto = () => Photo(Badge);

        // Act
        await note.PickPhotoCommand.ExecuteAsync(null);
        var isShownBeforeSaving = note.HasPhoto;
        await note.SaveCommand.ExecuteAsync(null);
        var reopened = await OpenSavedNoteAsync(app, note.Note.Id, sector.Id);
        await reopened.OpenPhotoCommand.ExecuteAsync(null);

        // Assert
        isShownBeforeSaving.ShouldBeTrue();
        reopened.HasPhoto.ShouldBeTrue();
        reopened.PhotoImage.ShouldNotBeNull();
        reopened.Note.Content.ShouldBe("Porte B, bureau 12");
        AppSession.LastRoute.ShouldBe($"{nameof(PhotoPage)}?photo={reopened.Note.Photo}");
        File.ReadAllBytes(app.Photos.PathOf(reopened.Note.Photo)).ShouldBe(Badge);
        app.Photos.Names().ShouldHaveSingleItem();
        AppPlatform.Alerts.ShouldBeEmpty();
    }

    [Fact]
    public async Task PhotoTakenNow_ShouldBeJoinedToANoteAlreadyWritten()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Produit");
        var written = new Note { SectorId = sector.Id, Title = "Tableau", Content = "Sprint 12" };
        _ = await app.Get<INoteService>().InsertAsync(written);
        var note = await OpenSavedNoteAsync(app, written.Id, sector.Id);
        AppPlatform.TakeNotePhoto = () => Photo(Board);

        // Act
        note.EditCommand.Execute(null);
        await note.TakePhotoCommand.ExecuteAsync(null);
        await note.SaveCommand.ExecuteAsync(null);

        // Assert
        var saved = (await app.Get<INoteService>().GetAsync(written.Id)).ShouldNotBeNull();
        saved.Photo.ShouldEndWith(".png");
        saved.Content.ShouldBe("Sprint 12");
        File.ReadAllBytes(app.Photos.PathOf(saved.Photo)).ShouldBe(Board);
        note.IsViewMode.ShouldBeTrue();
        note.HasPhoto.ShouldBeTrue();
    }

    [Fact]
    public async Task NewNote_ShouldBeKept_WhenItOnlyHoldsAPhoto()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Design");
        var note = OpenNote(app, noteId: 0, sector.Id);
        AppPlatform.PickNotePhoto = () => Photo(Plan);

        // Act
        await note.PickPhotoCommand.ExecuteAsync(null);
        await note.SaveCommand.ExecuteAsync(null);

        // Assert
        note.IsNew.ShouldBeFalse();
        var listed = (await app.Get<INoteService>().GetBySectorAsync(sector.Id)).ShouldHaveSingleItem();
        listed.Photo.ShouldBe(note.Note.Photo);
        listed.DisplayText.ShouldContain(AppResources.GetString("Model_PhotoLabel"));
    }

    [Fact]
    public async Task NewNote_ShouldNotBeKept_WhenItsPhotoWasRemovedAndNothingWasWritten()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Design");
        var note = OpenNote(app, noteId: 0, sector.Id);
        AppPlatform.PickNotePhoto = () => Photo(Plan);

        // Act
        await note.PickPhotoCommand.ExecuteAsync(null);
        note.RemovePhotoCommand.Execute(null);
        await note.SaveCommand.ExecuteAsync(null);

        // Assert
        note.HasPhoto.ShouldBeFalse();
        (await app.Get<INoteService>().GetBySectorAsync(sector.Id)).ShouldBeEmpty();
        app.Photos.Names().ShouldBeEmpty();
        AppSession.LastRoute.ShouldBe("..");
    }

    [Fact]
    public async Task ReplacedPhoto_ShouldLeaveOnlyTheLastOneOnThePhone()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Accueil");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Title = "Badge";

        // Act: two chosen before saving, then another one once saved
        AppPlatform.PickNotePhoto = () => Photo(Badge);
        await note.PickPhotoCommand.ExecuteAsync(null);
        AppPlatform.PickNotePhoto = () => Photo(Plan);
        await note.PickPhotoCommand.ExecuteAsync(null);
        var keptBeforeSaving = app.Photos.Names();
        await note.SaveCommand.ExecuteAsync(null);
        note.EditCommand.Execute(null);
        AppPlatform.TakeNotePhoto = () => Photo(Board);
        await note.TakePhotoCommand.ExecuteAsync(null);
        var keptWhileNotSaved = app.Photos.Names();
        await note.SaveCommand.ExecuteAsync(null);

        // Assert
        keptBeforeSaving.ShouldHaveSingleItem();
        keptWhileNotSaved.Count.ShouldBe(2);
        var saved = (await app.Get<INoteService>().GetAsync(note.Note.Id)).ShouldNotBeNull();
        app.Photos.Names().ShouldBe([saved.Photo]);
        File.ReadAllBytes(app.Photos.PathOf(saved.Photo)).ShouldBe(Board);
    }

    [Fact]
    public async Task RemovedPhoto_ShouldStayWithTheSavedNote_UntilTheNoteIsSaved()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Accueil");
        var written = await WriteNoteWithPhotoAsync(app, sector, "Badge", Badge);
        var note = await OpenSavedNoteAsync(app, written.Id, sector.Id);

        // Act: removed, and the page left without saving
        note.EditCommand.Execute(null);
        note.RemovePhotoCommand.Execute(null);
        var isShownOnceRemoved = note.HasPhoto;
        var leftUnsaved = await OpenSavedNoteAsync(app, written.Id, sector.Id);
        var isStillThere = leftUnsaved.HasPhoto;

        // Act: removed again, and saved
        leftUnsaved.EditCommand.Execute(null);
        leftUnsaved.RemovePhotoCommand.Execute(null);
        await leftUnsaved.SaveCommand.ExecuteAsync(null);

        // Assert
        isShownOnceRemoved.ShouldBeFalse();
        isStillThere.ShouldBeTrue();
        leftUnsaved.HasPhoto.ShouldBeFalse();
        leftUnsaved.PhotoImage.ShouldBeNull();
        (await app.Get<INoteService>().GetAsync(written.Id)).ShouldNotBeNull().Photo.ShouldBeEmpty();
        app.Photos.Names().ShouldBeEmpty();
    }

    [Fact]
    public async Task Note_ShouldKeepItsPhoto_WhenTheUserGivesUpChoosingAnother()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Accueil");
        var written = await WriteNoteWithPhotoAsync(app, sector, "Badge", Badge);
        var note = await OpenSavedNoteAsync(app, written.Id, sector.Id);

        // Act: the picker and the camera closed without a photo
        note.EditCommand.Execute(null);
        await note.PickPhotoCommand.ExecuteAsync(null);
        await note.TakePhotoCommand.ExecuteAsync(null);

        // Assert
        note.HasPhoto.ShouldBeTrue();
        note.Note.Photo.ShouldBe(written.Photo);
        app.Photos.Names().ShouldBe([written.Photo]);
        AppPlatform.Alerts.ShouldBeEmpty();
    }

    [Fact]
    public async Task Note_ShouldStayAsItIs_AndTheUserBeTold_WhenTheCameraOrThePhotosFail()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Accueil");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Title = "Badge";
        AppPlatform.TakeNotePhoto = () => throw new InvalidOperationException("No camera");
        AppPlatform.PickNotePhoto = () => Photo([]);

        // Act
        await note.TakePhotoCommand.ExecuteAsync(null);
        await note.PickPhotoCommand.ExecuteAsync(null);

        // Assert
        note.HasPhoto.ShouldBeFalse();
        note.Note.Photo.ShouldBeEmpty();
        note.Note.Title.ShouldBe("Badge");
        app.Photos.Names().ShouldBeEmpty();
        AppPlatform.Alerts.Select(alert => alert.Message).ShouldBe(
        [
            AppResources.GetString("SketchDetail_CameraErrorMessage"),
            AppResources.GetString("SketchDetail_GalleryErrorMessage"),
        ]);
    }

    [Fact]
    public async Task OpenPhoto_ShouldGoNowhere_ForANoteWithoutAPhoto()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Accueil");
        var written = new Note { SectorId = sector.Id, Content = "Sans photo" };
        _ = await app.Get<INoteService>().InsertAsync(written);
        var note = await OpenSavedNoteAsync(app, written.Id, sector.Id);

        // Act
        await note.OpenPhotoCommand.ExecuteAsync(null);

        // Assert
        note.HasPhoto.ShouldBeFalse();
        AppPlatform.Routes.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeletedNote_ShouldComeBackWithItsPhoto_WhenTheUserTapsUndoOnTheToast()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Accueil");
        var written = await WriteNoteWithPhotoAsync(app, sector, "Badge", Badge);
        var note = await OpenSavedNoteAsync(app, written.Id, sector.Id);

        // Act
        await note.DeleteCommand.ExecuteAsync(null);
        var isKeptWhileDeleted = app.Photos.Exists(written.Photo);
        var undone = await app.TapUndoAsync();
        var back = await OpenSavedNoteAsync(app, written.Id, sector.Id);

        // Assert
        isKeptWhileDeleted.ShouldBeTrue();
        undone.ShouldBeTrue();
        back.HasPhoto.ShouldBeTrue();
        back.Note.Photo.ShouldBe(written.Photo);
        File.ReadAllBytes(app.Photos.PathOf(back.Note.Photo)).ShouldBe(Badge);
    }

    [Fact]
    public async Task DeletedNote_ShouldTakeItsPhotoWithIt_OnceTheToastIsGone()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Accueil");
        var written = await WriteNoteWithPhotoAsync(app, sector, "Badge", Badge);
        var other = await WriteNoteWithPhotoAsync(app, sector, "Plan", Plan);
        var note = await OpenSavedNoteAsync(app, written.Id, sector.Id);

        // Act
        await note.DeleteCommand.ExecuteAsync(null);
        await app.LetUndoToastGoAsync();

        // Assert
        app.Photos.Names().ShouldBe([other.Photo]);
        (await app.Get<INoteService>().GetAsync(written.Id)).ShouldBeNull();
    }

    [Fact]
    public async Task DeletedNote_ShouldComeBackAsItWasSaved_WhenAnotherPhotoWasChosenAndNotSaved()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Accueil");
        var written = await WriteNoteWithPhotoAsync(app, sector, "Badge", Badge);
        var note = await OpenSavedNoteAsync(app, written.Id, sector.Id);
        note.EditCommand.Execute(null);
        AppPlatform.PickNotePhoto = () => Photo(Plan);
        await note.PickPhotoCommand.ExecuteAsync(null);

        // Act
        await note.DeleteCommand.ExecuteAsync(null);
        var keptWhileDeleted = app.Photos.Names();
        _ = await app.TapUndoAsync();

        // Assert
        keptWhileDeleted.ShouldBe([written.Photo]);
        var back = (await app.Get<INoteService>().GetAsync(written.Id)).ShouldNotBeNull();
        back.Photo.ShouldBe(written.Photo);
        File.ReadAllBytes(app.Photos.PathOf(back.Photo)).ShouldBe(Badge);
    }

    [Fact]
    public async Task DeletedSector_ShouldComeBackWithThePhotosOfItsNotes_WhenTheUserTapsUndoOnTheToast()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Accueil");
        var written = await WriteNoteWithPhotoAsync(app, sector, "Badge", Badge);
        var sectors = app.Get<ISectorService>();

        // Act
        var deletion = await sectors.TakeAsync(sector);
        await app.Get<IUndoService>().OfferAsync(AppResources.GetString("Undo_SectorDeleted"), deletion);
        var isKeptWhileDeleted = app.Photos.Exists(written.Photo);
        var undone = await app.TapUndoAsync();

        // Assert
        isKeptWhileDeleted.ShouldBeTrue();
        undone.ShouldBeTrue();
        var back = await OpenSavedNoteAsync(app, written.Id, sector.Id);
        back.HasPhoto.ShouldBeTrue();
        File.ReadAllBytes(app.Photos.PathOf(back.Note.Photo)).ShouldBe(Badge);
    }

    private static Task<Stream?> Photo(byte[] bytes) => Task.FromResult<Stream?>(new MemoryStream(bytes));

    private static async Task<Sector> AddSectorAsync(AppSession app, string name)
    {
        var sector = new Sector { Name = name };
        _ = await app.Get<ISectorService>().InsertAsync(sector);
        return sector;
    }

    /// <summary>A note written through its page, with a photo chosen on the phone.</summary>
    private static async Task<Note> WriteNoteWithPhotoAsync(AppSession app, Sector sector, string title, byte[] photo)
    {
        var page = OpenNote(app, noteId: 0, sector.Id);
        page.Note.Title = title;
        AppPlatform.PickNotePhoto = () => Photo(photo);
        await page.PickPhotoCommand.ExecuteAsync(null);
        await page.SaveCommand.ExecuteAsync(null);
        AppPlatform.PickNotePhoto = () => Task.FromResult<Stream?>(null);
        AppPlatform.Routes.Clear();
        return (await app.Get<INoteService>().GetAsync(page.Note.Id)).ShouldNotBeNull();
    }

    private static NoteDetailViewModel OpenNote(AppSession app, int noteId, int sectorId)
    {
        var page = app.Get<NoteDetailViewModel>();
        page.ApplyQueryAttributes(new Dictionary<string, object> { ["noteid"] = $"{noteId}", ["sectorid"] = $"{sectorId}" });
        return page;
    }

    private static async Task<NoteDetailViewModel> OpenSavedNoteAsync(AppSession app, int noteId, int sectorId)
    {
        var page = OpenNote(app, noteId, sectorId);
        await Eventually.HappensAsync(() => page.IsViewMode, "the note to load");
        return page;
    }

    // The fields of the page read the note when the view model says it changed, and not after: a note tells nothing
    // of its own changes. What they read the last time is what is on screen.
    private static Func<(string Title, string Content, string Keywords)> WhatThePageShows(NoteDetailViewModel page)
    {
        var shown = (page.Note.Title, page.Note.Content, page.Note.Keywords);
        page.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is nameof(NoteDetailViewModel.Note))
                shown = (page.Note.Title, page.Note.Content, page.Note.Keywords);
        };
        return () => shown;
    }

    // The camera or the photos stay in front and never answer: Android closed the app meanwhile
    private static Task<Stream?> AppClosedMeanwhile() => new TaskCompletionSource<Stream?>().Task;

    [Fact]
    public async Task NewNote_ShouldFindWhatWasTyped_WhenAndroidClosedTheAppWhileTheCameraWasInFront()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Accueil");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Title = "Badge";
        note.Note.Content = "Porte B, bureau 12, demander #plan";
        note.Note.Keywords = "accès";
        AppPlatform.TakeNotePhoto = AppClosedMeanwhile;

        // Act: the camera opens, the app is closed; started again, a new note in the same sector
        _ = note.TakePhotoCommand.ExecuteAsync(null);
        var elsewhere = OpenNote(app, noteId: 0, sector.Id + 1);
        var reopened = app.Get<NoteDetailViewModel>();
        var shown = WhatThePageShows(reopened);
        reopened.ApplyQueryAttributes(new Dictionary<string, object> { ["noteid"] = "0", ["sectorid"] = $"{sector.Id}" });
        var openedAgain = OpenNote(app, noteId: 0, sector.Id);

        // Assert: what was typed is back, in a note still not saved, and only once
        elsewhere.Note.IsBlank.ShouldBeTrue();
        reopened.Note.Title.ShouldBe("Badge");
        reopened.Note.Content.ShouldBe("Porte B, bureau 12, demander #plan");
        reopened.Note.Keywords.ShouldBe("accès");
        shown().ShouldBe(("Badge", "Porte B, bureau 12, demander #plan", "accès"));
        reopened.Note.SectorId.ShouldBe(sector.Id);
        reopened.IsNew.ShouldBeTrue();
        reopened.IsEditMode.ShouldBeTrue();
        openedAgain.Note.IsBlank.ShouldBeTrue();
        (await app.Get<INoteService>().GetBySectorAsync(sector.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task SavedNote_ShouldComeBackInTheMiddleOfItsChange_WhenAndroidClosedTheAppWhileThePhotosWereInFront()
    {
        // Arrange: a saved note with a link, being changed
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Accueil");
        var sketch = new Note { SectorId = sector.Id, Type = TypeNote.Sketch, Title = "Plan" };
        _ = await app.Get<INoteService>().InsertAsync(sketch);
        var written = new Note { SectorId = sector.Id, Title = "Badge", Content = "Voir #plan" };
        _ = await app.Get<INoteService>().InsertAsync(written);
        _ = await app.Get<INoteLinkService>().InsertAsync(new NoteLink { NoteId = written.Id, Word = "plan", SketchId = sketch.Id });
        var note = await OpenSavedNoteAsync(app, written.Id, sector.Id);
        note.EditCommand.Execute(null);
        note.Note.Title = "Badge visiteur";
        note.Note.Content = "Voir le pl";
        AppPlatform.PickNotePhoto = AppClosedMeanwhile;

        // Act
        _ = note.PickPhotoCommand.ExecuteAsync(null);
        var reopened = app.Get<NoteDetailViewModel>();
        var shown = WhatThePageShows(reopened);
        reopened.ApplyQueryAttributes(new Dictionary<string, object> { ["noteid"] = $"{written.Id}", ["sectorid"] = $"{sector.Id}" });
        await Eventually.HappensAsync(() => reopened.IsEditMode && reopened.HasLinks, "the note back in the middle of its change");

        // Assert: on screen as it was typed, in the notebook as it was saved, its link kept though its word is half typed
        reopened.Note.Title.ShouldBe("Badge visiteur");
        reopened.Note.Content.ShouldBe("Voir le pl");
        shown().ShouldBe(("Badge visiteur", "Voir le pl", string.Empty));
        reopened.IsNew.ShouldBeFalse();
        reopened.IsViewMode.ShouldBeFalse();
        var saved = (await app.Get<INoteService>().GetAsync(written.Id)).ShouldNotBeNull();
        saved.Title.ShouldBe("Badge");
        saved.Content.ShouldBe("Voir #plan");
        (await app.Get<INoteLinkService>().GetByNoteAsync(written.Id)).ShouldHaveSingleItem();
        var next = await OpenSavedNoteAsync(app, written.Id, sector.Id);
        next.Note.Title.ShouldBe("Badge");
    }

    [Fact]
    public async Task Draft_ShouldNotOutliveTheCameraOrThePhotos_WhenTheAppStayedOpen()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Accueil");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Title = "Badge";
        string? keptWhileAway = null;
        AppPlatform.PickNotePhoto = () =>
        {
            keptWhileAway = AppPlatform.Preferences.GetValueOrDefault(NoteDraft.Key) as string;
            return Photo(Badge);
        };
        AppPlatform.TakeNotePhoto = () => throw new InvalidOperationException("No camera");

        // Act: a photo chosen, the camera failing, the photos closed without a choice
        await note.PickPhotoCommand.ExecuteAsync(null);
        var afterAPhoto = AppPlatform.Preferences.ContainsKey(NoteDraft.Key);
        await note.TakePhotoCommand.ExecuteAsync(null);
        var afterAFailure = AppPlatform.Preferences.ContainsKey(NoteDraft.Key);
        AppPlatform.PickNotePhoto = () => Task.FromResult<Stream?>(null);
        await note.PickPhotoCommand.ExecuteAsync(null);
        var another = OpenNote(app, noteId: 0, sector.Id);

        // Assert
        NoteDraft.FromText(keptWhileAway).ShouldNotBeNull().Title.ShouldBe("Badge");
        afterAPhoto.ShouldBeFalse();
        afterAFailure.ShouldBeFalse();
        AppPlatform.Preferences.ContainsKey(NoteDraft.Key).ShouldBeFalse();
        another.Note.IsBlank.ShouldBeTrue();
    }
}
