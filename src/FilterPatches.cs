using System.Reflection;
using HarmonyLib;
using Meitou.Data.Gameplay.Construction;
using Meitou.Modding;
using Meitou.Simulation.Construction;

namespace NoPlayerTown;

/// <summary>
/// The three places that read <c>creates player town</c>, each patched where the decision is made: the switch and the black list then take
/// effect on the very next placement, and nothing cached or stored has to be refreshed or restored.
/// </summary>
public static class FilterPatches
{
    /// <summary>
    /// Whether the placement rule's town block is filtered.
    /// </summary>
    public static bool TownBlockPatched { get; private set; }

    /// <summary>
    /// Whether the ruined/ownerless building rule is filtered.
    /// </summary>
    public static bool MayBuildInPatched { get; private set; }

    /// <summary>
    /// Whether the outpost creation is filtered.
    /// </summary>
    public static bool TownForPatched { get; private set; }

    /// <summary>
    /// Set on the first placement the town block treated as not creating a town, to prove the prefix runs.
    /// </summary>
    static int s_townBlockProbe;

    /// <summary>
    /// The buildings already written by <see cref="Note"/>, so a ghost re-checked every frame writes one line.
    /// </summary>
    static readonly HashSet<string> s_placementLogged = new(StringComparer.Ordinal);    /// <summary>
    /// The same for the ruined building rule.
    /// </summary>
    static int s_mayBuildInProbe;

    /// <summary>
    /// The same for the outpost creation.
    /// </summary>
    static int s_townForProbe;

    /// <summary>
    /// Installs the prefixes, each on its own so one missing target cannot take the others down.
    /// </summary>
    public static void Install(ModContext context)
    {
        TownBlockPatched = TryPatch(context, FindTownBlock(), nameof(TownBlockPrefix), "PlacementRules.TownBlock");
        MayBuildInPatched = TryPatch(context, FindMayBuildIn(), nameof(MayBuildInPrefix), "PlacementRules.MayBuildIn");
        TownForPatched = TryPatch(context, FindTownFor(), nameof(TownForPrefix), "ConstructionSystem.TownFor");

        if (!TownBlockPatched && !TownForPatched)
            Log.Info("inactive: neither placement hook could be installed; the switch does nothing this session");
    }

    /// <summary>
    /// <c>PlacementRules.TownBlock(BuildingBuildData, …)</c>, the rule that keeps a town-making building away from towns.
    /// </summary>
    static MethodInfo? FindTownBlock() => FirstBuildingArgument(nameof(PlacementRules.TownBlock), typeof(PlacementRules));

    /// <summary>
    /// <c>PlacementRules.MayBuildIn(BuildingBuildData, …)</c>, the rule that lets a non-town-making building stand in ruins.
    /// </summary>
    static MethodInfo? FindMayBuildIn() => FirstBuildingArgument(nameof(PlacementRules.MayBuildIn), typeof(PlacementRules));

    /// <summary>
    /// <c>ConstructionSystem.TownFor(World, BuildSite, BuildingBuildData, Vector3)</c>, the method that makes an outpost: private, and
    /// found by name and its third parameter's type rather than by signature so a moved overload cannot be patched wrongly.
    /// </summary>
    static MethodInfo? FindTownFor()
    {
        foreach (var method in typeof(ConstructionSystem).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
        {
            if (method.Name != "TownFor") continue;

            var parameters = method.GetParameters();
            if (parameters.Length == 4 && parameters[2].ParameterType == typeof(BuildingBuildData)) return method;
        }

        return null;
    }

    /// <summary>
    /// A static method of <paramref name="type"/> named <paramref name="name"/> whose first parameter is the building's build data.
    /// </summary>
    static MethodInfo? FirstBuildingArgument(string name, Type type)
    {
        var method = type.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        return method is not null && method.GetParameters() is [var first, ..] && first.ParameterType == typeof(BuildingBuildData)
            ? method
            : null;
    }

    /// <summary>
    /// Patches <paramref name="target"/> with this class's <paramref name="prefixName"/>, last in Harmony's order so the mod sees every other
    /// mod's value first.
    /// </summary>
    static bool TryPatch(ModContext context, MethodInfo? target, string prefixName, string label)
    {
        if (target is null)
        {
            Log.Info($"patch unavailable: {label}");
            return false;
        }

        try
        {
            var prefix = new HarmonyMethod(typeof(FilterPatches).GetMethod(prefixName, BindingFlags.Static | BindingFlags.NonPublic))
            {
                priority = Priority.Last,
            };
            context.Harmony.Patch(target, prefix: prefix);
            Log.Info($"patched {label}");
            return true;
        }
        catch (Exception error)
        {
            Log.Info($"patch failed: {label} ({error.GetType().Name}: {error.Message})");
            return false;
        }
    }

    /// <summary>
    /// Replaces <paramref name="data"/> with the filtered copy when the switch is on and the building is not on the black list. The caller's
    /// own copy is not touched: only the call that is being made sees the change.
    /// </summary>
    static bool Swap(ref BuildingBuildData data)
    {
        var filtered = FilterState.Filter(data);
        if (filtered is null || ReferenceEquals(filtered, data)) return false;

        data = filtered;
        return true;
    }

    /// <summary>
    /// One line per building and hook when the player turned "Log placement checks" on: which record the rules were asked about, whether
    /// it had the flag, and whether the filter changed it.
    /// </summary>
    static void Note(string hook, BuildingBuildData data, bool creates, bool filtered)
    {
        if (!FilterState.LogPlacements || !s_placementLogged.Add(hook + "|" + data.Id)) return;

        Log.Info($"placement {hook}: '{data.Id}' '{data.Name}' creates={creates} -> as-no-town-maker={filtered}");
    }

    /// <summary>
    /// The placement rule keeps a town-making building 2.5 town radii away; a filtered one is kept only out of the town's own ground.
    /// </summary>
    static void TownBlockPrefix(ref BuildingBuildData __0)
    {
        bool creates = __0.CreatesPlayerTown;
        bool changed = Swap(ref __0);
        Note("TownBlock", __0, creates, changed);
        if (!changed) return;

        if (Interlocked.Exchange(ref s_townBlockProbe, 1) == 0)
            Log.Info($"probe: TownBlock reads '{__0.Id}' as no town maker");
    }

    /// <summary>
    /// A filtered building may stand in a ruin or an ownerless level building, as any building that does not make a town may.
    /// </summary>
    static void MayBuildInPrefix(ref BuildingBuildData __0)
    {
        bool creates = __0.CreatesPlayerTown;
        bool changed = Swap(ref __0);
        Note("MayBuildIn", __0, creates, changed);
        if (!changed) return;

        if (Interlocked.Exchange(ref s_mayBuildInProbe, 1) == 0)
            Log.Info($"probe: MayBuildIn reads '{__0.Id}' as no town maker");
    }

    /// <summary>
    /// The third parameter is the building's build data; the rest of the method (parent, existing town, the join ranges) runs unchanged.
    /// </summary>
    static void TownForPrefix(ref BuildingBuildData __2)
    {
        bool creates = __2.CreatesPlayerTown;
        bool changed = Swap(ref __2);
        Note("TownFor", __2, creates, changed);
        if (!changed) return;

        if (Interlocked.Exchange(ref s_townForProbe, 1) == 0)
            Log.Info($"probe: TownFor reads '{__2.Id}' as no town maker");
    }
}
