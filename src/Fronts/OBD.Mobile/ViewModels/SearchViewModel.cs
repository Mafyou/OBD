namespace OBD.Mobile.ViewModels;

public partial class SearchViewModel(
    IPersonService personService,
    INoteService noteService,
    ISectorService sectorService,
    IUndoService undoService,
    TimeProvider timeProvider) : ObservableObject
{
    private bool _isFollowingUndo;

    // Typing goes faster than this: the search runs once the user pauses, not for each letter
    private static readonly TimeSpan TypingPause = TimeSpan.FromMilliseconds(250);

    private readonly LatestRequest _latestSearch = new();

    [ObservableProperty]
    public partial string SearchQuery { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ObservableCollection<SearchResult> Results { get; set; } = [];

    [ObservableProperty]
    public partial bool HasResults { get; set; }

    [ObservableProperty]
    public partial bool HasSearched { get; set; }

    [ObservableProperty]
    public partial bool HasNoResults { get; set; }

    [ObservableProperty]
    public partial bool IsSearching { get; set; }

    /// <summary>
    /// The sensitive notes are searched too: only after the check that opens them (<see cref="ToggleSensitiveCommand"/>),
    /// and until <see cref="LockSensitive"/>.
    /// </summary>
    [ObservableProperty]
    public partial bool IncludesSensitive { get; set; }

    partial void OnSearchQueryChanged(string value) => _ = SearchAsync(value, _latestSearch.Next());

    /// <summary>The lock beside the search: opened by the check of the sensitive notes, closed by a tap.</summary>
    [RelayCommand]
    private async Task ToggleSensitiveAsync(CancellationToken stoppingToken)
    {
        if (IncludesSensitive)
        {
            LockSensitive();
            return;
        }

        if (!await SensitiveAccess.AuthenticateAsync())
            return;

        IncludesSensitive = true;
        await SearchAsync(SearchQuery, _latestSearch.Next(), isTyped: false);
    }

    /// <summary>
    /// The sensitive notes leave the results at once and are searched no more, until the next check: the lock tapped,
    /// the search closed, the app left.
    /// </summary>
    public void LockSensitive()
    {
        if (!IncludesSensitive)
            return;

        IncludesSensitive = false;

        // Off the screen now, without waiting for the search to answer
        Results = [.. Results.Where(result => !result.IsSensitive)];
        HasResults = Results.Count > 0;
        _ = SearchAsync(SearchQuery, _latestSearch.Next(), isTyped: false);
    }

    private async Task SearchAsync(string query, CancellationToken stoppingToken, bool isTyped = true)
    {
        // « Annuler » on the toast brings back something opened from the results: they are searched again
        if (!_isFollowingUndo)
        {
            _isFollowingUndo = true;
            undoService.TakenBack += () => _ = SearchAsync(SearchQuery, _latestSearch.Next());
        }

        if (string.IsNullOrWhiteSpace(query))
        {
            Results = [];
            HasResults = false;
            HasSearched = false;
            HasNoResults = false;
            IsSearching = false;
            return;
        }

        IsSearching = true;
        HasSearched = true;

        try
        {
            if (isTyped)
                await Task.Delay(TypingPause, timeProvider, stoppingToken);

            var includesSensitive = IncludesSensitive;
            var personsTask = personService.SearchAsync(query);
            var notesTask = noteService.SearchAsync(query, includesSensitive);
            var sectorsTask = sectorService.SearchAsync(query);
            var (persons, notes, sectors) = (await personsTask, await notesTask, await sectorsTask);

            // A newer search started meanwhile: its results are the ones to show
            if (stoppingToken.IsCancellationRequested)
                return;

            // Locked while the notes were read: what was found with the sensitive ones is not shown
            if (includesSensitive && !IncludesSensitive)
                return;

            var sectorSubtitle = AppResources.GetString("Search_SectorSubtitle");
            List<SearchResult> items = new(persons.Count + notes.Count + sectors.Count);
            items.AddRange(persons.Select(p => new SearchResult(ResultType.Person, p.Name, p.Position, p.Id, 0, TypeNote.Text)));
            items.AddRange(notes.Select(n => new SearchResult(ResultType.Note, n.DisplayText, n.Keywords, n.Id, n.SectorId, n.Type, n.IsSensitive)));
            items.AddRange(sectors.Select(s => new SearchResult(ResultType.Sector, s.Name, sectorSubtitle, s.Id, s.Id, TypeNote.Text)));

            Results = [.. items];
            HasResults = items.Count > 0;
            HasNoResults = items.Count is 0;
            IsSearching = false;
        }
        catch (OperationCanceledException)
        {
            // Replaced by the next search, which updates the screen
        }
    }

    [RelayCommand]
    private async Task OpenResultAsync(SearchResult item)
    {
        // A sensitive note is only among the results while they are unlocked
        if (item.IsSensitive && !IncludesSensitive)
            return;

        var route = item switch
        {
            { ResultType: ResultType.Person } => $"{nameof(PersonDetailsPage)}?id={item.Id}",
            { ResultType: ResultType.Sector } => $"{nameof(NotesSectorPage)}?sectorid={item.Id}",
            { NoteType: TypeNote.Text } => $"{nameof(NoteDetailPage)}?noteid={item.Id}&sectorid={item.SectorId}",
            _ => $"{nameof(SketchDetailsPage)}?noteid={item.Id}&sectorid={item.SectorId}",
        };
        await Shell.Current.GoToAsync(route);
    }
}