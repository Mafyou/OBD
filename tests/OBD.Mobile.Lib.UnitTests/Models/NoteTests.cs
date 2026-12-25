namespace OBD.Mobile.Lib.UnitTests.Models;

// Note.DisplayText now resolves its placeholder labels ("Croquis"/"Photo") through AppResources,
// which falls back to CurrentUICulture. Pin the culture to French (the app's resx-neutral default)
// so these assertions stay deterministic regardless of the host machine's locale.
[Collection("AppResourcesCulture")]
public class NoteTests : IDisposable
{
    private readonly CultureInfo? _originalCulture = AppResources.Culture;

    public NoteTests() => AppResources.Culture = new CultureInfo("fr");

    public void Dispose() => AppResources.Culture = _originalCulture;

    [Theory]
    [InlineData("fr", "3 mars 2026")]
    [InlineData("en", "March 3, 2026")]
    public void CreatedOn_ShouldBeTheDayInTheLanguageOfTheApp(string language, string expected)
    {
        AppResources.Culture = new CultureInfo(language);

        new Note { CreatedAt = new DateTime(2026, 3, 3, 12, 0, 0, DateTimeKind.Local).ToUniversalTime() }.CreatedOn.ShouldBe(expected);
    }

    [Theory]
    [InlineData("", " ", "", true)]
    [InlineData("t", "", "", false)]
    [InlineData("", "c", "", false)]
    [InlineData("", "", "k", false)]
    public void IsBlank_ShouldBeTrue_WhenNothingWasWritten(string title, string content, string keywords, bool expected) =>
        new Note { Title = title, Content = content, Keywords = keywords }.IsBlank.ShouldBe(expected);

    [Fact]
    public void IsBlank_ShouldBeFalse_ForANoteThatOnlyHoldsAPhoto() =>
        new Note { Photo = "a.jpg" }.IsBlank.ShouldBeFalse();

    [Fact]
    public void Photo_ShouldBeEmpty_ForANoteWrittenBeforePhotosExisted() =>
        // What the database gives for a row written by a version without the column
        new Note { Photo = null! }.Photo.ShouldBeEmpty();

    [Theory]
    [InlineData("", "", "a.jpg", "📷 Photo")]
    [InlineData("", "Des mots", "a.jpg", "Des mots")]
    [InlineData("Un titre", "", "a.jpg", "Un titre")]
    [InlineData("", "", "", "")]
    public void DisplayText_ShouldNameANoteThatOnlyHoldsAPhoto(string title, string content, string photo, string expected) =>
        new Note { Title = title, Content = content, Photo = photo }.DisplayText.ShouldBe(expected);

    [Fact]
    public void VisualNames_ShouldTellApartTheVisualsOfTheSameName()
    {
        var day = new DateTime(2026, 3, 3, 14, 5, 0, DateTimeKind.Local).ToUniversalTime();

        var names = VisualNames.Of(
        [
            new Note { Id = 1, Type = TypeNote.Sketch, Title = "Plan", CreatedAt = day },
            new Note { Id = 2, Type = TypeNote.Sketch, Title = "Maquette", CreatedAt = day },
            new Note { Id = 3, Type = TypeNote.Sketch, Title = "Maquette", CreatedAt = day.AddDays(1) },
            new Note { Id = 4, Type = TypeNote.Sketch, Title = "Maquette", CreatedAt = day.AddDays(1) },
        ]);

        names[1].ShouldBe("✏ Plan");
        names[2].ShouldBe("✏ Maquette · 3 mars 2026 14:05");
        names[3].ShouldBe("✏ Maquette · 4 mars 2026 14:05 · 3");
        names[4].ShouldBe("✏ Maquette · 4 mars 2026 14:05 · 4");
    }

    [Fact]
    public void DisplayText_ShouldReturnSketchPlaceholder_WhenTypeIsSketchAndTitleIsEmpty()
    {
        var note = new Note
        {
            Type = TypeNote.Sketch,
            Title = string.Empty,
            Content = "Ignored"
        };

        note.DisplayText.ShouldBe("✏ Croquis");
    }

    [Fact]
    public void DisplayText_ShouldReturnSketchTitle_WhenTypeIsSketchAndTitleIsProvided()
    {
        var note = new Note
        {
            Type = TypeNote.Sketch,
            Title = "Architecture",
            Content = "Ignored"
        };

        note.DisplayText.ShouldBe("✏ Architecture");
    }

    [Fact]
    public void DisplayText_ShouldReturnContent_WhenTypeIsTextAndTitleIsEmpty()
    {
        var note = new Note
        {
            Type = TypeNote.Text,
            Title = string.Empty,
            Content = "Important note"
        };

        note.DisplayText.ShouldBe("Important note");
    }

    [Fact]
    public void DisplayText_ShouldReturnTitle_WhenTypeIsTextAndTitleIsProvided()
    {
        var note = new Note
        {
            Type = TypeNote.Text,
            Title = "Summary",
            Content = "Ignored"
        };

        note.DisplayText.ShouldBe("Summary");
    }

    [Fact]
    public void DisplayText_ShouldReturnPhotoPlaceholder_WhenTypeIsPhotoAndTitleIsEmpty()
    {
        var note = new Note
        {
            Type = TypeNote.Photo,
            Title = string.Empty,
            Content = "base64data"
        };

        note.DisplayText.ShouldBe("📷 Photo");
    }

    [Fact]
    public void DisplayText_ShouldReturnPhotoTitle_WhenTypeIsPhotoAndTitleIsProvided()
    {
        var note = new Note
        {
            Type = TypeNote.Photo,
            Title = "Reunion",
            Content = "base64data"
        };

        note.DisplayText.ShouldBe("📷 Reunion");
    }
}