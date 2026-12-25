namespace OBD.Mobile.Lib.Abstractions;

public interface ISectorService
{
    Task<IReadOnlyList<Sector>> GetAllAsync();
    Task<Sector?> GetAsync(int id);
    Task<IReadOnlyList<Sector>> SearchAsync(string query);
    Task<int> InsertAsync(Sector sector);
    Task<int> UpdateAsync(Sector sector);

    /// <summary>The notes and people that <see cref="DeleteAsync"/> deletes with the sector, for its confirmation.</summary>
    Task<SectorContents> GetContentsAsync(int sectorId);

    /// <summary>
    /// Deletes the sector with its notes (sensitive ones included, their photos with them), the hashtag links from or to them, and its people;
    /// the manager of the work habits is cleared when one of them was it. All of it, or none of it.
    /// </summary>
    Task<int> DeleteAsync(Sector sector);

    /// <summary>
    /// Deletes as <see cref="DeleteAsync"/> does and gives the way back: taken back, the sector, its notes, their links
    /// and its people are as before, under the same ids, and the manager of the work habits again when one of them was
    /// it. The photos of its notes stay on the phone until the way back is let go. Null when there is no such sector.
    /// </summary>
    Task<UndoableChange?> TakeAsync(Sector sector);
}
