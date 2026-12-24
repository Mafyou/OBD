namespace OBD.Mobile.ViewModels;

public partial class NoteDetailViewModel(INoteService noteService, INoteLinkService noteLinkService) : ObservableObject, IQueryAttributable
{
    [ObservableProperty]
    public partial Note Note { get; set; } = new();

    [ObservableProperty]
    public partial bool IsNew { get; set; } = true;

    [ObservableProperty]
    public partial string PageTitle { get; set; } = AppResources.GetString("NoteDetail_NewTitle");

    [ObservableProperty]
    public partial ObservableCollection<NoteLink> Links { get; set; } = [];

    [ObservableProperty]
    public partial bool HasLinks { get; set; }

    [ObservableProperty]
    public partial bool IsViewMode { get; set; }

    [ObservableProperty]
    public partial bool IsEditMode { get; set; } = true;

    // Code-behind subscribes to re-render #hashtag spans
    public event Action? ContentRendered;

    // Shell applies the query of the route again each time the page comes back to the front: a popup closed,
    // a pushed page popped. Only the first application chooses the note, or the one on screen would be replaced.
    private bool _isQueryApplied;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (_isQueryApplied)
        {
            // Back from a linked sketch: it may have been renamed or deleted
            if (!IsNew)
                _ = RefreshLinksAndRenderAsync();
            return;
        }

        _isQueryApplied = true;

        int noteId = 0;
        int sectorId = 0;

        if (query.TryGetValue("noteid", out var nVal) && int.TryParse(nVal?.ToString(), out int nId))
            noteId = nId;
        if (query.TryGetValue("sectorid", out var sVal) && int.TryParse(sVal?.ToString(), out int sId))
            sectorId = sId;

        _ = LoadAsync(noteId, sectorId);
    }

    private async Task LoadAsync(int noteId, int sectorId)
    {
        if (noteId is 0)
        {
            Note = new Note { SectorId = sectorId };
            IsNew = true;
            IsViewMode = false;
            IsEditMode = true;
            PageTitle = AppResources.GetString("NoteDetail_NewTitle");
            Links = [];
            HasLinks = false;
        }
        else
        {
            Note = await noteService.GetAsync(noteId) ?? new Note { SectorId = sectorId };
            IsNew = false;
            PageTitle = AppResources.GetString("NoteDetail_Title");
            await noteLinkService.DropDeadAsync(Note);
            await RefreshLinksAsync();
            IsViewMode = true;
            IsEditMode = false;
            ContentRendered?.Invoke();
        }
    }

    private async Task RefreshLinksAndRenderAsync()
    {
        // Not while the text is being changed: a word half typed is not a word taken out
        if (IsViewMode)
            await noteLinkService.DropDeadAsync(Note);
        await RefreshLinksAsync();
        ContentRendered?.Invoke();
    }

    private async Task RefreshLinksAsync()
    {
        var rawLinks = await noteLinkService.GetByNoteAsync(Note.Id);
        // Titles only: reading every note brought the image of each sketch along
        var visualMap = (await noteService.GetVisualsAsync()).ToDictionary(n => n.Id);

        foreach (var link in rawLinks)
        {
            var visual = visualMap.GetValueOrDefault(link.SketchId);
            link.IsSensitive = IsHidden(visual);
            link.LinkedTitle = visual switch
            {
                null => AppResources.GetString("NoteDetail_DefaultVisualName"),
                _ when link.IsSensitive => AppResources.GetString("NoteDetail_SensitiveVisual"),
                _ => visual.DisplayText,
            };
        }

        Links = new ObservableCollection<NoteLink>(rawLinks);
        HasLinks = Links.Count > 0;
    }

    // The sensitive sketches stay hidden behind a note of a sector, title included. A sensitive note was itself opened
    // after the check: it shows them.
    private bool IsHidden(Note? visual) => visual is { IsSensitive: true } && !Note.IsSensitive;

    [RelayCommand]
    private void Edit()
    {
        IsViewMode = false;
        IsEditMode = true;
    }

    [RelayCommand]
    private async Task SaveAsync(CancellationToken stoppingToken)
    {
        // Saved without a word: nothing to keep, as for a sketch without a line
        if (IsNew && Note.IsBlank)
        {
            await Shell.Current.GoToAsync("..");
            return;
        }

        if (IsNew)
        {
            await noteService.InsertAsync(Note);
            IsNew = false;
            PageTitle = AppResources.GetString("NoteDetail_Title");
        }
        else
        {
            await noteService.UpdateAsync(Note);
        }

        // The title and the keywords just typed: a note tells nothing of its changes
        OnPropertyChanged(nameof(Note));
        await noteLinkService.DropDeadAsync(Note);
        await RefreshLinksAsync();
        IsViewMode = true;
        IsEditMode = false;
        ContentRendered?.Invoke();
    }

    [RelayCommand]
    private async Task DeleteAsync(CancellationToken stoppingToken)
    {
        await noteService.DeleteAsync(Note);
        await Shell.Current.GoToAsync("..");
    }

    // Called from code-behind when user taps a #word span
    [RelayCommand]
    public async Task TapHashtagAsync(string word)
    {
        var existing = Links.FirstOrDefault(l => l.Word.Equals(word, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            await OpenLinkedSketchAsync(existing);
            return;
        }

        List<Note> visuals = [.. (await noteService.GetVisualsAsync()).Where(visual => !IsHidden(visual))];

        if (visuals.Count is 0)
        {
            await Dialogs.AlertAsync(
                AppResources.GetString("NoteDetail_NoVisualTitle"),
                AppResources.GetString("NoteDetail_NoVisualMessage"),
                AppResources.GetString("Common_Ok"));
            return;
        }

        var cancel = AppResources.GetString("Common_Cancel");
        var names = VisualNames.Of(visuals);
        var chosen = await Dialogs.ChooseAsync(AppResources.GetString("NoteDetail_LinkPromptFormat", word), cancel, null, [.. visuals.Select(visual => names[visual.Id])]);

        if (string.IsNullOrEmpty(chosen) || chosen == cancel)
            return;

        var visual = visuals.FirstOrDefault(visual => names[visual.Id] == chosen);
        if (visual is null) return;

        await noteLinkService.InsertAsync(new NoteLink { NoteId = Note.Id, Word = word, SketchId = visual.Id });
        await RefreshLinksAsync();
        ContentRendered?.Invoke();
    }

    [RelayCommand]
    private static async Task OpenLinkedSketchAsync(NoteLink link)
    {
        if (link.IsSensitive && !await SensitiveAccess.AuthenticateAsync())
            return;

        await Shell.Current.GoToAsync($"{nameof(SketchDetailsPage)}?noteid={link.SketchId}&sectorid=0");
    }

    [RelayCommand]
    private async Task RemoveLinkAsync(NoteLink link, CancellationToken stoppingToken)
    {
        await noteLinkService.DeleteAsync(link);
        Links.Remove(link);
        HasLinks = Links.Count > 0;
        ContentRendered?.Invoke();
    }
}
