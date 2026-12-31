using NMSE.Models;

namespace NMSE.Core;

/// <summary>A colour a group of base parts can have.</summary>
internal sealed record RepaintColour(int Index, string Name);

/// <summary>Parts of one base that share a set of colours.</summary>
internal sealed record RepaintGroup(
    string Id, IReadOnlyList<RepaintColour> Colours, IReadOnlyDictionary<int, int> Used)
{
    internal int Count => Used.Values.Sum();
}

/// <summary>
/// Recolours many base parts at once. The low byte of a part's <c>UserData</c> is its colour; the
/// bits above hold the finish and part state, and are never touched. Only colours seen on real
/// parts of the same kind are offered, and parts that are not known to take colour are left out.
/// </summary>
internal static class BaseRepaintLogic
{
    private const long ColourMask = 0xFF;

    // Colour names: No Man's Sky Base Builder, MIT, Copyright (c) 2019 Charlie Banks.
    private static readonly RepaintColour[] Legacy = Named(0,
        "White & Orange", "Black & Yellow", "Yellow & Blue", "Teal", "Blue & White", "Blue & Orange",
        "Purple & Blue", "Lilac & Purple", "Red & White", "Orange & Blue", "Yellow & White", "Green",
        "Blue & Red", "Purple & Yellow", "Grey & Black", "Grey & Red");

    private static readonly RepaintColour[] Corvette = Named(99,
        "Light Grey & Orange", "Green & Dark Olive", "Red & Light Grey", "Orange & Black", "White & Black",
        "Cobalt & Orange", "Blue & Light Grey", "Dark Brown & Light Brown", "Cream & Green",
        "Maroon & Sky Blue", "Purple & Yellow", "Grey & Dark Grey", "Turquoise & Teal",
        "Beige & Dark Orange", "Dark Grey & Blue", "Grey & Purple");

    // Published colour tables disagree with real bases here, so only values found on real parts
    // are listed, without a name.
    private static readonly RepaintColour[] Timber = Unnamed(42, 45, 47);
    private static readonly RepaintColour[] Alloy = Unnamed(34, 37);

    /// <summary>Parts found painted with the classic colours in published bases.</summary>
    private static readonly HashSet<string> LegacyParts = new((
        "BASE_BEAMSTONE BASE_BUBBLECLUS BASE_HOTPLANT02 BASE_SHELLWHITE BASE_TREE02 BASE_TREE03 " +
        "BASE_WEIRDCUBE BASE_WPLANT3 BLDWALLUNIT BOXEDSCREEN BUILDAMCRATE BUILDANTIMATTER BUILDBED " +
        "BUILDCANRACK BUILDCHAIR BUILDDECAL2 BUILDDOOR BUILDDOOR_WATER BUILDFLATPANEL BUILDGASHARVEST " +
        "BUILDHARVESTER BUILDHCABINET BUILDLABLAMP BUILDLADDER BUILDLANDINGPAD BUILDLCRATE BUILDLIGHTTABLE " +
        "BUILDLOCKER BUILDPAVING BUILDPAVINGTALL BUILDPAVING_BIG BUILDSAVE BUILDSIDEPANEL BUILDSIGNAL " +
        "BUILDSIMPLEDESK BUILDSOFA2 BUILDTABLE BUILDTABLE2 BUILDTABLE3 BUILDWORKTOP CONTAINER0 CONTAINER1 " +
        "CONTAINER2 CONTAINER3 CONTAINER4 CONTAINER5 CONTAINER6 CONTAINER7 CONTAINER8 CONTAINER9 COOKER " +
        "CORNERPOST CORRIDOR CRATELCYLINDER CUBEFRAME CUBEROOM CUBESHAPE CUBESOLID CUBEWINDOW CURVEPIPESHAPE " +
        "CYLINDERSHAPE C_FLOOR C_FLOOR_Q C_WALL C_WALLDIAGONAL C_WALL_H C_WALL_Q_H DOOR2 FLAG1 GLASSCORRIDOR " +
        "LIGHTBOX L_FLOOR_Q MAINROOM MAINROOMFRAME MOONPOOL M_FLOOR M_FLOOR_Q M_GFLOOR M_ROOF_C M_ROOF_M " +
        "M_TRIFLOOR M_WALL M_WALL_H M_WALL_Q M_WALL_Q_H M_WALL_WINDOW O2_HARVESTER OCTACABINET PANEL_GLASS " +
        "PIPESHAPE POWERLINE_HIDER PYRAMIDSHAPE ROBOTICARM ROOFMONITOR SMALLLIGHT SPHERESHAPE STATUE_ASTRO_B " +
        "STATUE_ATLAS_B STATUE_BLOB_B STATUE_WALK_B STORAGEPANEL VIEWSPHERE WALL WALLCURVED WALLFAN " +
        "WALLLIGHTBLUE WALLLIGHTRED WALLLIGHTWHITE WALLLIGHTYELLOW WALLSCREEN WALLSCREENB WALLSCREENB2 " +
        "WALLTALL WEAPONRACK WEDGESHAPE WEDGESMALLSHAPE W_TRIFLOOR_Q W_WALL_Q W_WALL_Q_H").Split(' ', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);

    private static readonly (string Id, RepaintColour[] Colours, Func<string, bool> Takes)[] Kinds =
    [
        ("legacy", Legacy, LegacyParts.Contains),
        ("timber", Timber, id => id.StartsWith("T_", StringComparison.Ordinal)),
        ("alloy", Alloy, id => id.StartsWith("F_", StringComparison.Ordinal)),
        ("corvette", Corvette, id => id.StartsWith("B_", StringComparison.Ordinal)),
    ];

    /// <summary>Lists the recolourable parts of a base, grouped by the colours they can take.</summary>
    internal static List<RepaintGroup> GetGroups(JsonObject baseObj)
    {
        var used = new Dictionary<string, SortedDictionary<int, int>>(StringComparer.Ordinal);
        foreach (var (_, kind, colour, _) in Parts(baseObj))
        {
            if (!used.TryGetValue(kind, out var counts)) used[kind] = counts = [];
            counts[colour] = counts.GetValueOrDefault(colour) + 1;
        }
        return Kinds.Where(k => used.ContainsKey(k.Id))
            .Select(k => new RepaintGroup(k.Id, k.Colours, used[k.Id])).ToList();
    }

    /// <summary>Recolours the parts of one group, optionally only those that have one colour now.</summary>
    /// <returns>The number of parts changed.</returns>
    internal static int Repaint(JsonObject baseObj, string groupId, int? from, int to)
    {
        var kind = Kinds.FirstOrDefault(k => k.Id == groupId);
        if (kind.Id == null || !kind.Colours.Any(c => c.Index == to)) return 0;

        int changed = 0;
        foreach (var (part, id, colour, userData) in Parts(baseObj))
        {
            if (id != groupId || colour == to || (from != null && colour != from)) continue;
            part.Set("UserData", (userData & ~ColourMask) | (long)to);
            changed++;
        }
        return changed;
    }

    private static IEnumerable<(JsonObject Part, string Kind, int Colour, long UserData)> Parts(JsonObject baseObj)
    {
        var objects = baseObj.GetArray("Objects");
        for (int i = 0; i < (objects?.Length ?? 0); i++)
        {
            if (objects!.Get(i) is not JsonObject part || part.GetString("ObjectID") is not { } rawId) continue;
            if (part.Get("UserData") is not (int or long)) continue;
            string id = rawId.TrimStart('^');
            long userData = part.GetLong("UserData");
            int colour = (int)(userData & ColourMask);
            var kind = Kinds.FirstOrDefault(k => k.Takes(id) && k.Colours.Any(c => c.Index == colour));
            if (kind.Id != null) yield return (part, kind.Id, colour, userData);
        }
    }

    private static RepaintColour[] Named(int first, params string[] names) =>
        names.Select((name, i) => new RepaintColour(first + i, name)).ToArray();

    private static RepaintColour[] Unnamed(params int[] indices) =>
        indices.Select(i => new RepaintColour(i, "")).ToArray();
}
