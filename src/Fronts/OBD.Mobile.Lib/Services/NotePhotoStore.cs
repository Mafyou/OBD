namespace OBD.Mobile.Lib.Services;

public sealed class NotePhotoStore(string folder) : INotePhotoStore
{
    /// <summary>The folder of the photos, in the data of the app.</summary>
    public const string FolderName = "photos";

    public async Task<string> SaveAsync(Stream picture, CancellationToken stoppingToken)
    {
        using MemoryStream memory = new();
        await picture.CopyToAsync(memory, stoppingToken).ConfigureAwait(false);
        if (memory.Length is 0)
            throw new InvalidDataException("The picture is empty.");

        var bytes = memory.GetBuffer().AsMemory(0, (int)memory.Length);
        var name = $"{Guid.NewGuid():N}.{ExtensionOf(bytes.Span)}";
        Directory.CreateDirectory(folder);
        await File.WriteAllBytesAsync(PathOf(name), bytes, stoppingToken).ConfigureAwait(false);
        return name;
    }

    // The name alone: a name with folders in it cannot lead out of the photos
    public string PathOf(string name) => Path.Combine(folder, Path.GetFileName(name));

    public bool Exists(string name) => !string.IsNullOrEmpty(name) && File.Exists(PathOf(name));

    public Stream? OpenRead(string name) => Exists(name) ? File.OpenRead(PathOf(name)) : null;

    public void Delete(string name)
    {
        if (string.IsNullOrEmpty(name))
            return;

        try
        {
            File.Delete(PathOf(name));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Still held by the screen that shows it: the next launch sweeps it (INoteService.SweepPhotosAsync)
        }
    }

    public IReadOnlyList<string> Names() =>
        Directory.Exists(folder) ? [.. Directory.EnumerateFiles(folder).Select(file => Path.GetFileName(file))] : [];

    // What the picture is, read from its first bytes: the picker gives JPEG, a screenshot may be PNG
    private static string ExtensionOf(ReadOnlySpan<byte> picture) => picture switch
    {
        [0xFF, 0xD8, ..] => "jpg",
        [0x89, 0x50, 0x4E, 0x47, ..] => "png",
        _ => "img",
    };
}
