using Meitou.Data;
using Meitou.Data.Fcs;

namespace NoPlayerTown;

/// <summary>
/// One BUILDING record as it stood before the filter touched anything: its id, the name shown in the player's language, the record's own
/// (untranslated) name, and the original value of <c>creates player town</c>.
/// </summary>
public sealed record BuildingInfo(string Id, string Name, string BaseName, bool Original)
{
    /// <summary>
    /// The three names as <see cref="TextKey"/> folds them, joined so one substring test covers all of them.
    /// </summary>
    public string SearchKey { get; init; } = "";
}

/// <summary>
/// The form names and black list entries are compared in: full-width letters, digits and punctuation folded to ASCII, ideographic spaces to
/// spaces, runs of spaces collapsed, ends trimmed. So <c>Ｉｒｏｎ　Ｒｅｆｉｎｅｒｙ</c> finds <c>Iron Refinery</c>.
/// </summary>
public static class TextKey
{
    /// <summary>
    /// <paramref name="text"/> in the comparison form.
    /// </summary>
    public static string Of(string text)
    {
        if (text.Length == 0) return "";

        var builder = new System.Text.StringBuilder(text.Length);
        bool space = false;
        foreach (var raw in text)
        {
            var ch = raw switch
            {
                '\u3000' => ' ',
                >= '\uFF01' and <= '\uFF5E' => (char)(raw - 0xFEE0),
                _ => raw,
            };

            if (ch == ' ')
            {
                space = builder.Length > 0;
                continue;
            }

            if (space)
            {
                builder.Append(' ');
                space = false;
            }

            builder.Append(ch);
        }

        return builder.ToString();
    }
}

/// <summary>
/// Every BUILDING record of the merged game data, read once at startup (<see cref="Build"/>). The records are never written: this is only the
/// "original values" record and the name lookup the black list matches against.
/// </summary>
public sealed class TownFlagIndex
{
    /// <summary>
    /// The FCS field that makes a building create a player town; the same key <c>BuildingBuildData</c> reads.
    /// </summary>
    public const string Field = "creates player town";

    /// <summary>
    /// The index of the running session, set in <see cref="ModEntry.Initialize"/>.
    /// </summary>
    public static TownFlagIndex? Current { get; set; }

    /// <summary>
    /// Every BUILDING record, in the game's record order.
    /// </summary>
    public IReadOnlyList<BuildingInfo> All { get; }

    /// <summary>
    /// How many buildings originally had <c>creates player town</c> set.
    /// </summary>
    public int WithTownCount { get; }

    /// <summary>
    /// Builds the index over <paramref name="data"/>, reading the field from each record.
    /// </summary>
    public static TownFlagIndex Build(GameDatabase data)
    {
        var all = new List<BuildingInfo>();
        foreach (var record in data.OfType(FcsRecordType.Building))
        {
            all.Add(new BuildingInfo(record.StringId, record.Name, record.BaseName, record.GetBool(Field))
            {
                SearchKey = $"{TextKey.Of(record.Name)}\u0001{TextKey.Of(record.BaseName)}\u0001{TextKey.Of(record.StringId)}",
            });
        }

        return new TownFlagIndex(all);
    }

    TownFlagIndex(List<BuildingInfo> all)
    {
        All = all;
        WithTownCount = all.Count(building => building.Original);
    }

    /// <summary>
    /// The buildings a name in <paramref name="names"/> matches: the shown name, the record's own name or its id, by substring, ignoring case
    /// and the width of letters, digits and punctuation (<see cref="TextKey"/>).
    /// </summary>
    public IEnumerable<BuildingInfo> Match(IReadOnlyList<string> names)
    {
        if (names.Count == 0) yield break;

        foreach (var building in All)
        {
            foreach (var name in names)
            {
                var needle = TextKey.Of(name);
                if (needle.Length > 0 && building.SearchKey.Contains(needle, StringComparison.OrdinalIgnoreCase))
                {
                    yield return building;
                    break;
                }
            }
        }
    }
}
