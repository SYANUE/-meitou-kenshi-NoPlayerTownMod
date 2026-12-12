using Meitou.Modding;

namespace NoPlayerTown;

/// <summary>
/// The mod's entry: reads every BUILDING record, registers the settings rows, then installs the two filters.
/// </summary>
public sealed class ModEntry : IMod
{
    /// <summary>
    /// Runs once per session, after the data load and before the first world.
    /// </summary>
    public void Initialize(ModContext context)
    {
        Log.Init(context.Log);

        // Translations first: the settings page looks the labels up in the mod's catalogues.
        if (!context.AddTranslations("noplayertown"))
            Log.Info("locale: no catalogue for this language, the labels stay English");

        var index = TownFlagIndex.Build(context.Data);
        TownFlagIndex.Current = index;

        var settings = new TownFlagSettings();
        context.AddSettings(settings);

        // The page has just written the saved values onto the object; apply them once for a fresh install, too.
        settings.Publish();

        FilterPatches.Install(context);

        Log.Info($"ready: {index.All.Count} building records, {index.WithTownCount} with '{TownFlagIndex.Field}' = true, "
                 + $"switch {(FilterState.Enabled ? "on" : "off")}, {FilterState.ExcludedCount} excluded");
    }
}
