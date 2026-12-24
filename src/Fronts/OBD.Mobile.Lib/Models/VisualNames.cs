namespace OBD.Mobile.Lib.Models;

/// <summary>
/// The names of sketches and photos offered in one list, where each has to be told from the others.
/// </summary>
public static class VisualNames
{
    /// <summary>
    /// The name of each visual by its id: its title, with the day and time it was made when another one has the same,
    /// and its number too when even those are the same.
    /// </summary>
    public static IReadOnlyDictionary<int, string> Of(IReadOnlyList<Note> visuals)
    {
        var dated = visuals
            .GroupBy(visual => visual.DisplayText)
            .SelectMany(same => same.Select(visual => (visual.Id, Name: same.Count() is 1 ? same.Key : $"{same.Key} · {visual.CreatedAtText("Model_DateTimeFormat")}")));

        return dated
            .GroupBy(visual => visual.Name)
            .SelectMany(same => same.Select(visual => (visual.Id, Name: same.Count() is 1 ? same.Key : $"{same.Key} · {visual.Id}")))
            .ToDictionary(visual => visual.Id, visual => visual.Name);
    }
}