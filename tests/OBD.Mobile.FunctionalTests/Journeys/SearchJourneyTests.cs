namespace OBD.Mobile.FunctionalTests.Journeys;

/// <summary>Search tab: the user types, pauses, and opens what was found among people, notes and sectors.</summary>
[Collection(AppCollection.Name)]
public class SearchJourneyTests
{
    private static readonly TimeSpan TypingPause = TimeSpan.FromMilliseconds(250);

    [Fact]
    public async Task Search_ShouldFindPeopleNotesAndSectors_OnceTheUserPauses()
    {
        // Arrange
        using var app = new AppSession();
        await app.Get<DataSeeder>().SeedAsync();
        var search = app.Get<SearchViewModel>();

        // Act
        search.SearchQuery = "design";
        var searchingBeforePause = search.IsSearching && search.HasSearched && !search.HasResults;
        app.Clock.Advance(TypingPause);
        await Eventually.HappensAsync(() => search.HasResults && !search.IsSearching, "the results of the search");

        // Assert
        searchingBeforePause.ShouldBeTrue();
        search.HasNoResults.ShouldBeFalse();
        search.Results.ShouldContain(r => r.ResultType == ResultType.Person && r.Title == "Marc Leroy" && r.Subtitle == "Designer UX");
        search.Results.ShouldContain(r => r.ResultType == ResultType.Sector && r.Title == "Design");
        search.Results.ShouldContain(r => r.ResultType == ResultType.Note && r.Subtitle.Contains("design system"));
    }

    [Fact]
    public async Task SearchResults_ShouldOpenThePageOfEachKindOfRecord()
    {
        // Arrange
        using var app = new AppSession();
        await app.Get<DataSeeder>().SeedAsync();
        var sketch = new Note { SectorId = 3, Type = TypeNote.Sketch, Title = "Design tokens" };
        _ = await app.Get<INoteService>().InsertAsync(sketch);
        var search = app.Get<SearchViewModel>();
        search.SearchQuery = "design";
        app.Clock.Advance(TypingPause);
        await Eventually.HappensAsync(() => search.HasResults, "the results of the search");
        var person = search.Results.Single(r => r.ResultType == ResultType.Person);
        var sector = search.Results.Single(r => r.ResultType == ResultType.Sector);
        var textNote = search.Results.Single(r => r.ResultType == ResultType.Note && r.NoteType == TypeNote.Text);
        var sketchResult = search.Results.Single(r => r.ResultType == ResultType.Note && r.NoteType == TypeNote.Sketch);

        // Act
        foreach (var result in new[] { person, sector, textNote, sketchResult })
            await search.OpenResultCommand.ExecuteAsync(result);

        // Assert
        AppPlatform.Routes.ShouldBe(
        [
            $"{nameof(PersonDetailsPage)}?id={person.Id}",
            $"{nameof(NotesSectorPage)}?sectorid={sector.Id}",
            $"{nameof(NoteDetailPage)}?noteid={textNote.Id}&sectorid={textNote.SectorId}",
            $"{nameof(SketchDetailsPage)}?noteid={sketch.Id}&sectorid=3",
        ]);
        sketchResult.Title.ShouldBe("✏ Design tokens");
    }

    [Fact]
    public async Task Search_ShouldRunOnlyForTheLastWordTyped()
    {
        // Arrange
        using var app = new AppSession();
        await app.Get<DataSeeder>().SeedAsync();
        var search = app.Get<SearchViewModel>();

        // Act: "S" alone would find most of the notebook
        search.SearchQuery = "S";
        search.SearchQuery = "So";
        search.SearchQuery = "Sophie";
        app.Clock.Advance(TypingPause);
        await Eventually.HappensAsync(() => search.HasResults && !search.IsSearching, "the results of the last search");
        app.Clock.Advance(TypingPause);

        // Assert
        search.Results.ShouldHaveSingleItem().Title.ShouldBe("Sophie Martin");
    }

    [Fact]
    public async Task Search_ShouldSayNothingWasFound()
    {
        // Arrange
        using var app = new AppSession();
        await app.Get<DataSeeder>().SeedAsync();
        var search = app.Get<SearchViewModel>();

        // Act
        search.SearchQuery = "kubernetes";
        app.Clock.Advance(TypingPause);
        await Eventually.HappensAsync(() => !search.IsSearching, "the search to end");

        // Assert
        search.HasSearched.ShouldBeTrue();
        search.HasNoResults.ShouldBeTrue();
        search.Results.ShouldBeEmpty();
    }

    [Fact]
    public async Task ClearedSearch_ShouldGoBackToTheEmptyScreen()
    {
        // Arrange
        using var app = new AppSession();
        await app.Get<DataSeeder>().SeedAsync();
        var search = app.Get<SearchViewModel>();
        search.SearchQuery = "Thomas";
        app.Clock.Advance(TypingPause);
        await Eventually.HappensAsync(() => search.HasResults && !search.IsSearching, "the results of the search");

        // Act
        search.SearchQuery = string.Empty;

        // Assert
        search.Results.ShouldBeEmpty();
        search.HasResults.ShouldBeFalse();
        search.HasSearched.ShouldBeFalse();
        search.HasNoResults.ShouldBeFalse();
        search.IsSearching.ShouldBeFalse();
    }

    [Fact]
    public async Task Search_ShouldNeverShowASensitiveNote()
    {
        // Arrange
        using var app = new AppSession();
        var secret = new Note { Content = "Augmentations prévues", Keywords = "augmentation" };
        _ = await app.Get<INoteService>().InsertAsync(secret);
        _ = await app.Get<INoteService>().SetSensitiveAsync(secret.Id, isSensitive: true);
        var search = app.Get<SearchViewModel>();

        // Act
        search.SearchQuery = "augmentation";
        app.Clock.Advance(TypingPause);
        await Eventually.HappensAsync(() => !search.IsSearching, "the search to end");

        // Assert
        search.HasNoResults.ShouldBeTrue();
    }

    [Fact]
    public async Task Search_ShouldFindADeletedNoteAgain_OnceTheDeletionIsTakenBack()
    {
        // Arrange
        using var app = new AppSession();
        var sector = new Sector { Name = "Produit" };
        _ = await app.Get<ISectorService>().InsertAsync(sector);
        var existing = new Note { SectorId = sector.Id, Content = "Feuille de route 2027" };
        _ = await app.Get<INoteService>().InsertAsync(existing);
        var search = app.Get<SearchViewModel>();
        search.SearchQuery = "route";
        app.Clock.Advance(TypingPause);
        await Eventually.HappensAsync(() => search.HasResults && !search.IsSearching, "the results of the search");
        var note = app.Get<NoteDetailViewModel>();
        note.ApplyQueryAttributes(new Dictionary<string, object> { ["noteid"] = $"{existing.Id}", ["sectorid"] = $"{sector.Id}" });
        await Eventually.HappensAsync(() => note.IsViewMode, "the note to load");
        await note.DeleteCommand.ExecuteAsync(null);
        search.SearchQuery = "route ";
        app.Clock.Advance(TypingPause);
        await Eventually.HappensAsync(() => search.HasNoResults && !search.IsSearching, "the search without the note");

        // Act
        _ = await app.TapUndoAsync();
        await Eventually.HappensAsync(() => search.IsSearching, "the search to start again");
        app.Clock.Advance(TypingPause);
        await Eventually.HappensAsync(() => search.HasResults && !search.IsSearching, "the note back in the results");

        // Assert
        search.Results.ShouldHaveSingleItem().Id.ShouldBe(existing.Id);
    }

    private static async Task<(Note Open, Note Secret)> WriteASensitiveNoteAsync(AppSession app)
    {
        var sector = new Sector { Name = "Management" };
        _ = await app.Get<ISectorService>().InsertAsync(sector);
        var open = new Note { SectorId = sector.Id, Title = "Budget", Content = "Enveloppe du trimestre" };
        var secret = new Note { SectorId = sector.Id, Title = "Paie", Content = "Budget des augmentations", Keywords = "rh", IsSensitive = true };
        _ = await app.Get<INoteService>().InsertAsync(open);
        _ = await app.Get<INoteService>().InsertAsync(secret);
        return (open, secret);
    }

    private static async Task<SearchViewModel> SearchAsync(AppSession app, string query)
    {
        var search = app.Get<SearchViewModel>();
        search.SearchQuery = query;
        app.Clock.Advance(TypingPause);
        await Eventually.HappensAsync(() => search.HasSearched && !search.IsSearching, "the results of the search");
        return search;
    }

    [Fact]
    public async Task Search_ShouldFindTheSensitiveNotes_OnceTheirCheckIsPassed()
    {
        // Arrange
        using var app = new AppSession();
        var (open, secret) = await WriteASensitiveNoteAsync(app);
        var search = await SearchAsync(app, "budget");
        var foundWhileLocked = search.Results.ToList();

        // Act: the lock beside the search, then the fingerprint
        await search.ToggleSensitiveCommand.ExecuteAsync(null);

        // Assert
        foundWhileLocked.ShouldHaveSingleItem().Id.ShouldBe(open.Id);
        AppPlatform.BiometricPrompts.ShouldBe(1);
        search.IncludesSensitive.ShouldBeTrue();
        search.Results.Count.ShouldBe(2);
        var found = search.Results.Single(result => result.IsSensitive);
        found.Id.ShouldBe(secret.Id);
        found.Title.ShouldBe("Paie");
        found.Subtitle.ShouldBe("rh");
        search.Results.Single(result => !result.IsSensitive).Id.ShouldBe(open.Id);
    }

    [Fact]
    public async Task Search_ShouldKeepFindingTheSensitiveNotes_ForTheNextWordsTyped_UntilItIsLocked()
    {
        // Arrange
        using var app = new AppSession();
        var (_, secret) = await WriteASensitiveNoteAsync(app);
        var search = await SearchAsync(app, "budget");
        await search.ToggleSensitiveCommand.ExecuteAsync(null);

        // Act
        search.SearchQuery = "augmentations";
        app.Clock.Advance(TypingPause);
        await Eventually.HappensAsync(() => search.Results is [{ IsSensitive: true }] && !search.IsSearching, "the sensitive note found by another word");
        var foundByItsWords = search.Results.Single().Id;
        await search.OpenResultCommand.ExecuteAsync(search.Results.Single());

        // Assert
        foundByItsWords.ShouldBe(secret.Id);
        AppPlatform.BiometricPrompts.ShouldBe(1);
        AppSession.LastRoute.ShouldBe($"{nameof(NoteDetailPage)}?noteid={secret.Id}&sectorid={secret.SectorId}");
    }

    [Fact]
    public async Task Search_ShouldStayLocked_WhenTheCheckFails()
    {
        // Arrange
        using var app = new AppSession();
        var (open, _) = await WriteASensitiveNoteAsync(app);
        var search = await SearchAsync(app, "budget");
        AppPlatform.BiometricsSucceed = false;

        // Act
        await search.ToggleSensitiveCommand.ExecuteAsync(null);
        search.SearchQuery = "paie";
        app.Clock.Advance(TypingPause);
        await Eventually.HappensAsync(() => search.HasNoResults && !search.IsSearching, "the search of a word only a sensitive note holds");

        // Assert
        AppPlatform.BiometricPrompts.ShouldBe(1);
        search.IncludesSensitive.ShouldBeFalse();
        search.Results.ShouldBeEmpty();
        (await SearchAsync(app, "budget")).Results.ShouldHaveSingleItem().Id.ShouldBe(open.Id);
    }

    [Fact]
    public async Task LockedAgain_ShouldTakeTheSensitiveNotesOffTheResultsAtOnce()
    {
        // Arrange
        using var app = new AppSession();
        var (open, secret) = await WriteASensitiveNoteAsync(app);
        var search = await SearchAsync(app, "budget");
        await search.ToggleSensitiveCommand.ExecuteAsync(null);
        var sensitiveResult = search.Results.Single(result => result.IsSensitive);

        // Act: the lock tapped again
        await search.ToggleSensitiveCommand.ExecuteAsync(null);
        var shownAtOnce = search.Results.ToList();
        await search.OpenResultCommand.ExecuteAsync(sensitiveResult);
        await Eventually.HappensAsync(() => !search.IsSearching, "the search run again without the sensitive notes");

        // Assert
        sensitiveResult.Id.ShouldBe(secret.Id);
        shownAtOnce.ShouldHaveSingleItem().Id.ShouldBe(open.Id);
        search.IncludesSensitive.ShouldBeFalse();
        search.Results.ShouldHaveSingleItem().Id.ShouldBe(open.Id);
        AppPlatform.Routes.ShouldBeEmpty();
        AppPlatform.BiometricPrompts.ShouldBe(1);
    }

    [Fact]
    public async Task ClosedSearch_ShouldAskForTheCheckAgain_BeforeFindingTheSensitiveNotes()
    {
        // Arrange
        using var app = new AppSession();
        _ = await WriteASensitiveNoteAsync(app);
        var search = await SearchAsync(app, "paie");
        await search.ToggleSensitiveCommand.ExecuteAsync(null);
        var foundWhileUnlocked = search.Results.Count;

        // Act: the page closed, or the app left, as the page tells its view model
        search.LockSensitive();
        var shownAtOnce = search.Results.Count;
        search.LockSensitive();
        var reopened = await SearchAsync(app, "paie");
        var foundOnceReopened = reopened.Results.Count;
        await reopened.ToggleSensitiveCommand.ExecuteAsync(null);

        // Assert
        foundWhileUnlocked.ShouldBe(1);
        shownAtOnce.ShouldBe(0);
        foundOnceReopened.ShouldBe(0);
        reopened.HasNoResults.ShouldBeFalse();
        reopened.Results.ShouldHaveSingleItem().IsSensitive.ShouldBeTrue();
        AppPlatform.BiometricPrompts.ShouldBe(2);
    }

    [Fact]
    public async Task UnlockedSearch_ShouldFindNothingMore_BeforeAWordIsTyped()
    {
        // Arrange
        using var app = new AppSession();
        _ = await WriteASensitiveNoteAsync(app);
        var search = app.Get<SearchViewModel>();

        // Act
        await search.ToggleSensitiveCommand.ExecuteAsync(null);

        // Assert
        search.IncludesSensitive.ShouldBeTrue();
        search.Results.ShouldBeEmpty();
        search.HasSearched.ShouldBeFalse();
    }
}
