namespace OBD.Mobile.FunctionalTests.Journeys;

/// <summary>
/// Notes of a sector: the user writes a note, links one of its #words to a sketch, follows and removes the link, hides
/// a note among the sensitive ones and deletes notes.
/// </summary>
[Collection(AppCollection.Name)]
public class NotesJourneyTests
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 3, 1, 4];

    [Fact]
    public async Task NewTextNote_ShouldBeSavedInItsSector_AndShownInViewMode()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Produit");
        var notesOfSector = await OpenSectorAsync(app, sector);
        await notesOfSector.OpenNewTextNoteCommand.ExecuteAsync(null);
        var note = OpenNote(app, noteId: 0, sector.Id);
        var renders = 0;
        note.ContentRendered += () => renders++;

        // Act
        note.Note.Title = "Rituels";
        note.Note.Content = "Démo chaque jeudi, voir #roadmap";
        note.Note.Keywords = "démo,jeudi";
        await note.SaveCommand.ExecuteAsync(null);
        var reopened = await OpenSectorAsync(app, sector);

        // Assert
        AppSession.LastRoute.ShouldBe($"{nameof(NoteDetailPage)}?noteid=0&sectorid={sector.Id}");
        note.IsNew.ShouldBeFalse();
        note.IsViewMode.ShouldBeTrue();
        note.IsEditMode.ShouldBeFalse();
        note.PageTitle.ShouldBe(AppResources.GetString("NoteDetail_Title"));
        renders.ShouldBe(1);
        var listed = reopened.Notes.ShouldHaveSingleItem();
        listed.Title.ShouldBe("Rituels");
        listed.Content.ShouldBe("Démo chaque jeudi, voir #roadmap");
    }

    [Fact]
    public async Task Hashtag_ShouldBeLinkedToTheChosenSketch_FollowedAndUnlinked()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Développement");
        var sketch = await DrawSketchAsync(app, sector, "Architecture");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Content = "Lire #archi avant la première PR";
        await note.SaveCommand.ExecuteAsync(null);
        AppPlatform.ChooseAnswer = (_, choices) => choices.Single(c => c.Contains("Architecture"));

        // Act
        await note.TapHashtagAsync("archi");
        var routesBeforeFollowing = AppPlatform.Routes.Count;
        await note.TapHashtagAsync("ARCHI");
        var followedRoute = AppSession.LastRoute;
        await note.RemoveLinkCommand.ExecuteAsync(note.Links.Single());

        // Assert
        AppPlatform.ChoicesShown.ShouldHaveSingleItem().Title.ShouldBe(AppResources.GetString("NoteDetail_LinkPromptFormat", "archi"));
        AppPlatform.Routes.Count.ShouldBe(routesBeforeFollowing + 1);
        followedRoute.ShouldBe($"{nameof(SketchDetailsPage)}?noteid={sketch.Id}&sectorid=0");
        note.Links.ShouldBeEmpty();
        note.HasLinks.ShouldBeFalse();
        (await app.Get<INoteLinkService>().GetByNoteAsync(note.Note.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task LinkedSketch_ShouldBeShownByItsTitle_WhenTheNoteIsOpenedAgain()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Design");
        _ = await DrawSketchAsync(app, sector, "Maquette");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Content = "Voir #maquette";
        await note.SaveCommand.ExecuteAsync(null);
        AppPlatform.ChooseAnswer = (_, choices) => choices.Single();
        await note.TapHashtagAsync("maquette");

        // Act
        var reopened = OpenNote(app, note.Note.Id, sector.Id);
        await Eventually.HappensAsync(() => reopened.IsViewMode && !reopened.IsEditMode, "the note to load");
        await reopened.OpenLinkedSketchCommand.ExecuteAsync(reopened.Links.Single());

        // Assert
        reopened.HasLinks.ShouldBeTrue();
        var link = reopened.Links.ShouldHaveSingleItem();
        link.Word.ShouldBe("maquette");
        link.LinkedTitle.ShouldBe("✏ Maquette");
        AppSession.LastRoute.ShouldBe($"{nameof(SketchDetailsPage)}?noteid={link.SketchId}&sectorid=0");
    }

    [Fact]
    public async Task Hashtag_ShouldExplainThereIsNoSketchToLink_WhenTheNotebookHasNone()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "RH");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Content = "Voir #organigramme";
        await note.SaveCommand.ExecuteAsync(null);

        // Act
        await note.TapHashtagAsync("organigramme");

        // Assert
        AppPlatform.Alerts.ShouldHaveSingleItem().Title.ShouldBe(AppResources.GetString("NoteDetail_NoVisualTitle"));
        AppPlatform.ChoicesShown.ShouldBeEmpty();
        note.Links.ShouldBeEmpty();
    }

    [Fact]
    public async Task Hashtag_ShouldStayUnlinked_WhenTheUserCancelsTheChoice()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "RH");
        _ = await DrawSketchAsync(app, sector, "Organigramme");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Content = "Voir #organigramme";
        await note.SaveCommand.ExecuteAsync(null);
        AppPlatform.ChooseAnswer = (_, _) => AppResources.GetString("Common_Cancel");

        // Act
        await note.TapHashtagAsync("organigramme");

        // Assert
        AppPlatform.ChoicesShown.Count.ShouldBe(1);
        note.Links.ShouldBeEmpty();
        (await app.Get<INoteLinkService>().GetByNoteAsync(note.Note.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task NewNote_ShouldNotBeKept_WhenNothingWasWritten()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Produit");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Content = "  ";

        // Act
        await note.SaveCommand.ExecuteAsync(null);

        // Assert
        AppSession.LastRoute.ShouldBe("..");
        (await app.Get<INoteService>().GetBySectorAsync(sector.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task SensitiveSketch_ShouldHideItsTitle_AndOpenAfterTheCheckOnly_WhenAWordLeadsToIt()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Management");
        var sketch = await DrawSketchAsync(app, sector, "Plan de succession");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Content = "Voir #plan";
        await note.SaveCommand.ExecuteAsync(null);
        AppPlatform.ChooseAnswer = (_, choices) => choices.Single();
        await note.TapHashtagAsync("plan");
        await MarkSensitiveAsync(app, sketch);
        var routesBefore = AppPlatform.Routes.Count;

        // Act
        var reopened = OpenNote(app, note.Note.Id, sector.Id);
        await Eventually.HappensAsync(() => reopened.IsViewMode && !reopened.IsEditMode, "the note to load");
        AppPlatform.BiometricsSucceed = false;
        await reopened.TapHashtagAsync("plan");
        await reopened.OpenLinkedSketchCommand.ExecuteAsync(reopened.Links.Single());
        var routesRefused = AppPlatform.Routes.Count;
        AppPlatform.BiometricsSucceed = true;
        await reopened.TapHashtagAsync("plan");

        // Assert
        reopened.Links.Single().LinkedTitle.ShouldBe(AppResources.GetString("NoteDetail_SensitiveVisual"));
        routesRefused.ShouldBe(routesBefore);
        AppPlatform.BiometricPrompts.ShouldBe(3);
        AppSession.LastRoute.ShouldBe($"{nameof(SketchDetailsPage)}?noteid={sketch.Id}&sectorid=0");
    }

    [Fact]
    public async Task SensitiveSketch_ShouldNotBeOfferedToANoteOfASector_ButToASensitiveOne()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Management");
        await MarkSensitiveAsync(app, await DrawSketchAsync(app, sector, "Plan de succession"));
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Content = "Voir #plan";
        await note.SaveCommand.ExecuteAsync(null);

        // Act
        await note.TapHashtagAsync("plan");
        var offeredToTheNote = AppPlatform.ChoicesShown.Count;
        note.Note.IsSensitive = true;
        AppPlatform.ChooseAnswer = (_, choices) => choices.Single();
        await note.TapHashtagAsync("plan");

        // Assert
        offeredToTheNote.ShouldBe(0);
        AppPlatform.Alerts.ShouldHaveSingleItem().Title.ShouldBe(AppResources.GetString("NoteDetail_NoVisualTitle"));
        note.Links.ShouldHaveSingleItem().LinkedTitle.ShouldBe("✏ Plan de succession");
    }

    [Fact]
    public async Task Hashtag_ShouldLeadToTheSketchChosen_WhenTwoHaveTheSameTitle()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Design");
        var first = await DrawSketchAsync(app, sector, "Maquette");
        _ = await DrawSketchAsync(app, sector, "Maquette");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Content = "Voir #maquette";
        await note.SaveCommand.ExecuteAsync(null);
        AppPlatform.ChooseAnswer = (_, choices) => choices[^1];

        // Act
        await note.TapHashtagAsync("maquette");

        // Assert: the newest is on top, the first drawn at the end
        AppPlatform.ChoicesShown.Single().Choices.ShouldBeUnique();
        note.Links.Single().SketchId.ShouldBe(first.Id);
    }

    [Fact]
    public async Task Link_ShouldGo_WhenItsWordLeavesTheText()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Design");
        _ = await DrawSketchAsync(app, sector, "Maquette");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Content = "Voir #maquette";
        await note.SaveCommand.ExecuteAsync(null);
        AppPlatform.ChooseAnswer = (_, choices) => choices.Single();
        await note.TapHashtagAsync("maquette");

        // Act
        note.EditCommand.Execute(null);
        note.Note.Content = "Plus rien à voir";
        await note.SaveCommand.ExecuteAsync(null);

        // Assert
        note.HasLinks.ShouldBeFalse();
        (await app.Get<INoteLinkService>().GetByNoteAsync(note.Note.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task EditedNote_ShouldKeepItsChanges()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Produit");
        var existing = new Note { SectorId = sector.Id, Content = "Specs sur Confluence" };
        _ = await app.Get<INoteService>().InsertAsync(existing);
        var note = OpenNote(app, existing.Id, sector.Id);
        await Eventually.HappensAsync(() => note.IsViewMode && !note.IsEditMode, "the note to load");

        // Act
        note.EditCommand.Execute(null);
        var editing = note.IsEditMode && !note.IsViewMode;
        note.Note.Content = "Specs sur Notion depuis mars";
        await note.SaveCommand.ExecuteAsync(null);

        // Assert
        editing.ShouldBeTrue();
        note.IsViewMode.ShouldBeTrue();
        (await app.Get<INoteService>().GetAsync(existing.Id)).ShouldNotBeNull().Content.ShouldBe("Specs sur Notion depuis mars");
        (await app.Get<INoteService>().GetBySectorAsync(sector.Id)).Count.ShouldBe(1);
    }

    [Fact]
    public async Task DeletedNote_ShouldLeaveTheSectorWithItsLinks()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Design");
        _ = await DrawSketchAsync(app, sector, "Charte");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Content = "Voir #charte";
        await note.SaveCommand.ExecuteAsync(null);
        AppPlatform.ChooseAnswer = (_, choices) => choices.Single();
        await note.TapHashtagAsync("charte");
        var noteId = note.Note.Id;

        // Act
        await note.DeleteCommand.ExecuteAsync(null);
        var notesOfSector = await OpenSectorAsync(app, sector);

        // Assert
        AppSession.LastRoute.ShouldBe("..");
        (await app.Get<INoteService>().GetAsync(noteId)).ShouldBeNull();
        (await app.Get<INoteLinkService>().GetByNoteAsync(noteId)).ShouldBeEmpty();
        notesOfSector.Notes.ShouldHaveSingleItem().Type.ShouldBe(TypeNote.Sketch);
    }

    [Fact]
    public async Task SensitiveNote_ShouldMoveToTheSensitiveList_AndComeBack()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Management");
        var salaries = new Note { SectorId = sector.Id, Title = "Salaires", Content = "Grille 2026", Keywords = "salaire" };
        var visible = new Note { SectorId = sector.Id, Content = "Rétro vendredi" };
        _ = await app.Get<INoteService>().InsertAsync(salaries);
        _ = await app.Get<INoteService>().InsertAsync(visible);
        var notesOfSector = await OpenSectorAsync(app, sector);

        // Act
        await notesOfSector.MarkSensitiveCommand.ExecuteAsync(notesOfSector.Notes.Single(n => n.Id == salaries.Id));
        var sensitive = app.Get<SensitiveNotesViewModel>();
        await sensitive.LoadCommand.ExecuteAsync(null);
        var hiddenFromSearch = await app.Get<INoteService>().SearchAsync("salaire");
        await sensitive.OpenNoteDetailCommand.ExecuteAsync(sensitive.Notes.Single());
        var openedRoute = AppSession.LastRoute;
        await sensitive.UnmarkSensitiveCommand.ExecuteAsync(sensitive.Notes.Single());
        var backInSector = await OpenSectorAsync(app, sector);

        // Assert
        notesOfSector.Notes.ShouldHaveSingleItem().Id.ShouldBe(visible.Id);
        hiddenFromSearch.ShouldBeEmpty();
        openedRoute.ShouldBe($"{nameof(NoteDetailPage)}?noteid={salaries.Id}&sectorid={sector.Id}");
        sensitive.Notes.ShouldBeEmpty();
        backInSector.Notes.Select(n => n.Id).ShouldBe([salaries.Id, visible.Id], ignoreOrder: true);
    }

    [Fact]
    public async Task SensitiveSketch_ShouldKeepItsImage_WhenMarkedFromTheListAndOpenedInTheSketchPage()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Management");
        var sketch = await DrawSketchAsync(app, sector, "Plan de succession");
        var notesOfSector = await OpenSectorAsync(app, sector);

        // Act
        await notesOfSector.MarkSensitiveCommand.ExecuteAsync(notesOfSector.Notes.Single());
        var sensitive = app.Get<SensitiveNotesViewModel>();
        await sensitive.LoadCommand.ExecuteAsync(null);
        await sensitive.OpenNoteDetailCommand.ExecuteAsync(sensitive.Notes.Single());

        // Assert
        AppSession.LastRoute.ShouldBe($"{nameof(SketchDetailsPage)}?noteid={sketch.Id}&sectorid={sector.Id}");
        var stored = (await app.Get<INoteService>().GetAsync(sketch.Id)).ShouldNotBeNull();
        stored.IsSensitive.ShouldBeTrue();
        Convert.FromBase64String(stored.Content).ShouldBe(PngBytes);
    }

    [Fact]
    public async Task NotesOfASector_ShouldOpenEachKindOfNoteInItsOwnPage()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Design");
        var text = new Note { SectorId = sector.Id, Content = "Texte" };
        var photo = new Note { SectorId = sector.Id, Type = TypeNote.Photo, Title = "Badge" };
        _ = await app.Get<INoteService>().InsertAsync(text);
        _ = await app.Get<INoteService>().InsertAsync(photo);
        var notesOfSector = await OpenSectorAsync(app, sector);

        // Act
        await notesOfSector.OpenNoteDetailCommand.ExecuteAsync(notesOfSector.Notes.Single(n => n.Id == text.Id));
        await notesOfSector.OpenNoteDetailCommand.ExecuteAsync(notesOfSector.Notes.Single(n => n.Id == photo.Id));
        await notesOfSector.OpenNewSketchCommand.ExecuteAsync(null);

        // Assert
        AppPlatform.Routes.ShouldBe(
        [
            $"{nameof(NoteDetailPage)}?noteid={text.Id}&sectorid={sector.Id}",
            $"{nameof(SketchDetailsPage)}?noteid={photo.Id}&sectorid={sector.Id}",
            $"{nameof(SketchDetailsPage)}?noteid=0&sectorid={sector.Id}",
        ]);
    }

    [Fact]
    public async Task SectorPage_ShouldShowTheLastSectorOpened_WhenTwoAreOpenedOneAfterTheOther()
    {
        // Arrange
        using var app = new AppSession();
        var first = await AddSectorAsync(app, "Produit");
        var second = await AddSectorAsync(app, "Design");
        _ = await app.Get<INoteService>().InsertAsync(new Note { SectorId = first.Id, Content = "Note produit" });
        _ = await app.Get<INoteService>().InsertAsync(new Note { SectorId = second.Id, Content = "Note design" });
        var page = app.Get<NotesSectorViewModel>();

        // Act: the page is shared by every sector
        page.SectorId = first.Id;
        page.SectorId = second.Id;
        await Eventually.HappensAsync(() => page.SectorName == "Design" && !page.IsLoading, "the second sector to load");

        // Assert
        page.Notes.ShouldHaveSingleItem().Content.ShouldBe("Note design");
    }

    private static async Task<Sector> AddSectorAsync(AppSession app, string name)
    {
        var sector = new Sector { Name = name };
        _ = await app.Get<ISectorService>().InsertAsync(sector);
        return sector;
    }

    private static async Task MarkSensitiveAsync(AppSession app, Note note)
    {
        note.IsSensitive = true;
        _ = await app.Get<INoteService>().UpdateAsync(note);
    }

    private static async Task<NotesSectorViewModel> OpenSectorAsync(AppSession app, Sector sector)
    {
        var page = app.Get<NotesSectorViewModel>();
        page.SectorId = sector.Id;
        await Eventually.HappensAsync(() => page.SectorName == sector.Name && !page.IsLoading, $"the notes of {sector.Name} to load");
        return page;
    }

    private static NoteDetailViewModel OpenNote(AppSession app, int noteId, int sectorId)
    {
        var page = app.Get<NoteDetailViewModel>();
        page.ApplyQueryAttributes(new Dictionary<string, object> { ["noteid"] = $"{noteId}", ["sectorid"] = $"{sectorId}" });
        return page;
    }

    private static async Task<Note> DrawSketchAsync(AppSession app, Sector sector, string title)
    {
        var page = app.Get<SketchDetailsViewModel>();
        page.ApplyQueryAttributes(new Dictionary<string, object> { ["noteid"] = "0", ["sectorid"] = $"{sector.Id}" });
        page.Note.Title = title;
        using MemoryStream drawing = new(PngBytes);
        await page.SaveAsync(drawing);
        return page.Note;
    }

    [Fact]
    public async Task DeletedNote_ShouldComeBackAsItWas_WhenTheUserTapsUndoOnTheToast()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Design");
        var sketch = await DrawSketchAsync(app, sector, "Charte");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Title = "Couleurs";
        note.Note.Content = "Voir #charte";
        note.Note.Keywords = "couleurs";
        await note.SaveCommand.ExecuteAsync(null);
        AppPlatform.ChooseAnswer = (_, choices) => choices.Single();
        await note.TapHashtagAsync("charte");
        var written = (await app.Get<INoteService>().GetAsync(note.Note.Id)).ShouldNotBeNull();
        var notesOfSector = await OpenSectorAsync(app, sector);

        // Act
        await note.DeleteCommand.ExecuteAsync(null);
        var toast = app.UndoToast;
        notesOfSector.SectorId = sector.Id;
        await Eventually.HappensAsync(() => notesOfSector.Notes.Count is 1 && !notesOfSector.IsLoading, "the list without the note");
        var undone = await app.TapUndoAsync();
        await Eventually.HappensAsync(() => notesOfSector.Notes.Count is 2 && !notesOfSector.IsLoading, "the note back in the list");

        // Assert
        toast.ShouldBe(AppResources.GetString("Undo_NoteDeleted"));
        undone.ShouldBeTrue();
        app.UndoToast.ShouldBeNull();
        var back = (await app.Get<INoteService>().GetAsync(written.Id)).ShouldNotBeNull();
        back.Title.ShouldBe("Couleurs");
        back.Content.ShouldBe("Voir #charte");
        back.Keywords.ShouldBe("couleurs");
        back.SectorId.ShouldBe(sector.Id);
        back.IsSensitive.ShouldBeFalse();
        back.CreatedAt.ShouldBe(written.CreatedAt);
        (await app.Get<INoteLinkService>().GetByNoteAsync(written.Id)).ShouldHaveSingleItem().SketchId.ShouldBe(sketch.Id);
    }

    [Fact]
    public async Task DeletedSensitiveNote_ShouldComeBackAmongTheSensitiveOnes_AndTheToastShouldNotNameIt()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Management");
        var salaries = new Note { SectorId = sector.Id, Title = "Salaires", Content = "Grille 2026" };
        _ = await app.Get<INoteService>().InsertAsync(salaries);
        await MarkSensitiveAsync(app, salaries);
        var sensitive = app.Get<SensitiveNotesViewModel>();
        await sensitive.LoadCommand.ExecuteAsync(null);
        var note = OpenNote(app, salaries.Id, sector.Id);
        await Eventually.HappensAsync(() => note.IsViewMode, "the note to load");

        // Act
        await note.DeleteCommand.ExecuteAsync(null);
        var toast = app.UndoToast.ShouldNotBeNull();
        await sensitive.LoadCommand.ExecuteAsync(null);
        var listedWhileDeleted = sensitive.Notes.Count;
        _ = await app.TapUndoAsync();
        await Eventually.HappensAsync(() => sensitive.Notes.Count is 1, "the note back among the sensitive ones");

        // Assert
        toast.ShouldNotContain("Salaires");
        toast.ShouldNotContain("Grille");
        listedWhileDeleted.ShouldBe(0);
        sensitive.Notes.ShouldHaveSingleItem().Id.ShouldBe(salaries.Id);
        (await OpenSectorAsync(app, sector)).Notes.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeletedNote_ShouldStayDeleted_OnceTheToastIsGone()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Produit");
        var existing = new Note { SectorId = sector.Id, Content = "Specs" };
        _ = await app.Get<INoteService>().InsertAsync(existing);
        var note = OpenNote(app, existing.Id, sector.Id);
        await Eventually.HappensAsync(() => note.IsViewMode, "the note to load");

        // Act
        await note.DeleteCommand.ExecuteAsync(null);
        await app.LetUndoToastGoAsync();
        var undone = await app.TapUndoAsync();

        // Assert
        undone.ShouldBeFalse();
        (await app.Get<INoteService>().GetAsync(existing.Id)).ShouldBeNull();
    }

    [Fact]
    public async Task RemovedLink_ShouldComeBack_WhenTheUserTapsUndoOnTheToast()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Design");
        var sketch = await DrawSketchAsync(app, sector, "Maquette");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Content = "Voir #maquette";
        await note.SaveCommand.ExecuteAsync(null);
        AppPlatform.ChooseAnswer = (_, choices) => choices.Single();
        await note.TapHashtagAsync("maquette");
        note.FollowUndo();

        // Act
        await note.RemoveLinkCommand.ExecuteAsync(note.Links.Single());
        var toast = app.UndoToast;
        var linksWhileRemoved = note.Links.Count;
        _ = await app.TapUndoAsync();
        await Eventually.HappensAsync(() => note.HasLinks, "the link back under the note");

        // Assert
        toast.ShouldBe(AppResources.GetString("Undo_LinkRemoved"));
        linksWhileRemoved.ShouldBe(0);
        var link = note.Links.ShouldHaveSingleItem();
        link.Word.ShouldBe("maquette");
        link.SketchId.ShouldBe(sketch.Id);
        link.LinkedTitle.ShouldBe("✏ Maquette");
    }

    [Fact]
    public async Task MovedNote_ShouldChangeSector_AndComeBack_WhenTheUserTapsUndoOnTheToast()
    {
        // Arrange
        using var app = new AppSession();
        var design = await AddSectorAsync(app, "Design");
        var product = await AddSectorAsync(app, "Produit");
        _ = await AddSectorAsync(app, "RH");
        var existing = new Note { SectorId = design.Id, Title = "Rituels", Content = "Démo le jeudi" };
        _ = await app.Get<INoteService>().InsertAsync(existing);
        var written = (await app.Get<INoteService>().GetAsync(existing.Id)).ShouldNotBeNull();
        var note = OpenNote(app, existing.Id, design.Id);
        await Eventually.HappensAsync(() => note.IsViewMode, "the note to load");
        note.EditCommand.Execute(null);
        AppPlatform.ChooseAnswer = (_, choices) => choices.Single(choice => choice == "Produit");

        // Act
        await note.MoveCommand.ExecuteAsync(null);
        var toast = app.UndoToast;
        var sectorOnScreen = note.Note.SectorId;
        var leftSector = (await OpenSectorAsync(app, design)).Notes.Count;
        var newSector = (await OpenSectorAsync(app, product)).Notes.Select(n => n.Id).ToList();
        var undone = await app.TapUndoAsync();

        // Assert
        var offered = AppPlatform.ChoicesShown.ShouldHaveSingleItem();
        offered.Title.ShouldBe(AppResources.GetString("Move_Title"));
        offered.Choices.ShouldBe(["Produit", "RH"]);
        toast.ShouldBe(AppResources.GetString("Undo_NoteMovedFormat", "Produit"));
        sectorOnScreen.ShouldBe(product.Id);
        leftSector.ShouldBe(0);
        newSector.ShouldBe([existing.Id]);
        undone.ShouldBeTrue();
        note.Note.SectorId.ShouldBe(design.Id);
        var back = (await app.Get<INoteService>().GetAsync(existing.Id)).ShouldNotBeNull();
        back.SectorId.ShouldBe(design.Id);
        back.Title.ShouldBe("Rituels");
        back.Content.ShouldBe("Démo le jeudi");
        back.CreatedAt.ShouldBe(written.CreatedAt);
        (await OpenSectorAsync(app, product)).Notes.ShouldBeEmpty();
    }

    [Fact]
    public async Task MovedNote_ShouldStayInItsNewSector_WhenItIsSavedAfterwards()
    {
        // Arrange
        using var app = new AppSession();
        var design = await AddSectorAsync(app, "Design");
        var product = await AddSectorAsync(app, "Produit");
        var existing = new Note { SectorId = design.Id, Content = "Démo le jeudi" };
        _ = await app.Get<INoteService>().InsertAsync(existing);
        var note = OpenNote(app, existing.Id, design.Id);
        await Eventually.HappensAsync(() => note.IsViewMode, "the note to load");
        note.EditCommand.Execute(null);
        AppPlatform.ChooseAnswer = (_, choices) => choices.Single();

        // Act: the text typed before the move is saved after it
        note.Note.Content = "Démo le vendredi";
        await note.MoveCommand.ExecuteAsync(null);
        await note.SaveCommand.ExecuteAsync(null);

        // Assert
        var saved = (await app.Get<INoteService>().GetAsync(existing.Id)).ShouldNotBeNull();
        saved.SectorId.ShouldBe(product.Id);
        saved.Content.ShouldBe("Démo le vendredi");
    }

    [Fact]
    public async Task MovedSensitiveNote_ShouldStaySensitive_AndTheToastShouldOnlyNameTheSector()
    {
        // Arrange
        using var app = new AppSession();
        var management = await AddSectorAsync(app, "Management");
        var hr = await AddSectorAsync(app, "RH");
        var salaries = new Note { SectorId = management.Id, Title = "Salaires", Content = "Grille 2026" };
        _ = await app.Get<INoteService>().InsertAsync(salaries);
        await MarkSensitiveAsync(app, salaries);
        var note = OpenNote(app, salaries.Id, management.Id);
        await Eventually.HappensAsync(() => note.IsViewMode, "the note to load");
        AppPlatform.ChooseAnswer = (_, choices) => choices.Single();

        // Act
        await note.MoveCommand.ExecuteAsync(null);

        // Assert
        app.UndoToast.ShouldBe(AppResources.GetString("Undo_NoteMovedFormat", "RH"));
        var moved = (await app.Get<INoteService>().GetAsync(salaries.Id)).ShouldNotBeNull();
        moved.SectorId.ShouldBe(hr.Id);
        moved.IsSensitive.ShouldBeTrue();
        (await OpenSectorAsync(app, hr)).Notes.ShouldBeEmpty();
    }

    [Fact]
    public async Task Move_ShouldChangeNothing_WhenTheUserCancelsTheChoice()
    {
        // Arrange
        using var app = new AppSession();
        var design = await AddSectorAsync(app, "Design");
        _ = await AddSectorAsync(app, "Produit");
        var existing = new Note { SectorId = design.Id, Content = "Démo le jeudi" };
        _ = await app.Get<INoteService>().InsertAsync(existing);
        var note = OpenNote(app, existing.Id, design.Id);
        await Eventually.HappensAsync(() => note.IsViewMode, "the note to load");
        AppPlatform.ChooseAnswer = (_, _) => AppResources.GetString("Common_Cancel");

        // Act
        await note.MoveCommand.ExecuteAsync(null);

        // Assert
        AppPlatform.ChoicesShown.Count.ShouldBe(1);
        app.UndoToast.ShouldBeNull();
        note.Note.SectorId.ShouldBe(design.Id);
        (await app.Get<INoteService>().GetAsync(existing.Id)).ShouldNotBeNull().SectorId.ShouldBe(design.Id);
    }

    [Fact]
    public async Task Move_ShouldSayThereIsNoOtherSector_WhenTheNotebookHasOnlyOne()
    {
        // Arrange
        using var app = new AppSession();
        var design = await AddSectorAsync(app, "Design");
        var existing = new Note { SectorId = design.Id, Content = "Démo le jeudi" };
        _ = await app.Get<INoteService>().InsertAsync(existing);
        var note = OpenNote(app, existing.Id, design.Id);
        await Eventually.HappensAsync(() => note.IsViewMode, "the note to load");

        // Act
        await note.MoveCommand.ExecuteAsync(null);

        // Assert
        AppPlatform.Alerts.ShouldHaveSingleItem().Title.ShouldBe(AppResources.GetString("Move_NoOtherSectorTitle"));
        AppPlatform.ChoicesShown.ShouldBeEmpty();
        app.UndoToast.ShouldBeNull();
    }

    [Fact]
    public async Task Move_ShouldNotBeOffered_ForANoteNotSavedYet()
    {
        // Arrange
        using var app = new AppSession();
        var design = await AddSectorAsync(app, "Design");
        _ = await AddSectorAsync(app, "Produit");
        var note = OpenNote(app, noteId: 0, design.Id);

        // Act
        await note.MoveCommand.ExecuteAsync(null);

        // Assert
        AppPlatform.ChoicesShown.ShouldBeEmpty();
        AppPlatform.Alerts.ShouldBeEmpty();
    }

    private static SketchDetailsViewModel OpenSketch(AppSession app, int noteId, int sectorId)
    {
        var page = app.Get<SketchDetailsViewModel>();
        page.ApplyQueryAttributes(new Dictionary<string, object> { ["noteid"] = $"{noteId}", ["sectorid"] = $"{sectorId}" });
        return page;
    }

    [Fact]
    public async Task LinkedVisual_DeletedFromTheNoteThenTakenBack_ShouldBeLinkedAgainOnTheNoteOnScreen()
    {
        // Arrange: a note on screen, and the visual one of its words leads to
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Design");
        var sketch = await DrawSketchAsync(app, sector, "Plan");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Content = "Voir #plan";
        await note.SaveCommand.ExecuteAsync(null);
        AppPlatform.ChooseAnswer = (_, choices) => choices.Single();
        await note.TapHashtagAsync("plan");
        var renders = 0;
        note.ContentRendered += () => renders++;

        // Act: the visual opened from the note and deleted there; back on the note, as its page does
        note.StopFollowingUndo();
        var visual = OpenSketch(app, sketch.Id, sector.Id);
        await Eventually.HappensAsync(() => visual.Note.Id == sketch.Id, "the visual loaded on its page");
        await visual.DeleteCommand.ExecuteAsync(null);
        note.FollowUndo();
        note.ApplyQueryAttributes(new Dictionary<string, object> { ["noteid"] = $"{note.Note.Id}", ["sectorid"] = $"{sector.Id}" });
        await Eventually.HappensAsync(() => !note.HasLinks, "the note without the link to the deleted visual");
        var rendersWhileDeleted = renders;
        var undone = await app.TapUndoAsync();
        await Eventually.HappensAsync(() => note.HasLinks && renders > rendersWhileDeleted, "the link back on the note on screen");
        await note.TapHashtagAsync("plan");

        // Assert: the word leads to the visual again, and tapping it adds no second link
        undone.ShouldBeTrue();
        note.Links.ShouldHaveSingleItem().SketchId.ShouldBe(sketch.Id);
        AppSession.LastRoute.ShouldBe($"{nameof(SketchDetailsPage)}?noteid={sketch.Id}&sectorid=0");
        (await app.Get<INoteLinkService>().GetByNoteAsync(note.Note.Id)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Note_ShouldNoLongerFollowTheToast_OnceItsPageIsLeft()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Design");
        _ = await DrawSketchAsync(app, sector, "Plan");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Content = "Voir #plan";
        await note.SaveCommand.ExecuteAsync(null);
        AppPlatform.ChooseAnswer = (_, choices) => choices.Single();
        await note.TapHashtagAsync("plan");
        note.FollowUndo();
        var other = new Note { SectorId = sector.Id, Content = "Autre" };
        _ = await app.Get<INoteService>().InsertAsync(other);

        // Act: the page left, its text changed elsewhere since, then a deletion taken back
        note.StopFollowingUndo();
        note.Note.Content = "Plus de mot";
        var renders = 0;
        note.ContentRendered += () => renders++;
        await app.Get<IUndoService>().OfferAsync("Note supprimée", await app.Get<INoteService>().TakeAsync(other.Id));
        var undone = await app.TapUndoAsync();
        await Task.Delay(100, TestContext.Current.CancellationToken);

        // Assert: the links of the note were not checked against the text of a page of the past
        undone.ShouldBeTrue();
        renders.ShouldBe(0);
        (await app.Get<INoteLinkService>().GetByNoteAsync(note.Note.Id)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task RemovedLink_ShouldNotComeBack_WhenItsWordWasLinkedAgainMeanwhile()
    {
        // Arrange
        using var app = new AppSession();
        var sector = await AddSectorAsync(app, "Design");
        var first = await DrawSketchAsync(app, sector, "Ancien plan");
        var second = await DrawSketchAsync(app, sector, "Nouveau plan");
        var note = OpenNote(app, noteId: 0, sector.Id);
        note.Note.Content = "Voir #plan";
        await note.SaveCommand.ExecuteAsync(null);
        note.FollowUndo();
        AppPlatform.ChooseAnswer = (_, choices) => choices.Single(c => c.Contains("Ancien"));
        await note.TapHashtagAsync("plan");

        // Act: the link removed, the word linked to another visual while the toast is still there, then « Annuler »
        await note.RemoveLinkCommand.ExecuteAsync(note.Links.Single());
        AppPlatform.ChooseAnswer = (_, choices) => choices.Single(c => c.Contains("Nouveau"));
        await note.TapHashtagAsync("plan");
        var undone = await app.TapUndoAsync();
        await note.TapHashtagAsync("plan");

        // Assert: one link for the word, the one just chosen
        undone.ShouldBeFalse();
        first.Id.ShouldNotBe(second.Id);
        note.Links.ShouldHaveSingleItem().SketchId.ShouldBe(second.Id);
        (await app.Get<INoteLinkService>().GetByNoteAsync(note.Note.Id)).ShouldHaveSingleItem().SketchId.ShouldBe(second.Id);
        AppSession.LastRoute.ShouldBe($"{nameof(SketchDetailsPage)}?noteid={second.Id}&sectorid=0");
    }
}
