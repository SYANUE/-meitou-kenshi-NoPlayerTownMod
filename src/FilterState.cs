using System.Collections.Concurrent;
using Meitou.Data.Gameplay.Construction;

namespace NoPlayerTown;

/// <summary>
/// The live state of the filter: the player's switch, the excluded names resolved to building ids, and one memoised copy of each filtered
/// building so the hot paths allocate nothing after their first call. Written on the interface thread when a setting changes; read from the
/// simulation and the host threads.
/// </summary>
public static class FilterState
{
    /// <summary>
    /// A filtered copy of a building's build data and the setting generation that made it.
    /// </summary>
    readonly record struct Cached(int Generation, BuildingBuildData Data);

    /// <summary>
    /// One filtered copy per building id, each valid only for the generation it was made in.
    /// </summary>
    static readonly ConcurrentDictionary<string, Cached> s_cache = new(StringComparer.Ordinal);

    /// <summary>
    /// The ids whose building keeps its original value (black list), replaced whole on every change.
    /// </summary>
    static HashSet<string> s_excludedIds = new(StringComparer.Ordinal);

    /// <summary>
    /// The names as the player typed them, split on separators.
    /// </summary>
    static string[] s_excludedNames = [];

    /// <summary>
    /// Whether the filter is on; read on every tick.
    /// </summary>
    static volatile bool s_enabled = true;

    /// <summary>
    /// Bumped whenever the switch or the black list changes, so memoised copies are made again.
    /// </summary>
    static int s_generation;

    /// <summary>
    /// Whether the player asked for one log line per building the placement rules check (the "Log placement checks" row), for finding
    /// which record a name in the black list should have caught.
    /// </summary>
    public static bool LogPlacements { get; set; }

    /// <summary>
    /// Whether the player's switch is on.
    /// </summary>
    public static bool Enabled => s_enabled;

    /// <summary>
    /// The excluded names as entered, for the report.
    /// </summary>
    public static IReadOnlyList<string> ExcludedNames => s_excludedNames;

    /// <summary>
    /// How many buildings the black list matches right now.
    /// </summary>
    public static int ExcludedCount => Volatile.Read(ref s_excludedIds).Count;

    /// <summary>
    /// Takes the player's values: rebuilds the excluded ids and invalidates the memoised copies.
    /// </summary>
    public static void Apply(bool enabled, IReadOnlyList<string> names)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var matched = new List<BuildingInfo>();
        if (TownFlagIndex.Current is { } index)
            foreach (var building in index.Match(names))
                if (ids.Add(building.Id))
                    matched.Add(building);

        s_excludedNames = [.. names];
        Volatile.Write(ref s_excludedIds, ids);
        Interlocked.Increment(ref s_generation);
        s_enabled = enabled;

        var signature = $"{(enabled ? "on" : "off")}|{string.Join('\u0001', names)}|{matched.Count}";
        if (signature == s_loggedSignature) return;

        s_loggedSignature = signature;
        Log.Info($"settings: switch {(enabled ? "on" : "off")}, {names.Count} name(s) typed, "
                 + $"{matched.Count} building(s) excluded{Describe(matched)}");
    }

    /// <summary>
    /// The last values logged, so the startup pass (the page fills the saved values, then the mod applies them again) writes one line.
    /// </summary>
    static string s_loggedSignature = "";

    /// <summary>
    /// Up to four of <paramref name="matched"/> as <c>id 'name'</c>, for the settings log line.
    /// </summary>
    static string Describe(IReadOnlyList<BuildingInfo> matched)
    {
        if (matched.Count == 0) return "";

        var shown = matched.Take(4).Select(building => $"{building.Id} '{building.Name}'");
        var more = matched.Count > 4 ? $" and {matched.Count - 4} more" : "";
        return ": " + string.Join(" | ", shown) + more;
    }

    /// <summary>
    /// <paramref name="data"/> as the filter wants it read: a copy with <c>creates player town</c> false, unless the building is null, the
    /// switch is off, the record never had it, or its name is on the black list. The same value is handed out again for a building until a
    /// setting changes.
    /// </summary>
    public static BuildingBuildData? Filter(BuildingBuildData? data)
    {
        if (data is null || !s_enabled || !data.CreatesPlayerTown) return data;
        if (Volatile.Read(ref s_excludedIds).Contains(data.Id)) return data;

        int generation = Volatile.Read(ref s_generation);
        var cache = s_cache;
        if (cache.TryGetValue(data.Id, out var cached) && cached.Generation == generation) return cached.Data;

        var filtered = data with { CreatesPlayerTown = false };
        cache[data.Id] = new Cached(generation, filtered);
        return filtered;
    }
}

/// <summary>
/// Splits the black list text box into names: <c>;</c>, <c>,</c>, <c>|</c> and their full-width forms <c>；</c>, <c>，</c>, <c>｜</c> separate,
/// spaces are kept (building names have them).
/// </summary>
public static class NameList
{
    /// <summary>
    /// What separates two names in the text box: the ASCII and the Chinese full-width forms of the comma, the semicolon and the bar.
    /// </summary>
    static readonly char[] Separators = [';', ',', '|', '；', '，', '｜'];

    /// <summary>
    /// The names in <paramref name="text"/>, trimmed, empties dropped, duplicates (ignoring case) kept once.
    /// </summary>
    public static IReadOnlyList<string> Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];

        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in text.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
        {
            var name = part.Trim();
            if (name.Length > 0 && seen.Add(name)) names.Add(name);
        }

        return names;
    }
}
