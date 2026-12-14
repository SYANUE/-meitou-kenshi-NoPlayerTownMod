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

        var townFor = FindTownFor(out int buildingArgument);
        TownForPatched = buildingArgument >= 0
            && TryPatch(context, townFor, "TownForPrefix" + buildingArgument,
                $"ConstructionSystem.TownFor (building argument #{buildingArgument})");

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
    /// <c>ConstructionSystem.TownFor(…)</c>, the method that makes an outpost: private, and found by name and the building parameter's position
    /// rather than by signature, so a moved overload cannot be patched wrongly. 0.27.x had
    /// <c>TownFor(World, BuildSite, BuildingBuildData, Vector3)</c>; 0.28.0 added the faction and seat
    /// (<c>TownFor(World, BuildSite, BuildingBuildData, Vector3, int, PlayerSeat)</c>), so the position is read instead of assumed.
    /// </summary>
    static MethodInfo? FindTownFor(out int buildingArgument)
    {
        buildingArgument = -1;
        foreach (var method in typeof(ConstructionSystem).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
        {
            if (method.Name != "TownFor") continue;

            var parameters = method.GetParameters();
            for (int index = 0; index < parameters.Length; index++)
            {
                if (parameters[index].ParameterType != typeof(BuildingBuildData)) continue;

                // The prefix has one parameter per position it may stand at; a deeper one is left unpatched with its signature in the log.
                if (index < 6)
                {
                    buildingArgument = index;
                    return method;
                }

                Log.Info($"ConstructionSystem.TownFor: the building is argument #{index}, past the supported #{5} ({method})");
                return null;
            }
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
    /// The building's build data is one of the method's parameters; which one moved between game versions, so one prefix stands at each position
    /// (<c>__0</c> for the first, as Harmony names them) and <see cref="Install"/> picks the one matching <see cref="FindTownFor"/>'s answer.
    /// </summary>
    static void TownForPrefix0(ref BuildingBuildData __0) => TownForSwap(ref __0);

    /// <summary>
    /// See <see cref="TownForPrefix0"/>; the building is the method's second parameter.
    /// </summary>
    static void TownForPrefix1(ref BuildingBuildData __1) => TownForSwap(ref __1);

    /// <summary>
    /// See <see cref="TownForPrefix0"/>; the building is the method's third parameter.
    /// </summary>
    static void TownForPrefix2(ref BuildingBuildData __2) => TownForSwap(ref __2);

    /// <summary>
    /// See <see cref="TownForPrefix0"/>; the building is the method's fourth parameter.
    /// </summary>
    static void TownForPrefix3(ref BuildingBuildData __3) => TownForSwap(ref __3);

    /// <summary>
    /// See <see cref="TownForPrefix0"/>; the building is the method's fifth parameter.
    /// </summary>
    static void TownForPrefix4(ref BuildingBuildData __4) => TownForSwap(ref __4);

    /// <summary>
    /// See <see cref="TownForPrefix0"/>; the building is the method's sixth parameter.
    /// </summary>
    static void TownForPrefix5(ref BuildingBuildData __5) => TownForSwap(ref __5);

    /// <summary>
    /// The shared body of the <c>TownFor</c> prefixes: the method runs the rest unchanged, and returns no town for a filtered building.
    /// </summary>
    static void TownForSwap(ref BuildingBuildData data)
    {
        bool creates = data.CreatesPlayerTown;
        bool changed = Swap(ref data);
        Note("TownFor", data, creates, changed);
        if (!changed) return;

        if (Interlocked.Exchange(ref s_townForProbe, 1) == 0)
            Log.Info($"probe: TownFor reads '{data.Id}' as no town maker");
    }
}
