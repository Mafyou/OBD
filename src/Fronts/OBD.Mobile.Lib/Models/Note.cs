namespace OBD.Mobile.Lib.Models;

public enum TypeNote { Text, Sketch, Photo }

public class Note
{
    [PrimaryKey, AutoIncrement] public int Id { get; set; }
    public int SectorId { get; set; }
    public TypeNote Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Keywords { get; set; } = string.Empty;
    public bool IsSensitive { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// The name of the file of the photo joined to the note, among the photos of the app (<see cref="INotePhotoStore"/>);
    /// empty without a photo. A note written before photos existed has none in the database: empty as well.
    /// </summary>
    public string Photo { get; set => field = value ?? string.Empty; } = string.Empty;

    /// <summary>Nothing was written in it: not worth keeping.</summary>
    [Ignore]
    public bool IsBlank =>
        string.IsNullOrWhiteSpace(Title) && string.IsNullOrWhiteSpace(Content) && string.IsNullOrWhiteSpace(Keywords) && Photo.Length is 0;

    /// <summary>The day it was written, in the time of the phone and the language of the app: « 3 mars 2026 ».</summary>
    [Ignore]
    public string CreatedOn => CreatedAtText("Model_DateFormat");

    /// <summary>The same with the time: « 3 mars 2026 14:05 ».</summary>
    internal string CreatedAtText(string format) =>
        CreatedAt.ToLocalTime().ToString(AppResources.GetString(format), AppResources.Culture ?? CultureInfo.CurrentUICulture);

    [Ignore]
    public string DisplayText => Type switch
    {
        TypeNote.Sketch => string.IsNullOrEmpty(Title) ? $"✏ {AppResources.GetString("Model_SketchLabel")}" : $"✏ {Title}",
        TypeNote.Photo => string.IsNullOrEmpty(Title) ? $"📷 {AppResources.GetString("Model_PhotoLabel")}" : $"📷 {Title}",
        _ when !string.IsNullOrEmpty(Title) => Title,
        // A photo without a word: named as one in the lists, rather than an empty line
        _ when string.IsNullOrWhiteSpace(Content) && Photo.Length > 0 => $"📷 {AppResources.GetString("Model_PhotoLabel")}",
        _ => Content,
    };
}
