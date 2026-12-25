namespace OBD.Mobile.Lib.Services;

/// <summary>The files of the photos follow their notes: a note deleted for good takes its photo with it.</summary>
internal static class PhotoCleanup
{
    /// <summary>Erases, among <paramref name="names"/>, the photos no note holds any more.</summary>
    public static async Task EraseUnheldAsync(DatabaseContext db, INotePhotoStore photos, IEnumerable<string> names)
    {
        foreach (var name in names.Where(name => !string.IsNullOrEmpty(name)).Distinct())
        {
            if (await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Note WHERE Photo = ?", name).ConfigureAwait(false) is 0)
                photos.Delete(name);
        }
    }
}
