namespace OBD.Mobile.ViewModels;

public partial class NoteDetailViewModel(
    INoteService noteService,
    INoteLinkService noteLinkService,
    ISectorService sectorService,
    IUndoService undoService,
    INotePhotoStore photoStore) : ObservableObject, IQueryAttributable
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

    /// <summary>The photo joined to the note, as on screen: the one just taken or chosen while it is not saved yet.</summary>
    [ObservableProperty]
    public partial ImageSource? PhotoImage { get; set; }

    [ObservableProperty]
    public partial bool HasPhoto { get; set; }

    // The photo of the note as it is saved: the one on screen replaces it when the note is saved
    private string _savedPhoto = string.Empty;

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

    /// <summary>
    /// While the page is on screen: « Annuler » on the toast may bring back a visual one of its #words led to. Not
    /// longer (<see cref="StopFollowingUndo"/>): a page that was left would check the links against a text of the past.
    /// </summary>
    public void FollowUndo()
    {
        undoService.TakenBack -= OnTakenBack;
        undoService.TakenBack += OnTakenBack;
    }

    public void StopFollowingUndo() => undoService.TakenBack -= OnTakenBack;

    private void OnTakenBack()
    {
        if (!IsNew)
            _ = RefreshLinksAndRenderAsync();
    }

    // What was typed when the camera or the photos came in front, if the app was closed meanwhile; read once
    private static NoteDraft? TakeDraft(int noteId, int sectorId)
    {
        if (NoteDraft.FromText(Preferences.Default.Get(NoteDraft.Key, string.Empty)) is not { } draft || !draft.IsOf(noteId, sectorId))
            return null;

        Preferences.Default.Remove(NoteDraft.Key);
        return draft;
    }

    private async Task LoadAsync(int noteId, int sectorId)
    {
        var draft = TakeDraft(noteId, sectorId);
        if (noteId is 0)
        {
            // Filled before it is shown: a note tells nothing of its changes, the fields would stay empty over what was typed
            Note fresh = new() { SectorId = sectorId };
            draft?.PutIn(fresh);
            Note = fresh;
            IsNew = true;
            IsViewMode = false;
            IsEditMode = true;
            PageTitle = AppResources.GetString("NoteDetail_NewTitle");
            Links = [];
            HasLinks = false;
            _savedPhoto = string.Empty;
            ShowPhoto();
        }
        else
        {
            var saved = await noteService.GetAsync(noteId) ?? new Note { SectorId = sectorId };
            _savedPhoto = saved.Photo;
            draft?.PutIn(saved);
            Note = saved;
            ShowPhoto();
            IsNew = false;
            PageTitle = AppResources.GetString("NoteDetail_Title");
            if (draft is not null)
            {
                // Back in the middle of the change: unsaved as it was, and its links not checked against a text half typed
                await RefreshLinksAsync();
                IsViewMode = false;
                IsEditMode = true;
                return;
            }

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

        // The photo the note held before this one, or before it was removed: no note holds it any more
        if (_savedPhoto != Note.Photo)
        {
            photoStore.Delete(_savedPhoto);
            _savedPhoto = Note.Photo;
        }

        // The title and the keywords just typed: a note tells nothing of its changes
        OnPropertyChanged(nameof(Note));
        await noteLinkService.DropDeadAsync(Note);
        await RefreshLinksAsync();
        IsViewMode = true;
        IsEditMode = false;
        ContentRendered?.Invoke();
    }

    /// <summary>To another sector, at once: what is being typed stays on screen, unsaved as before.</summary>
    [RelayCommand]
    private async Task MoveAsync(CancellationToken stoppingToken)
    {
        if (!IsNew)
            await NoteMove.AskAsync(Note, sectorService, noteService, undoService, "Undo_NoteMovedFormat");
    }

    [RelayCommand]
    private Task TakePhotoAsync(CancellationToken stoppingToken) =>
        JoinPhotoAsync(PhotoSource.TakeAsync, "SketchDetail_CameraErrorMessage", stoppingToken);

    [RelayCommand]
    private Task PickPhotoAsync(CancellationToken stoppingToken) =>
        JoinPhotoAsync(PhotoSource.PickAsync, "SketchDetail_GalleryErrorMessage", stoppingToken);

    // Kept among the photos of the app at once, joined to the note when it is saved
    private async Task JoinPhotoAsync(Func<Task<Stream?>> source, string errorKey, CancellationToken stoppingToken)
    {
        try
        {
            await using var picture = await AwayFromTheAppAsync(source);
            if (picture is null)
                return;

            var name = await photoStore.SaveAsync(picture, stoppingToken);
            DropUnsavedPhoto();
            Note.Photo = name;
            ShowPhoto();
        }
        catch (Exception)
        {
            await Dialogs.AlertAsync(AppResources.GetString("Common_Error"), AppResources.GetString(errorKey), AppResources.GetString("Common_Ok"));
        }
    }

    // Another app comes in front, and Android may close this one meanwhile: what is typed is put aside for the time
    // it takes, and found again when the note is opened (LoadAsync)
    private async Task<Stream?> AwayFromTheAppAsync(Func<Task<Stream?>> source)
    {
        Preferences.Default.Set(NoteDraft.Key, NoteDraft.Of(Note).ToText());
        try
        {
            return await source();
        }
        finally
        {
            Preferences.Default.Remove(NoteDraft.Key);
        }
    }

    /// <summary>Off the note on screen; the saved note keeps its photo until « Save ».</summary>
    [RelayCommand]
    private void RemovePhoto()
    {
        DropUnsavedPhoto();
        Note.Photo = string.Empty;
        ShowPhoto();
    }

    [RelayCommand]
    private async Task OpenPhotoAsync(CancellationToken stoppingToken)
    {
        if (HasPhoto)
            await Shell.Current.GoToAsync($"{nameof(PhotoPage)}?photo={Uri.EscapeDataString(Note.Photo)}");
    }

    // A photo taken or chosen and replaced before the note was saved was never the photo of a note
    private void DropUnsavedPhoto()
    {
        if (Note.Photo != _savedPhoto)
            photoStore.Delete(Note.Photo);
    }

    private void ShowPhoto()
    {
        var name = Note.Photo;
        HasPhoto = photoStore.Exists(name);

        // Read as a stream, not shown as a file: Android keeps a resized copy of the files it shows in the image cache
        // of the app, where the photo of a note deleted for good would stay
        PhotoImage = HasPhoto ? ImageSource.FromStream(() => photoStore.OpenRead(name) ?? Stream.Null) : null;
    }

    [RelayCommand]
    private async Task DeleteAsync(CancellationToken stoppingToken)
    {
        // The note comes back as it was saved: a photo joined since and not saved goes
        DropUnsavedPhoto();
        var deletion = await noteService.TakeAsync(Note.Id);
        await Shell.Current.GoToAsync("..");
        // Said over the list the note left, with the way back
        await undoService.OfferAsync(AppResources.GetString("Undo_NoteDeleted"), deletion);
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
        var removal = await noteLinkService.TakeAsync(link);
        Links.Remove(link);
        HasLinks = Links.Count > 0;
        ContentRendered?.Invoke();
        // Taken back, the page shows it again as for a visual brought back (OnTakenBack)
        await undoService.OfferAsync(AppResources.GetString("Undo_LinkRemoved"), removal);
    }
}
