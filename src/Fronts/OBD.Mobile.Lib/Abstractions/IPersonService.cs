namespace OBD.Mobile.Lib.Abstractions;

public interface IPersonService
{
    Task<IReadOnlyList<Person>> GetAllAsync();
    Task<Person?> GetAsync(int id);
    Task<IReadOnlyList<Person>> SearchAsync(string query);
    Task<int> InsertAsync(Person person);
    Task<int> UpdateAsync(Person person);
    Task<int> DeleteAsync(Person person);

    /// <summary>
    /// Deletes the person and gives the way back: taken back, the person is as before, under the same id, and the
    /// manager of the work habits again when they were it. Null when there is no such person.
    /// </summary>
    Task<UndoableChange?> TakeAsync(Person person);
}