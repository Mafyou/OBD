namespace OBD.Mobile.Views;

/// <summary>
/// The photo the user joins to a note: taken now, or chosen among the photos of the phone. Chosen, it comes through
/// the photo picker of the system, which asks for no permission; taken, the camera is asked for at that moment. The
/// phone hands a copy of the photo among the temporary files of the app: it is erased as soon as it is read.
/// </summary>
public static class PhotoSource
{
    // Sharp enough to be read once zoomed, small enough for a notebook kept on the phone
    private const int LongSide = 2048;
    private const int Quality = 80;

    // Turned upright by the picker, and without where nor when it was taken: an export shares it
    private static MediaPickerOptions Options => new()
    {
        MaximumWidth = LongSide,
        MaximumHeight = LongSide,
        CompressionQuality = Quality,
        RotateImage = true,
        PreserveMetaData = false,
        SelectionLimit = 1,
    };

    /// <summary>A photo taken now; null when the user gave up.</summary>
    public static async Task<Stream?> TakeAsync()
    {
        await ForgetLeftoversAsync();
        return await ReadAsync(await MediaPicker.Default.CapturePhotoAsync(Options));
    }

    /// <summary>A photo chosen on the phone; null when the user gave up.</summary>
    public static async Task<Stream?> PickAsync()
    {
        await ForgetLeftoversAsync();
        return await ReadAsync((await MediaPicker.Default.PickPhotosAsync(Options))?.FirstOrDefault());
    }

    /// <summary>
    /// What Android keeps of a photo asked for by an app it closed meanwhile: the request stays « in progress », and
    /// every photo asked for afterwards is refused until it is let go. The note itself is found again by its draft
    /// (<see cref="NoteDraft"/>); the photo is asked for again. For the launch of the app, and before each photo.
    /// </summary>
    public static async Task ForgetLeftoversAsync()
    {
#if ANDROID
        try
        {
            foreach (var recovered in await MediaPicker.GetRecoveredMediaPickerResultsAsync())
                await MediaPicker.ClearRecoveredMediaPickerResultAsync(recovered.Id);

            // Nothing is asked for at this moment: the app is in front, the camera and the photos are not
            await MediaPicker.DiscardPendingMediaPickerOperationAsync();
        }
        catch (Exception)
        {
            // Best effort: the photo is then refused, and said so
        }
#else
        await Task.CompletedTask;
#endif
    }

    // The cache of the app on Android, its tmp folder on iOS: a photo of the phone itself is never in them
    private static async Task<Stream?> ReadAsync(FileResult? photo)
    {
        if (photo is null)
            return null;

        var picture = await PickedPhotos.ReadAndEraseAsync(
            photo.OpenReadAsync, photo.FullPath, [FileSystem.CacheDirectory, Path.GetTempPath()], CancellationToken.None);

        // Android also keeps the photo as it was before it was resized, beside the one it hands over
        _ = PickedPhotos.Sweep(Path.Combine(FileSystem.CacheDirectory, PickedPhotos.EssentialsFolder));
        return picture;
    }
}
