namespace NoPlayerTown;

/// <summary>
/// The "write the building report to the log" button: what the filter changes, what the black list keeps and how many records there are.
/// Log only, never a file, so the mod leaves nothing behind.
/// </summary>
public static class Report
{
    /// <summary>
    /// How many building ids one line lists before it says how many more there are.
    /// </summary>
    const int PerLine = 12;

    /// <summary>
    /// Writes the report; called on the interface thread from the settings button.
    /// </summary>
    public static void Write()
    {
        if (TownFlagIndex.Current is not { } index)
        {
            Log.Info("report: the building list is not ready");
            return;
        }

        var excluded = index.Match(FilterState.ExcludedNames).ToList();
        var originally = index.All.Where(building => building.Original).ToList();

        Log.Info($"report: switch {(FilterState.Enabled ? "on" : "off")}, {index.All.Count} building records, "
                 + $"{index.WithTownCount} with '{TownFlagIndex.Field}' = true");
        Log.Info($"report: excluded names ({FilterState.ExcludedNames.Count}): {Join(FilterState.ExcludedNames)}");
        Log.Info($"report: excluded buildings ({excluded.Count}): {Describe(excluded)}");
        Log.Info($"report: filtered now ({originally.Count - excluded.Count}), originally true ({originally.Count}): {Describe(originally)}");
    }

    /// <summary>
    /// The names of <paramref name="buildings"/> as <c>id 'name'</c>, at most <see cref="PerLine"/> of them.
    /// </summary>
    static string Describe(IReadOnlyList<BuildingInfo> buildings)
    {
        if (buildings.Count == 0) return "none";

        var shown = buildings.Take(PerLine).Select(building => $"{building.Id} '{building.Name}'");
        var more = buildings.Count > PerLine ? $" ... and {buildings.Count - PerLine} more" : "";
        return string.Join(" | ", shown) + more;
    }

    /// <summary>
    /// <paramref name="names"/> in one line, quoted, or "none".
    /// </summary>
    static string Join(IReadOnlyList<string> names) => names.Count == 0 ? "none" : string.Join(" | ", names.Select(name => $"\"{name}\""));
}
