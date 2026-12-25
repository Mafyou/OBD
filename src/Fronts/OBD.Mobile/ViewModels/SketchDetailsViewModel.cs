namespace OBD.Mobile.ViewModels;

public partial class SketchDetailsViewModel(INoteService noteService, ISectorService sectorService, IUndoService undoService) : ObservableObject, IQueryAttributable
{
    [ObservableProperty]
    public partial Note Note { get; set; } = new();

    [ObservableProperty]
    public partial bool IsNew { get; set; } = true;

    [ObservableProperty]
    public partial string PageTitle { get; set; } = AppResources.GetString("SketchDetail_NewTitle");

    [ObservableProperty]
    public partial ImageSource? CurrentImage { get; set; }

    [ObservableProperty]
    public partial bool HasBackground { get; set; }

    partial void OnCurrentImageChanged(ImageSource? value)
    {
        HasBackground = value is not null;
        OnPropertyChanged(nameof(CanClear));
    }

    public bool CanClear => HasBackground;

    [ObservableProperty]
    public partial Color LineColor { get; set; } = AppColors.Get("ColorWhite", Colors.White);

    [ObservableProperty]
    public partial string SelectedColorName { get; set; } = "White";

    [RelayCommand]
    private void SetLineColor(string colorName)
    {
        SelectedColorName = colorName;
        LineColor = colorName switch
        {
            "Green" => AppColors.Get("AccentPrimary", Colors.White),
            "Red" => AppColors.Get("DangerColor", Colors.White),
            _ => AppColors.Get("ColorWhite", Colors.White),
        };
    }

    [ObservableProperty]
    public partial bool IsViewMode { get; set; }

    [ObservableProperty]
    public partial bool IsEditMode { get; set; } = true;

    // Shell applies the query of the route again each time the page comes back to the front (a popup closed):
    // only the first application chooses the sketch, or the name and the background being edited would be lost.
    private bool _isQueryApplied;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (_isQueryApplied)
            return;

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
            Note = new Note { SectorId = sectorId, Type = TypeNote.Sketch };
            IsNew = true;
            IsViewMode = false;
            IsEditMode = true;
            PageTitle = AppResources.GetString("SketchDetail_NewTitle");
        }
        else
        {
            Note = await noteService.GetAsync(noteId) ?? new Note { SectorId = sectorId, Type = TypeNote.Sketch };
            IsNew = false;
            PageTitle = string.IsNullOrEmpty(Note.Title) ? AppResources.GetString("SketchDetail_DefaultTitle") : Note.Title;

            IsViewMode = true;
            IsEditMode = false;

            // Content that is not base64 (a text note opened here) threw from a load nobody awaited: no image instead
            if (TryDecodeImage(Note.Content) is { } image)
                CurrentImage = ImageSource.FromStream(() => new MemoryStream(image.Array!, image.Offset, image.Count, writable: false));
        }
    }

    private static ArraySegment<byte>? TryDecodeImage(string? content)
    {
        if (string.IsNullOrEmpty(content))
            return null;

        var buffer = new byte[content.Length * 3 / 4];
        // Not a conditional expression: its null would become an empty segment, through the conversion from an array
        if (!Convert.TryFromBase64String(content, buffer, out var written))
            return null;

        return new ArraySegment<byte>(buffer, 0, written);
    }

    [RelayCommand]
    private void Edit()
    {
        IsViewMode = false;
        IsEditMode = true;
    }

    public async Task SaveAsync(Stream? imageStream, bool clearImage = false)
    {
        if (imageStream is not null)
        {
            using var mem = new MemoryStream();
            await imageStream.CopyToAsync(mem);
            Note.Content = Convert.ToBase64String(mem.GetBuffer().AsSpan(0, (int)mem.Length));
        }
        else if (clearImage)
        {
            Note.Content = string.Empty;
        }

        Note.Type = TypeNote.Sketch;
        PageTitle = string.IsNullOrEmpty(Note.Title) ? AppResources.GetString("SketchDetail_DefaultTitle") : Note.Title;

        if (IsNew)
            await noteService.InsertAsync(Note);
        else
            await noteService.UpdateAsync(Note);

        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task TakePhotoAsBackgroundAsync()
    {
        try
        {
            var photo = await MediaPicker.CapturePhotoAsync();
            await LoadPhotoAsBackgroundAsync(photo);
        }
        catch (Exception)
        {
            await Dialogs.AlertAsync(AppResources.GetString("Common_Error"), AppResources.GetString("SketchDetail_CameraErrorMessage"), AppResources.GetString("Common_Ok"));
        }
    }

    [RelayCommand]
    private async Task PickPhotoAsBackgroundAsync()
    {
        try
        {
            var photos = await MediaPicker.PickPhotosAsync();
            await LoadPhotoAsBackgroundAsync(photos.FirstOrDefault());
        }
        catch (Exception)
        {
            await Dialogs.AlertAsync(AppResources.GetString("Common_Error"), AppResources.GetString("SketchDetail_GalleryErrorMessage"), AppResources.GetString("Common_Ok"));
        }
    }

    private async Task LoadPhotoAsBackgroundAsync(FileResult? photo)
    {
        if (photo is null) return;
        using var stream = await photo.OpenReadAsync();
        using var mem = new MemoryStream();
        await stream.CopyToAsync(mem);
        var bytes = mem.ToArray();
        CurrentImage = ImageSource.FromStream(() => new MemoryStream(bytes));
    }

    /// <summary>To another sector, at once: the drawing in progress stays on screen, unsaved as before.</summary>
    [RelayCommand]
    private async Task MoveAsync(CancellationToken stoppingToken)
    {
        if (!IsNew)
            await NoteMove.AskAsync(Note, sectorService, noteService, undoService, "Undo_VisualMovedFormat");
    }

    [RelayCommand]
    private async Task DeleteAsync(CancellationToken stoppingToken)
    {
        var deletion = await noteService.TakeAsync(Note.Id);
        await Shell.Current.GoToAsync("..");
        // Said over the list the visual left, with the way back
        await undoService.OfferAsync(AppResources.GetString("Undo_VisualDeleted"), deletion);
    }
}
