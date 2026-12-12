using Meitou.Modding;

namespace NoPlayerTown;

/// <summary>
/// The mod's rows on the Settings screen's Mods page. Changing either value re-applies the filter at once.
/// </summary>
public sealed class TownFlagSettings
{
    /// <summary>
    /// The switch's value; starts on, so the mod does its job as soon as it is enabled.
    /// </summary>
    bool _enabled = true;

    /// <summary>
    /// The black list text as the player typed it.
    /// </summary>
    string _excluded = "";

    /// <summary>
    /// On: every building is read as not creating a player town. Off: the game's own values, unchanged.
    /// </summary>
    [Setting("No building makes a player town",
        Hint = "On: every building is read as if 'creates player town' were false. Off: the game's own values.")]
    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;

            _enabled = value;
            Publish();
        }
    }

    /// <summary>
    /// Buildings whose name matches this list keep their own value: the shown name, the record's name or its id, by substring, ignoring case.
    /// </summary>
    [Setting("Excluded building names (; separated)",
        Hint = "Matched names keep the game's value. Separate with ; , | or ，；｜; width and spacing are ignored.",
        MaxLength = 1024, VisibleWhen = nameof(Enabled))]
    public string Excluded
    {
        get => _excluded;
        set
        {
            var text = value ?? "";
            if (_excluded == text) return;

            _excluded = text;
            Publish();
        }
    }

    /// <summary>
    /// Writes one log line per building the placement rules check, with its record id, so a name that matches nothing can be traced.
    /// </summary>
    [Setting("Log placement checks", Hint = "One log line per building checked against the placement rules, with its record id.")]
    public bool LogPlacements
    {
        get => FilterState.LogPlacements;
        set => FilterState.LogPlacements = value;
    }

    /// <summary>
    /// Writes the building report (what the filter changes, what the black list keeps) to the game log.
    /// </summary>
    [Setting("Write the building report to the log", Button = "Write",
        Hint = "Lists what the filter changes and what the black list excludes.")]
    public Action WriteReport => Report.Write;

    /// <summary>
    /// Hands the current values to the filter; called after the game fills in the saved ones, too.
    /// </summary>
    public void Publish() => FilterState.Apply(_enabled, NameList.Parse(_excluded));
}
