namespace OBD.Mobile.Lib.Data;

/// <summary>
/// Puts deleted rows back as they were, under the id they had: what pointed at them (the sector of a note, the manager
/// of the work habits, a hashtag link) finds them again. The ids are AUTOINCREMENT, never given twice: the place of a
/// deleted row stays free.
/// </summary>
internal static class RowRestore
{
    /// <summary>False when a row already has this id: it is back already.</summary>
    public static bool PutBack<T>(SQLiteConnection connection, T row, int id) where T : notnull
    {
        if (Exists<T>(connection, id))
            return false;

        _ = connection.InsertOrReplace(row);
        return true;
    }

    /// <summary>
    /// The links come back between notes that are both still there: one deleted since would be pointed at. A word
    /// linked again meanwhile keeps its new link: the old one beside it gave two links for one word, and the old one
    /// won when the word was tapped.
    /// </summary>
    public static void PutBackLinks(SQLiteConnection connection, IEnumerable<NoteLink> links)
    {
        foreach (var link in links)
        {
            if (Exists<Note>(connection, link.NoteId) && Exists<Note>(connection, link.SketchId) && !IsLinked(connection, link.NoteId, link.Word))
                _ = PutBack(connection, link, link.Id);
        }
    }

    // Compared as the page compares the words of a note: NOCASE of SQLite does not fold accented letters
    private static bool IsLinked(SQLiteConnection connection, int noteId, string word) =>
        connection.QueryScalars<string>("SELECT Word FROM NoteLink WHERE NoteId = ?", noteId)
            .Any(linked => string.Equals(linked, word, StringComparison.OrdinalIgnoreCase));

    /// <summary>The manager of the work habits is <paramref name="personId"/> again, unless someone else was chosen since.</summary>
    public static void PutBackManager(SQLiteConnection connection, int personId) =>
        connection.Execute("UPDATE WorkHabits SET ManagerId = ? WHERE ManagerId = 0", personId);

    // Counted, not read: the row of a sketch carries its whole image
    private static bool Exists<T>(SQLiteConnection connection, int id) =>
        connection.ExecuteScalar<int>($"SELECT COUNT(*) FROM \"{connection.GetMapping<T>().TableName}\" WHERE Id = ?", id) > 0;
}
