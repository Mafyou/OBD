namespace OBD.Mobile.Lib.Services;

public class PersonService(DatabaseContext db) : IPersonService
{
    // Sorted here and not by SQLite, which puts « Élodie » after « Zoé »
    public async Task<IReadOnlyList<Person>> GetAllAsync() => ByName(await db.GetAllAsync<Person>().ConfigureAwait(false));

    public Task<Person?> GetAsync(int id) => db.GetAsync<Person>(id);

    private static IReadOnlyList<Person> ByName(IReadOnlyList<Person> persons) =>
        [.. persons.OrderBy(person => person.Name, StringComparer.CurrentCultureIgnoreCase)];

    public async Task<IReadOnlyList<Person>> SearchAsync(string query)
    {
        var pattern = SqlLike.Contains(query);
        return ByName(await db.QueryAsync<Person>(
            $"SELECT * FROM Person WHERE Name LIKE ? {SqlLike.EscapeClause} OR Position LIKE ? {SqlLike.EscapeClause} OR Memo LIKE ? {SqlLike.EscapeClause}",
            pattern, pattern, pattern).ConfigureAwait(false));
    }

    public Task<int> InsertAsync(Person person) => db.InsertAsync(person);

    public Task<int> UpdateAsync(Person person) => db.UpdateAsync(person);

    public async Task<int> DeleteAsync(Person person)
    {
        if (await TakeAsync(person).ConfigureAwait(false) is not { } change)
            return 0;

        await change.ForgetAsync().ConfigureAwait(false);
        return 1;
    }

    // The work habits kept the id of a deleted manager, and the export pointed at someone no longer in it
    public async Task<UndoableChange?> TakeAsync(Person person)
    {
        Person? taken = null;
        var wasManager = false;
        await db.RunInTransactionAsync(conn =>
        {
            taken = conn.Find<Person>(person.Id);
            if (taken is null)
                return;

            wasManager = conn.Execute("UPDATE WorkHabits SET ManagerId = 0 WHERE ManagerId = ?", person.Id) > 0;
            conn.Delete(taken);
        });

        return taken is { } row ? new UndoableChange(() => PutBackAsync(row, wasManager)) : null;
    }

    private async Task<bool> PutBackAsync(Person person, bool wasManager)
    {
        var isBack = false;
        await db.RunInTransactionAsync(conn =>
        {
            isBack = RowRestore.PutBack(conn, person, person.Id);
            if (isBack && wasManager)
                RowRestore.PutBackManager(conn, person.Id);
        });
        return isBack;
    }
}
