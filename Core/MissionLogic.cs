using NMSE.Models;

namespace NMSE.Core;

/// <summary>One mission of a quest line and the progress it has when it is finished.</summary>
internal sealed record MissionStep(string Id, int Final);

/// <summary>A quest line, its missions in order, and the lines that must be finished before it.</summary>
internal sealed record MissionLine(string Id, string Title, string[] Requires, MissionStep[] Steps);

/// <summary>
/// Finishes or resets whole quest lines. In a save, progress -1 means "not started". Rewards the
/// game hands out during a mission are not given, except the purple systems that
/// In Stellar Multitudes opens.
/// </summary>
/// <remarks>
/// Finish values: nms-mission-progress, MIT, Copyright (c) 2025 Ok Ranger.
/// Order and requirements: nms-mission-editor, MIT, Copyright (c) 2026 Sam, Avea, and Antilitist.
/// Lines that depend on places in the player's own galaxy (base, exocraft, farmer...) are left out.
/// </remarks>
internal static class MissionLogic
{
    private const int NotStarted = -1;
    /// <summary>The game's marker for a mission it has retired; such rows are never changed.</summary>
    private const int Retired = int.MaxValue;
    private const string PurpleLine = "ism";
    private const string PurpleDrive = "^HDRIVEBOOST4";

    internal static readonly MissionLine[] Lines =
    [
        new("artemis", "Artemis Path", [],
            Steps("ACT1_STEP1:7 ACT1_STEP2:12 ACT1_STEP3:14 ACT1_STEP4:16 ACT1_STEP5:38 ACT1_STEP6:36 ACT1_STEP7:9 ACT1_STEP8:13 ACT1_STEP9:40 ACT1_STEP10:26 ACT1_STEP11:18 ACT1_STEP12:7 ACT1_STEP13:54 ACT2_STEP1:12 ACT2_STEP2:5 ACT2_STEP3:10 ACT2_STEP4:55 ACT2_STEP5:22 ACT2_STEP6:19 ACT2_STEP7:11 ACT2_STEP8:55 ACT2_STEP9:19 ACT2_STEP10:14 ACT2_STEP11:14 ACT2_STEP12:19 ACT2_STEP13:69 ACT3_STEP1:16 ACT3_STEP2:11 ACT3_STEP3:99 ACT3_STEP4:29")),
        new("atlas", "Atlas Path", [],
            Steps("ATLAS1:12 ATLAS2:11 ATLAS3:11 ATLAS4:11 ATLAS5:11 ATLAS6:11 ATLAS7:11 ATLAS8:11 ATLAS9:11 ATLAS10:11 ATLAS11:36 ATLAS_LOOP_STAR:1 AP11_STAR:1 REMEMBRANCE:3 HAS_STARSEED:0")),
        new("twr", "They Who Returned", ["artemis"],
            Steps("ROBOT_INTRO:6 ROBOMISS_0:6 ROBOMISS_1:22 ROBOMISS_1A:4 ROBOMISS_2:58 ROBOMISS_3_BUI:69 ROBOMISS_3_NADA:47 ROBOMISS_4:44 ROBOMISS_BOAT:1 POI_MEMORYBOAT:2 ROBOM_ATLAS3:2 ROBOM_ATLAS3_H:0 ROBOM_HOPE:0 ROBOM_NADAR2:0 ROBOM_STAFF_A:1 ROBOM_STAFF_B:1 ROBOM_STAFF_C:1")),
        new("ism", "In Stellar Multitudes", ["twr", "atlas"],
            Steps("PURPM1:27 PURPM2:20 PURPM3:64 PURPM_BOAT:5 POI_PURPM_BOAT:3")),
        new("dreams", "Dreams of the Deep", [],
            Steps("WATERSTORY1:11 WATERSTORY2:12 WATERSTORY3:12 WATERSTORY4:8 WATERSTORY5:38")),
        new("starbirth", "Starbirth", [],
            Steps("BIO_SHIP1:36 BIO_SHIP2:38 BIO_SHIP3:41 BIOSHIP3_POI:2 BIO_SHIP4:37 BIO_SHIP5:42 EGG_HELP:3 EGG5_RECOVERY:3 BIO_HATCHED:0")),
        new("rebel", "Under a Rebel Star", [],
            Steps("PIRATE_INIT:1 PIRATECLUE_COMM:1 PIRATES1:29 PIRATES2:39 PIRATES3:12 PIRATE_HIDE:2 PIRATE_STATION:2 PIRATE_MYSTERY1:1 PIRATE_MYSTERY2:1 PIRATE_MYSTERY3:1 PIRATE_MYSTERY4:1")),
        new("industrial", "Industrial Cleanup", [],
            Steps("HAUL_TUT:58")),
    ];

    private static MissionStep[] Steps(string text) =>
        text.Split(' ').Select(s => s.Split(':'))
            .Select(p => new MissionStep("^" + p[0], int.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture)))
            .ToArray();

    /// <summary>How many missions of the line are finished.</summary>
    internal static int CountDone(JsonObject playerState, MissionLine line) =>
        line.Steps.Count(step => IsDone(playerState, step));

    internal static bool IsStarted(JsonObject playerState, MissionLine line) =>
        line.Steps.Any(step => Rows(playerState, step.Id).Any(row => Progress(row) != NotStarted));

    /// <summary>Lines that must be finished before this one.</summary>
    internal static List<MissionLine> MissingRequirements(JsonObject playerState, MissionLine line) =>
        Lines.Where(l => line.Requires.Contains(l.Id) && CountDone(playerState, l) < l.Steps.Length).ToList();

    /// <summary>
    /// True when a mission of the line is stored in a way that is not understood (listed twice, tied
    /// to a place by a seed, or without a readable progress). The whole line is then left alone.
    /// </summary>
    internal static bool IsLocked(JsonObject playerState, MissionLine line) =>
        playerState.GetArray("MissionProgress") == null || line.Steps.Any(step =>
        {
            var rows = Rows(playerState, step.Id);
            return rows.Count > 1 || rows.Any(row => row.Get("Progress") is not int || !IsZero(row.Get("Seed")));
        });

    /// <summary>Marks every mission of the line as finished. Progress never goes down.</summary>
    /// <returns>The number of missions changed.</returns>
    internal static int Finish(JsonObject playerState, MissionLine line)
    {
        if (IsLocked(playerState, line) || MissingRequirements(playerState, line).Count > 0) return 0;
        var missions = playerState.GetArray("MissionProgress")!;

        var pending = line.Steps.Where(step => !IsDone(playerState, step)).ToList();
        // A missing mission is copied from one that has not started, so it has every field the game expects.
        var template = Enumerable.Range(0, missions.Length).Select(i => missions.Get(i) as JsonObject)
            .FirstOrDefault(row => row != null && Progress(row) == NotStarted && IsZero(row.Get("Seed")));
        if (template == null && pending.Any(step => Rows(playerState, step.Id).Count == 0)) return 0;

        foreach (var step in pending)
        {
            var row = Rows(playerState, step.Id).FirstOrDefault();
            if (row == null)
            {
                row = template!.DeepClone();
                row.Set("Mission", step.Id);
                missions.Add(row);
            }
            row.Set("Progress", step.Final);
            if (row.Contains("Data")) row.Set("Data", 0);
        }

        if (line.Id == PurpleLine) OpenPurpleSystems(playerState);
        ClearTracked(playerState, line);
        return pending.Count;
    }

    /// <summary>Sets every mission of the line back to not started. Things already received stay.</summary>
    /// <returns>The number of missions changed.</returns>
    internal static int Reset(JsonObject playerState, MissionLine line)
    {
        if (IsLocked(playerState, line)) return 0;
        int changed = 0;
        foreach (var row in line.Steps.SelectMany(step => Rows(playerState, step.Id)))
        {
            if (Progress(row) is NotStarted or Retired) continue;
            row.Set("Progress", NotStarted);
            if (row.Contains("Data")) row.Set("Data", 0);
            if (row.Contains("Stat")) row.Set("Stat", 0);
            changed++;
        }
        if (changed > 0) ClearTracked(playerState, line);
        return changed;
    }

    private static bool IsDone(JsonObject playerState, MissionStep step) =>
        Rows(playerState, step.Id).Any(row => Progress(row) is var p && p != NotStarted && p >= step.Final);

    private static List<JsonObject> Rows(JsonObject playerState, string id)
    {
        var result = new List<JsonObject>();
        var missions = playerState.GetArray("MissionProgress");
        for (int i = 0; i < (missions?.Length ?? 0); i++)
            if (missions!.Get(i) is JsonObject row && row.Get("Mission") as string == id) result.Add(row);
        return result;
    }

    private static int Progress(JsonObject row) => row.Get("Progress") is int progress ? progress : NotStarted;

    private static bool IsZero(object? seed) => seed is null or 0 or 0L;

    private static void ClearTracked(JsonObject playerState, MissionLine line)
    {
        if (playerState.Get("CurrentMissionID") is string current && line.Steps.Any(step => step.Id == current))
            playerState.Set("CurrentMissionID", "^");
    }

    private static void OpenPurpleSystems(JsonObject playerState)
    {
        playerState.Set("HasDiscoveredPurpleSystems", true);
        var known = playerState.GetArray("KnownTech");
        if (known != null && known.IndexOf(PurpleDrive) < 0) known.Add(PurpleDrive);
    }
}
