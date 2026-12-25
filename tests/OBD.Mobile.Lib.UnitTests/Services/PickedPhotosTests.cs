namespace OBD.Mobile.Lib.UnitTests.Services;

public sealed class PickedPhotosTests : IDisposable
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

    // The cache of the app, and beside it the photos of the phone the app must never touch
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"obd-tests-picked-{Guid.NewGuid():N}");

    private string Cache => Path.Combine(_root, "cache");

    private string Gallery => Path.Combine(_root, "gallery");

    public PickedPhotosTests()
    {
        Directory.CreateDirectory(Cache);
        Directory.CreateDirectory(Gallery);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static string Write(string folder, string name)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name);
        File.WriteAllBytes(path, Jpeg);
        return path;
    }

    private static async Task<byte[]> BytesOfAsync(Stream picture)
    {
        using MemoryStream copy = new();
        await picture.CopyToAsync(copy, TestContext.Current.CancellationToken);
        return copy.ToArray();
    }

    [Fact]
    public async Task ReadAndEraseAsync_ShouldGiveThePicture_AndEraseTheCopyThePhoneHandedOver()
    {
        var handed = Write(Path.Combine(Cache, PickedPhotos.EssentialsFolder, "0f3a"), "photo.jpg");

        await using var picture = await PickedPhotos.ReadAndEraseAsync(
            () => Task.FromResult<Stream>(File.OpenRead(handed)), handed, [Cache], TestContext.Current.CancellationToken);

        (await BytesOfAsync(picture)).ShouldBe(Jpeg);
        File.Exists(handed).ShouldBeFalse();
        Directory.Exists(Path.GetDirectoryName(handed)).ShouldBeFalse();
        Directory.Exists(Path.Combine(Cache, PickedPhotos.EssentialsFolder)).ShouldBeTrue();
    }

    [Fact]
    public async Task ReadAndEraseAsync_ShouldNeverEraseAPhotoOfThePhoneItself()
    {
        var original = Write(Gallery, "IMG_0001.jpg");

        await using var picture = await PickedPhotos.ReadAndEraseAsync(
            () => Task.FromResult<Stream>(File.OpenRead(original)), original, [Cache], TestContext.Current.CancellationToken);

        (await BytesOfAsync(picture)).ShouldBe(Jpeg);
        File.Exists(original).ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("photo.jpg")]
    public async Task ReadAndEraseAsync_ShouldOnlyReadThePicture_WhenThePhoneGivesNoFile(string? path)
    {
        var bystander = Write(Cache, "photo.jpg");

        await using var picture = await PickedPhotos.ReadAndEraseAsync(
            () => Task.FromResult<Stream>(new MemoryStream(Jpeg)), path, [Cache], TestContext.Current.CancellationToken);

        (await BytesOfAsync(picture)).ShouldBe(Jpeg);
        File.Exists(bystander).ShouldBeTrue();
    }

    [Fact]
    public void Erase_ShouldLeaveTheOtherFilesOfTheCache_AndTheFolderItSharesWithThem()
    {
        var handed = Write(Cache, "photo.jpg");
        var export = Write(Cache, "obd-export.zip");

        var erased = PickedPhotos.Erase(handed, [Cache]);

        erased.ShouldBeTrue();
        File.Exists(handed).ShouldBeFalse();
        File.Exists(export).ShouldBeTrue();
        Directory.Exists(Cache).ShouldBeTrue();
    }

    [Fact]
    public void Erase_ShouldNotBeFooled_ByAFolderWhoseNameStartsLikeTheCache()
    {
        var neighbour = Write(Path.Combine(_root, "cache-of-another"), "photo.jpg");

        PickedPhotos.Erase(neighbour, [Cache]).ShouldBeFalse();
        PickedPhotos.Erase(Path.Combine(Cache, "..", "gallery", "x.jpg"), [Cache]).ShouldBeFalse();
        PickedPhotos.Erase(Path.Combine(Cache, "gone.jpg"), [Cache]).ShouldBeFalse();

        File.Exists(neighbour).ShouldBeTrue();
    }

    [Fact]
    public void Sweep_ShouldEmptyTheFolderOfTheCopiesLeftBehind_AndNothingElse()
    {
        var handedOver = Path.Combine(Cache, PickedPhotos.EssentialsFolder);
        _ = Write(Path.Combine(handedOver, "0f3a"), "photo.jpg");
        _ = Write(Path.Combine(handedOver, "77b1"), "photo.jpg");
        _ = Write(handedOver, "loose.jpg");
        var export = Write(Cache, "obd-export.zip");

        var swept = PickedPhotos.Sweep(handedOver);
        var sweptAgain = PickedPhotos.Sweep(handedOver);

        swept.ShouldBe(3);
        sweptAgain.ShouldBe(0);
        Directory.EnumerateFileSystemEntries(handedOver).ShouldBeEmpty();
        File.Exists(export).ShouldBeTrue();
    }

    [Fact]
    public void Sweep_ShouldDoNothing_WhenThePhoneNeverHandedAPhotoOver() =>
        PickedPhotos.Sweep(Path.Combine(Cache, PickedPhotos.EssentialsFolder)).ShouldBe(0);
}
