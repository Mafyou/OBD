namespace OBD.Mobile.Lib.Abstractions;

/// <summary>
/// The photos joined to the notes: each one a file of its own in the data of the app, on the phone and nowhere else.
/// A note keeps the name of its file (<see cref="Note.Photo"/>).
/// </summary>
public interface INotePhotoStore
{
    /// <summary>Keeps <paramref name="picture"/> as a new file; its name. An empty picture is refused.</summary>
    Task<string> SaveAsync(Stream picture, CancellationToken stoppingToken);

    /// <summary>Where the photo <paramref name="name"/> is on the phone.</summary>
    string PathOf(string name);

    /// <summary>False for no name, or a name whose file is gone.</summary>
    bool Exists(string name);

    /// <summary>The photo to read; null when it is gone.</summary>
    Stream? OpenRead(string name);

    /// <summary>Erases the file; nothing for no name, or a file already gone.</summary>
    void Delete(string name);

    /// <summary>The names of the files kept.</summary>
    IReadOnlyList<string> Names();
}
