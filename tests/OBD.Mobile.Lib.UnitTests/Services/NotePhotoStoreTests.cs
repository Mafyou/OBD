namespace OBD.Mobile.Lib.UnitTests.Services;

public class NotePhotoStoreTests
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 4, 5];

    [Fact]
    public async Task SaveAsync_ShouldKeepThePictureAsAFileOfItsOwn()
    {
        var store = TestDatabaseHelper.CreatePhotoStore();

        var first = await store.SaveAsync(new MemoryStream(Jpeg), TestContext.Current.CancellationToken);
        var second = await store.SaveAsync(new MemoryStream(Jpeg), TestContext.Current.CancellationToken);

        second.ShouldNotBe(first);
        store.Exists(first).ShouldBeTrue();
        File.ReadAllBytes(store.PathOf(first)).ShouldBe(Jpeg);
        store.Names().ShouldBe([first, second], ignoreOrder: true);
    }

    [Fact]
    public async Task SaveAsync_ShouldNameThePictureAfterWhatItIs()
    {
        var store = TestDatabaseHelper.CreatePhotoStore();

        var jpeg = await store.SaveAsync(new MemoryStream(Jpeg), TestContext.Current.CancellationToken);
        var png = await store.SaveAsync(new MemoryStream(Png), TestContext.Current.CancellationToken);
        var other = await store.SaveAsync(new MemoryStream([1, 2, 3]), TestContext.Current.CancellationToken);

        Path.GetExtension(jpeg).ShouldBe(".jpg");
        Path.GetExtension(png).ShouldBe(".png");
        Path.GetExtension(other).ShouldBe(".img");
    }

    [Fact]
    public async Task SaveAsync_ShouldRefuseAnEmptyPicture_AndKeepNothing()
    {
        var store = TestDatabaseHelper.CreatePhotoStore();

        await Should.ThrowAsync<InvalidDataException>(() => store.SaveAsync(new MemoryStream(), TestContext.Current.CancellationToken));

        store.Names().ShouldBeEmpty();
    }

    [Fact]
    public async Task OpenRead_ShouldGiveThePicture_AndNothingOnceItIsGone()
    {
        var store = TestDatabaseHelper.CreatePhotoStore();
        var name = await store.SaveAsync(new MemoryStream(Png), TestContext.Current.CancellationToken);

        using (var picture = store.OpenRead(name).ShouldNotBeNull())
        using (MemoryStream copy = new())
        {
            await picture.CopyToAsync(copy, TestContext.Current.CancellationToken);
            copy.ToArray().ShouldBe(Png);
        }

        store.Delete(name);

        store.OpenRead(name).ShouldBeNull();
        store.Exists(name).ShouldBeFalse();
        store.Names().ShouldBeEmpty();
    }

    [Fact]
    public void Delete_ShouldDoNothing_ForNoNameOrAPhotoAlreadyGone()
    {
        var store = TestDatabaseHelper.CreatePhotoStore();

        Should.NotThrow(() => store.Delete(string.Empty));
        Should.NotThrow(() => store.Delete("gone.jpg"));

        store.Exists(string.Empty).ShouldBeFalse();
        store.OpenRead(string.Empty).ShouldBeNull();
        store.Names().ShouldBeEmpty();
    }

    [Fact]
    public void PathOf_ShouldStayAmongThePhotos_WhateverTheName()
    {
        var store = TestDatabaseHelper.CreatePhotoStore();

        var inside = store.PathOf("a.jpg");
        var outside = store.PathOf(Path.Combine("..", "..", "obd.db3"));

        Path.GetDirectoryName(outside).ShouldBe(Path.GetDirectoryName(inside));
        Path.GetFileName(outside).ShouldBe("obd.db3");
    }
}
