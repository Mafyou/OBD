namespace OBD.Mobile.Pages.Notes;

/// <summary>
/// The photo of a note on the whole screen (<see cref="ZoomImage"/>): two fingers zoom in on it, one moves it once
/// zoomed, a double tap zooms in or brings it back whole. It only shows the file of the phone it is given.
/// </summary>
public partial class PhotoPage : ContentPage, IQueryAttributable
{
    private readonly INotePhotoStore _photos;
    private bool _isShown;
    private bool _isLeaving;

    public PhotoPage(INotePhotoStore photos)
    {
        InitializeComponent();
        _photos = photos;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        // Shell applies the query again when the page comes back to the front: the photo stays as it was zoomed
        if (_isShown || !query.TryGetValue("photo", out var value) || $"{value}" is not { Length: > 0 } name || !_photos.Exists(name))
            return;

        _isShown = true;
        // As a stream, as in the note: shown as a file, a resized copy of it stayed in the image cache of the app
        Stage.Add(new ZoomImage(ImageSource.FromStream(() => _photos.OpenRead(name) ?? Stream.Null)));
        SemanticProperties.SetDescription(Stage, AppResources.GetString("NoteDetail_Photo"));
    }

    protected override bool OnBackButtonPressed()
    {
        _ = LeaveAsync();
        return true;
    }

    private void OnCloseClicked(object? sender, EventArgs e) => _ = LeaveAsync();

    private async Task LeaveAsync()
    {
        // Close tapped twice, or with the Back key: one page to leave
        if (_isLeaving)
            return;

        _isLeaving = true;
        await Shell.Current.GoToAsync("..");
    }
}
