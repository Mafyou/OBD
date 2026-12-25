namespace OBD.Mobile.Lib.Models;

/// <summary>
/// The sectors a note can move to: all but its own, each under a name that tells it from the others (two sectors may
/// have the same one).
/// </summary>
public sealed class MoveTargets
{
    /// <summary>How much of the name of a sector the toast of a move says.</summary>
    private const int ToastNameLength = 30;

    private readonly List<(Sector Sector, string Name)> _targets;

    private MoveTargets(List<(Sector Sector, string Name)> targets) => _targets = targets;

    public static MoveTargets Of(IReadOnlyList<Sector> sectors, int currentSectorId)
    {
        List<Sector> others = [.. sectors.Where(sector => sector.Id != currentSectorId)];
        var twice = others.GroupBy(sector => sector.Name).Where(same => same.Count() > 1).Select(same => same.Key).ToHashSet();
        return new([.. others.Select(sector => (sector, twice.Contains(sector.Name) ? $"{sector.Name} · {sector.Id}" : sector.Name))]);
    }

    public bool IsEmpty => _targets.Count is 0;

    /// <summary>The names to choose among, in the order of the sectors.</summary>
    public IReadOnlyList<string> Names => [.. _targets.Select(target => target.Name)];

    /// <summary>The sector chosen by its name; null for anything else (« Annuler », a popup dismissed).</summary>
    public Sector? Named(string? name) => _targets.FirstOrDefault(target => target.Name == name).Sector;

    /// <summary>The name of a sector as a toast says it: on one line, cut when it is long.</summary>
    public static string ToastName(Sector sector)
    {
        var line = sector.Name.ReplaceLineEndings(" ").Trim();
        return line.Length > ToastNameLength ? $"{line[..ToastNameLength].TrimEnd()}…" : line;
    }
}
