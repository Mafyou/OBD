namespace OBD.Mobile.Lib.Services;

/// <summary>
/// The copy of a photo the camera or the picker of the phone hands to the app: a file among its temporary ones, which
/// nothing erases afterwards. Read, it is erased at once, so that a note deleted for good does not leave its photo
/// there; what a closed app left behind goes at the next launch (<see cref="Sweep"/>).
/// </summary>
public static class PickedPhotos
{
    /// <summary>The folder MAUI keeps its temporary files in, in the cache of the app, on Android.</summary>
    public const string EssentialsFolder = "2203693cc04e0be7f4f024d5f9499e13";

    /// <summary>
    /// The picture in memory, and its file erased when it is one of the app's temporary files
    /// (<paramref name="temporaryFolders"/>): never a photo of the phone itself.
    /// </summary>
    public static async Task<Stream> ReadAndEraseAsync(
        Func<Task<Stream>> open, string? path, IReadOnlyList<string> temporaryFolders, CancellationToken stoppingToken)
    {
        MemoryStream picture = new();
        await using (var file = await open().ConfigureAwait(false))
            await file.CopyToAsync(picture, stoppingToken).ConfigureAwait(false);

        picture.Position = 0;
        _ = Erase(path, temporaryFolders);
        return picture;
    }

    /// <summary>
    /// Erases <paramref name="path"/> when it is under one of <paramref name="temporaryFolders"/>, and the folder made
    /// for it alone; true when the file went.
    /// </summary>
    public static bool Erase(string? path, IReadOnlyList<string> temporaryFolders)
    {
        if (string.IsNullOrEmpty(path) || !Path.IsPathFullyQualified(path))
            return false;

        var file = Path.GetFullPath(path);
        if (!temporaryFolders.Any(folder => IsUnder(file, folder)) || !File.Exists(file))
            return false;

        try
        {
            File.Delete(file);

            // MAUI makes a folder for each file it hands over
            if (Path.GetDirectoryName(file) is { } parent
                && temporaryFolders.Any(folder => IsUnder(parent, folder))
                && !Directory.EnumerateFileSystemEntries(parent).Any())
            {
                Directory.Delete(parent);
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Still held: the next launch sweeps it
            return false;
        }
    }

    /// <summary>Empties <paramref name="folder"/>, at the launch of the app; how many files went.</summary>
    public static int Sweep(string folder)
    {
        if (!Directory.Exists(folder))
            return 0;

        var swept = 0;
        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).ToList())
            {
                File.Delete(file);
                swept++;
            }

            foreach (var emptied in Directory.EnumerateDirectories(folder).ToList())
                Directory.Delete(emptied, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // What is still held waits for the next launch
        }

        return swept;
    }

    private static bool IsUnder(string path, string folder)
    {
        if (string.IsNullOrEmpty(folder))
            return false;

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        return path.Length > root.Length + 1
            && path.StartsWith(root, StringComparison.Ordinal)
            && path[root.Length] == Path.DirectorySeparatorChar;
    }
}
