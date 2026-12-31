using System.Collections.Concurrent;
using NMSE.Core.Utilities;
using NMSE.Data;
using NMSE.Models;

namespace NMSE.Core;

internal enum UpgradeLevel { Low, Medium, Max }

internal enum UpgradeTarget { Exosuit, Multitool, Starship }

internal enum UpgradeChangeKind { Class, TechSlots, CargoSlots, Supercharged, Repaired, Added, Replaced, NoRoom }

/// <summary>One line of the upgrade preview. <see cref="ItemId"/> is set for technology.</summary>
internal sealed record UpgradeChange(UpgradeChangeKind Kind, string? ItemId, string Before, string After);

/// <summary>A finished upgrade that waits for approval. Nothing in the save changes until <see cref="Apply"/>.</summary>
internal sealed record UpgradePlan(IReadOnlyList<UpgradeChange> Changes, Action Apply);

/// <summary>
/// One-click upgrades of the exosuit, a multi-tool or a starship. An upgrade only adds: classes, slots
/// and modules never get worse, nothing installed is moved, and technology it does not know stays.
/// </summary>
internal static class UpgradeLogic
{
    /// <summary>The game counts at most this many modules of one kind.</summary>
    private const int ModuleLimit = 3;
    private const int GridWidth = 10;
    private const int MaxTechRows = 6;
    private const int SuperchargedAtMax = 4;
    private const int SeedCount = 100000;

    /// <summary>
    /// One system: the technologies that can serve as its base (the first valid one is installed when
    /// there is none), its module family and extras for the Medium and Max levels.
    /// </summary>
    private sealed record TechSystem(string[] Cores, string? Modules, string[] Medium, string[] Max, int Limit = ModuleLimit);

    private static TechSystem Sys(string cores, string? modules, string medium = "", string max = "", int limit = ModuleLimit) =>
        new(Split(cores), modules, Split(medium), Split(max), limit);

    private static string[] Split(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static readonly TechSystem[] ExosuitSystems =
    [
        Sys("JET1", "UP_JET", "UT_JET UT_JUMP", "UT_MIDAIR UT_WATERJET"),
        Sys("ENERGY", "UP_ENGY", "UT_ENERGY"),
        Sys("PROTECT", "UP_SHLD", "UT_PROTECT"),
        Sys("", "UP_RAD", limit: 1),
        Sys("", "UP_COLD", limit: 1),
        Sys("", "UP_HOT", limit: 1),
        Sys("", "UP_TOX", limit: 1),
        Sys("", "UP_UNW", limit: 1),
    ];

    private static readonly TechSystem[] ToolSystems =
    [
        Sys("LASER ATLAS_LASER SUN_LASER SOUL_LASER SENT_LASER", "UP_LASER", "STRONGLASER UT_MINER"),
        Sys("SCAN1", "UP_SCAN", "UT_SCAN"),
        Sys("SCANBINOC1", null),
        Sys("TERRAINEDITOR", null, "", "GROUND_SHIELD"),
    ];

    /// <summary>Weapons with their own modules. Only the main one is upgraded.</summary>
    private static readonly TechSystem[] ToolWeapons =
    [
        Sys("SMG", "UP_SMG", "UT_SMG", "UT_SMGBOUNCE"),
        Sys("BOLT", "UP_BOLT", "UT_BOLT", "UT_BOLTBOUNCE"),
        Sys("SHOTGUN", "UP_SHOT", "UT_SHOT"),
        Sys("RAILGUN", "UP_RAIL", "UT_RAIL", "UT_RAIL_STUN"),
        Sys("CANNON", "UP_CANN", "UT_CANNON"),
    ];

    // The Atlantid drive is left out: it opens purple systems, which belong to the story.
    private static readonly TechSystem[] ShipSystems =
    [
        Sys("SHIPJUMP1 SHIPJUMP_ROBO SHIPJUMP_SPEC", "UP_PULSE", "UT_PULSEFUEL", "UT_PULSESPEED"),
        Sys("LAUNCHER LAUNCHER_ROBO LAUNCHER_SPEC", "UP_LAUN", "UT_LAUNCHER UT_LAUNCHCHARGE"),
        Sys("HYPERDRIVE HYPERDRIVE_ROBO", "UP_HYP", "HDRIVEBOOST1 HDRIVEBOOST2", "HDRIVEBOOST3 UT_QUICKWARP"),
        Sys("SHIPSHIELD SHIPSHIELD_ROBO", "UP_S_SHL", "", "UT_SHIPSHIELD"),
        Sys("", null, "SHIPSCAN_ECON", "SHIP_TELEPORT CARGOSHIELD"),
    ];

    private static readonly TechSystem[] ShipWeapons =
    [
        Sys("SHIPGUN1 SHIPGUN_ROBO", "UP_SGUN", "UT_SHIPGUN"),
        Sys("SHIPLAS1", "UP_SLASR", "UT_SHIPLAS"),
        Sys("SHIPSHOTGUN", "UP_SSHOT", "UT_SHIPSHOT"),
        Sys("SHIPMINIGUN", "UP_SMINI", "UT_SHIPMINI"),
        Sys("SHIPPLASMA", "UP_SBLOB", "UT_SHIPBLOB"),
    ];

    private static readonly TechSystem[] LivingShipSystems =
    [
        Sys("SHIPJUMP_ALIEN", "UA_PULSE"),
        Sys("LAUNCHER_ALIEN", "UA_LAUN", "CHARGER_ALIEN"),
        Sys("WARP_ALIEN", "UA_HYP"),
        Sys("SHIELD_ALIEN", "UA_S_SHL"),
        Sys("", null, "SHIPSCAN_ALIEN", "TELEPORT_ALIEN CARGO_S_ALIEN"),
    ];

    private static readonly TechSystem[] LivingShipWeapons =
    [
        Sys("SHIPGUN_ALIEN", "UA_SGUN"),
        Sys("SHIPLAS_ALIEN", "UA_SLASR"),
    ];

    private const string ClassOrder = "CBAS";

    /// <summary>Class the level guarantees.</summary>
    internal static string ClassOf(UpgradeLevel level) => level switch
    {
        UpgradeLevel.Low => "B",
        UpgradeLevel.Medium => "A",
        _ => "S",
    };

    private static int ModulesOf(UpgradeLevel level) => level == UpgradeLevel.Low ? 2 : ModuleLimit;

    private static int TechSlotsOf(UpgradeLevel level) => level switch
    {
        UpgradeLevel.Low => 0, // Only as many as the technology needs.
        UpgradeLevel.Medium => 30,
        _ => GridWidth * MaxTechRows,
    };

    /// <summary>Works out an upgrade without touching the save. Null when the target does not exist.</summary>
    /// <param name="index">Position in Multitools or ShipOwnership; ignored for the exosuit.</param>
    internal static UpgradePlan? Plan(JsonObject playerState, UpgradeTarget target, int index, UpgradeLevel level, GameItemDatabase database)
    {
        var changes = new List<UpgradeChange>();
        switch (target)
        {
            case UpgradeTarget.Exosuit:
            {
                if (playerState.GetObject(ExosuitLogic.TechInventoryKey)?.DeepClone() is not { } tech) return null;
                var cargo = playerState.GetObject(ExosuitLogic.CargoInventoryKey)?.DeepClone();
                UpgradeTech(tech, ExosuitSystems, [], "Suit", level, database, changes);
                GrowCargo(cargo, 12, level, changes);
                return new UpgradePlan(changes, () =>
                {
                    playerState.Set(ExosuitLogic.TechInventoryKey, tech);
                    if (cargo != null) playerState.Set(ExosuitLogic.CargoInventoryKey, cargo);
                });
            }
            case UpgradeTarget.Multitool:
            {
                var tool = ObjectAt(playerState.GetArray("Multitools"), index);
                if (tool?.GetObject("Store")?.DeepClone() is not { } store) return null;
                var second = tool.GetObject("Store_TechOnly")?.DeepClone();
                RaiseClass(level, changes, store, second);
                UpgradeTech(store, ToolSystems, ToolWeapons, "Weapon", level, database, changes);
                return new UpgradePlan(changes, () =>
                {
                    int slots = store.GetArray("ValidSlotIndices")?.Length ?? 0;
                    tool.Set("Store", store);
                    if (second != null) tool.Set("Store_TechOnly", second);
                    tool.GetObject("Layout")?.Set("Slots", slots);
                    if (ActiveToolIndex(playerState) != index) return;
                    // The game keeps a second copy of the tool in hand.
                    playerState.Set("WeaponInventory", store.DeepClone());
                    playerState.GetObject("WeaponLayout")?.Set("Slots", slots);
                });
            }
            default:
            {
                var ship = ObjectAt(playerState.GetArray("ShipOwnership"), index);
                if (ship?.GetObject("Inventory_TechOnly")?.DeepClone() is not { } tech) return null;
                var cargo = ship.GetObject("Inventory")?.DeepClone();
                var third = ship.GetObject("Inventory_Cargo")?.DeepClone();
                string file = ship.GetObject("Resource")?.GetString("Filename") ?? "";
                string owner = StarshipLogic.GetOwnerTypeForShip(StarshipLogic.LookupShipTypeName(file));
                bool living = owner == "AlienShip";
                RaiseClass(level, changes, tech, cargo, third);
                UpgradeTech(tech, living ? LivingShipSystems : ShipSystems, living ? LivingShipWeapons : ShipWeapons,
                    owner, level, database, changes);
                GrowCargo(cargo, StarshipLogic.GetCargoRows(file), level, changes);
                return new UpgradePlan(changes, () =>
                {
                    ship.Set("Inventory_TechOnly", tech);
                    if (cargo != null) ship.Set("Inventory", cargo);
                    if (third != null) ship.Set("Inventory_Cargo", third);
                });
            }
        }
    }

    internal static int ActiveToolIndex(JsonObject playerState) =>
        playerState.Get("ActiveMultioolIndex") is int index ? index : 0; // The game's own spelling.

    internal static int ActiveShipIndex(JsonObject playerState) =>
        playerState.Get("PrimaryShip") is int index ? index : 0;

    internal static JsonObject? ObjectAt(JsonArray? array, int index) =>
        array != null && index >= 0 && index < array.Length ? array.Get(index) as JsonObject : null;

    /// <summary>Number of installed modules per quality, best first (S, A, B, C, X); zero counts are left out.</summary>
    internal static IReadOnlyList<(string Class, int Count)> CountModules(JsonObject? inventory, GameItemDatabase database) =>
        Slots(inventory).Select(s => IdOf(s)).Where(id => id.StartsWith("UP_", StringComparison.Ordinal) || id.StartsWith("UA_", StringComparison.Ordinal))
            .Select(id => database.GetItem(id)?.Quality switch
            {
                "Legendary" => "S", "Epic" => "A", "Rare" => "B", "Normal" => "C", "Illegal" => "X", _ => "",
            })
            .Where(c => c.Length > 0).GroupBy(c => c)
            .OrderBy(g => "SABCX".IndexOf(g.Key, StringComparison.Ordinal))
            .Select(g => (g.Key, g.Count())).ToList();

    // ---- Technology ----

    private static void UpgradeTech(JsonObject inventory, TechSystem[] systems, TechSystem[] weapons, string owner,
        UpgradeLevel level, GameItemDatabase database, List<UpgradeChange> changes)
    {
        int repaired = InventoryBulkActions.RepairInventoryTechnology(inventory, database);
        if (repaired > 0) changes.Add(new(UpgradeChangeKind.Repaired, null, "", $"{repaired}"));

        var all = systems.ToList();
        if (weapons.Length > 0)
            all.Add(weapons.OrderByDescending(w => InstalledCore(inventory, w) == null ? -1 : FamilySlots(inventory, w.Modules!).Count).First());
        FindSeeds(all.Where(s => s.Modules != null).Select(s => ModuleId(s.Modules!, level, database)), database);

        int before = SlotCount(inventory);
        var pending = new List<UpgradeChange>();
        var toAdd = new List<(string Id, string Group)>();
        foreach (var system in all)
        {
            string group = system.Modules ?? system.Cores.Concat(system.Medium).FirstOrDefault() ?? "";
            if (system.Cores.Length > 0 && InstalledCore(inventory, system) == null
                && system.Cores.Where(c => IsUsable(c, owner, database)).ToList() is { Count: > 0 } usable)
                toAdd.Add((OwnCore(usable, owner), group));
            if (system.Modules != null) PlanModules(inventory, system, group, owner, level, database, pending, toAdd);

            var extras = level switch
            {
                UpgradeLevel.Low => [],
                UpgradeLevel.Medium => system.Medium,
                _ => system.Medium.Concat(system.Max),
            };
            foreach (string id in extras)
                if (IsUsable(id, owner, database) && !Slots(inventory).Any(s => IdOf(s) == id))
                    toAdd.Add((id, group));
        }

        // Slots first, so the technology has room.
        int needed = Slots(inventory).Count() + toAdd.Count;
        GrowTo(inventory, Math.Max(needed, TechSlotsOf(level)), MaxTechRows);
        int after = SlotCount(inventory);
        if (after > before) changes.Add(new(UpgradeChangeKind.TechSlots, null, $"{before}", $"{after}"));

        var groups = GroupMap(all);
        foreach (var (id, group) in toAdd)
        {
            string baseId = Strip(id);
            if (FindPlace(inventory, group, groups) is not { } place)
            {
                pending.Add(new(UpgradeChangeKind.NoRoom, baseId, "", ""));
                continue;
            }
            inventory.GetArray("Slots")!.Add(NewSlot(id, database.GetItem(baseId)!, place.X, place.Y));
            pending.Add(new(UpgradeChangeKind.Added, baseId, "", baseId));
        }

        if (level == UpgradeLevel.Max) Supercharge(inventory, all[^1], changes);
        changes.AddRange(pending);
    }

    /// <summary>Replaces weaker modules where they are and lists the missing ones.</summary>
    private static void PlanModules(JsonObject inventory, TechSystem system, string group, string owner, UpgradeLevel level,
        GameItemDatabase database, List<UpgradeChange> changes, List<(string, string)> toAdd)
    {
        string target = ModuleId(system.Modules!, level, database);
        if (!IsUsable(target, owner, database)) return;
        int targetRank = Rank(database.GetItem(target)!.Quality);
        var seeds = BestSeeds(target, database);
        var installed = FamilySlots(inventory, system.Modules!);
        var used = installed.Select(s => InventoryBulkActions.ReadSlotItemId(s).TrimStart('^')).ToHashSet();
        string Next()
        {
            string id = seeds.Select(s => SaveId(target, s.Seed)).FirstOrDefault(id => !used.Contains(id)) ?? SaveId(target, seeds[0].Seed);
            used.Add(id);
            return id;
        }

        foreach (var slot in installed)
        {
            string old = IdOf(slot);
            int rank = Rank(database.GetItem(old)?.Quality);
            // At Max a module of the right class may still have a poor roll.
            bool weak = rank < targetRank || (level == UpgradeLevel.Max && rank == targetRank
                && Score(database.GetItem(old), SeedOf(slot)) < seeds[^1].Score);
            if (!weak) continue;
            var fresh = NewSlot(Next(), database.GetItem(target)!, 0, 0);
            foreach (string key in new[] { "Id", "Amount", "MaxAmount" }) slot.Set(key, fresh.Get(key));
            changes.Add(new(UpgradeChangeKind.Replaced, target, old, target));
        }
        for (int i = installed.Count; i < Math.Min(system.Limit, ModulesOf(level)); i++)
            toAdd.Add((Next(), group));
    }

    /// <summary>Installed base technology of a system, or null.</summary>
    private static string? InstalledCore(JsonObject inventory, TechSystem system) =>
        Slots(inventory).Select(IdOf).FirstOrDefault(system.Cores.Contains);

    /// <summary>Sentinel ships have their own base parts; everything else starts with the common one.</summary>
    private static string OwnCore(List<string> usable, string owner) =>
        (owner == "RobotShip" ? usable.FirstOrDefault(c => c.EndsWith("_ROBO", StringComparison.Ordinal)) : null) ?? usable[0];

    private static List<JsonObject> FamilySlots(JsonObject inventory, string family) =>
        Slots(inventory).Where(s => FamilyOf(IdOf(s)) == family).ToList();

    /// <summary>"UP_JET4" and "UP_JETX" both belong to "UP_JET".</summary>
    private static string FamilyOf(string id) => id.Length > 1 && (char.IsAsciiDigit(id[^1]) || id[^1] == 'X') ? id[..^1] : id;

    /// <summary>Module of the family with the level's class. Some families start at class B, so the number alone does not say.</summary>
    private static string ModuleId(string family, UpgradeLevel level, GameItemDatabase database)
    {
        string quality = level switch { UpgradeLevel.Low => "Rare", UpgradeLevel.Medium => "Epic", _ => "Legendary" };
        return Enumerable.Range(1, 4).Select(n => family + n).FirstOrDefault(id => database.GetItem(id)?.Quality == quality) ?? family + "4";
    }

    /// <summary>Illegal (X) modules can beat class S, so they are always kept.</summary>
    private static int Rank(string? quality) => quality switch
    {
        "SeaTrash" => 0, "Normal" => 1, "Rare" => 2, "Epic" => 3, "Legendary" => 4, _ => 5,
    };

    private static bool IsUsable(string id, string owner, GameItemDatabase database) =>
        database.GetItem(id) is { } item && item.IsValidForOwner(owner);

    // ---- Module rolls ----

    private static readonly ConcurrentDictionary<string, Lazy<(uint Seed, float Score)[]>> SeedCache = new();

    /// <summary>The best rolls of a module, best first. The search runs once per module and program start.</summary>
    private static (uint Seed, float Score)[] BestSeeds(string id, GameItemDatabase database) =>
        SeedCache.GetOrAdd(id, key => new Lazy<(uint, float)[]>(() =>
        {
            var item = database.GetItem(key);
            var best = new List<(uint Seed, float Score)>();
            for (uint seed = 1; seed < SeedCount; seed++)
            {
                float score = Score(item, seed);
                if (best.Count == ModuleLimit && score <= best[^1].Score) continue;
                int at = best.FindIndex(b => score > b.Score);
                best.Insert(at < 0 ? best.Count : at, (seed, score));
                if (best.Count > ModuleLimit) best.RemoveAt(ModuleLimit);
            }
            return best.ToArray();
        })).Value;

    private static void FindSeeds(IEnumerable<string> ids, GameItemDatabase database) =>
        Parallel.ForEach(ids.Distinct().Where(id => database.GetItem(id) != null).ToList(),
            new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) },
            id => BestSeeds(id, database));

    private static float Score(GameItem? item, uint seed)
    {
        float score = 0;
        foreach (var roll in ProcTechLogic.Roll(item, seed, false)) score += roll.Benefit;
        return score;
    }

    private static uint SeedOf(JsonObject slot)
    {
        string id = InventoryBulkActions.ReadSlotItemId(slot);
        int hash = id.IndexOf('#');
        return hash >= 0 && uint.TryParse(id.AsSpan(hash + 1), out uint seed) ? seed : 0;
    }

    private static string SaveId(string id, uint seed) => $"{id}#{seed:00000}";

    private static string Strip(string id)
    {
        int hash = id.IndexOf('#');
        return (hash >= 0 ? id[..hash] : id).TrimStart('^');
    }

    // ---- Slots ----

    private static IEnumerable<JsonObject> Slots(JsonObject? inventory)
    {
        var slots = inventory?.GetArray("Slots");
        for (int i = 0; i < (slots?.Length ?? 0); i++)
            if (slots!.Get(i) is JsonObject slot && IdOf(slot).Length > 0) yield return slot;
    }

    private static string IdOf(JsonObject slot) => Strip(InventoryBulkActions.ReadSlotItemId(slot));

    private static int SlotCount(JsonObject? inventory) => inventory?.GetArray("ValidSlotIndices")?.Length ?? 0;

    private static (int X, int Y) At(JsonObject? index) => index == null ? (-1, -1) : (index.GetInt("X"), index.GetInt("Y"));

    private static HashSet<(int X, int Y)> ValidPlaces(JsonObject inventory)
    {
        var valid = inventory.GetArray("ValidSlotIndices");
        var result = new HashSet<(int, int)>();
        for (int i = 0; i < (valid?.Length ?? 0); i++) result.Add(At(valid!.Get(i) as JsonObject));
        return result;
    }

    /// <summary>Opens slots row by row until there are <paramref name="count"/> of them. Never closes any.</summary>
    internal static void GrowTo(JsonObject inventory, int count, int maxRows)
    {
        if (inventory.GetArray("ValidSlotIndices") is not { } valid) return;
        var open = ValidPlaces(inventory);
        for (int y = 0; y < maxRows; y++)
            for (int x = 0; x < GridWidth; x++)
            {
                if (open.Count >= count) return;
                if (!open.Add((x, y))) continue;
                valid.Add(Index(x, y));
                if (inventory.GetInt("Width") <= x) inventory.Set("Width", x + 1);
                if (inventory.GetInt("Height") <= y) inventory.Set("Height", y + 1);
            }
    }

    private static void GrowCargo(JsonObject? cargo, int rows, UpgradeLevel level, List<UpgradeChange> changes)
    {
        if (cargo == null || level == UpgradeLevel.Low) return;
        int before = SlotCount(cargo);
        GrowTo(cargo, level == UpgradeLevel.Medium ? 60 : rows * GridWidth, rows);
        int after = SlotCount(cargo);
        if (after > before) changes.Add(new(UpgradeChangeKind.CargoSlots, null, $"{before}", $"{after}"));
    }

    private static void RaiseClass(UpgradeLevel level, List<UpgradeChange> changes, params JsonObject?[] inventories)
    {
        string wanted = ClassOf(level);
        bool listed = false;
        foreach (var holder in inventories.Select(i => i?.GetObject("Class")))
        {
            string current = holder?.GetString("InventoryClass") ?? "";
            if (holder == null || ClassOrder.IndexOf(current, StringComparison.Ordinal) >= ClassOrder.IndexOf(wanted, StringComparison.Ordinal)) continue;
            holder.Set("InventoryClass", wanted);
            if (!listed) changes.Add(new(UpgradeChangeKind.Class, null, current, wanted));
            listed = true;
        }
    }

    /// <summary>Tops supercharged slots up to four, under the given system first.</summary>
    private static void Supercharge(JsonObject inventory, TechSystem favourite, List<UpgradeChange> changes)
    {
        if (inventory.GetArray("SpecialSlots") is not { } special) return;
        var charged = new HashSet<(int, int)>();
        for (int i = 0; i < special.Length; i++)
            if (special.Get(i) is JsonObject s && s.GetObject("Type")?.GetString("InventorySpecialSlotType") == "TechBonus")
                charged.Add(At(s.GetObject("Index")));
        int before = charged.Count;
        if (before >= SuperchargedAtMax) return;

        var places = Slots(inventory)
            .OrderByDescending(s => FamilyOf(IdOf(s)) == favourite.Modules || favourite.Cores.Contains(IdOf(s)))
            .ThenByDescending(s => IdOf(s).StartsWith("UP_", StringComparison.Ordinal) || IdOf(s).StartsWith("UA_", StringComparison.Ordinal))
            .Select(s => At(s.GetObject("Index")));
        foreach (var (x, y) in places)
        {
            if (charged.Count >= SuperchargedAtMax) break;
            if (!charged.Add((x, y))) continue;
            var type = new JsonObject();
            type.Add("InventorySpecialSlotType", "TechBonus");
            var entry = new JsonObject();
            entry.Add("Type", type);
            entry.Add("Index", Index(x, y));
            special.Add(entry);
        }
        if (charged.Count > before) changes.Add(new(UpgradeChangeKind.Supercharged, null, $"{before}", $"{charged.Count}"));
    }

    private static Dictionary<string, string> GroupMap(IEnumerable<TechSystem> systems)
    {
        var map = new Dictionary<string, string>();
        foreach (var system in systems)
        {
            string group = system.Modules ?? system.Cores.Concat(system.Medium).FirstOrDefault() ?? "";
            foreach (string id in system.Cores.Concat(system.Medium).Concat(system.Max)) map[id] = group;
        }
        return map;
    }

    /// <summary>Free slot that touches the most technology of the same system, because neighbours boost each other.</summary>
    private static (int X, int Y)? FindPlace(JsonObject inventory, string group, Dictionary<string, string> groups)
    {
        var taken = new Dictionary<(int, int), string>();
        foreach (var slot in Slots(inventory))
        {
            string id = IdOf(slot);
            taken[At(slot.GetObject("Index"))] = groups.GetValueOrDefault(id) ?? FamilyOf(id);
        }
        var free = ValidPlaces(inventory).Where(p => !taken.ContainsKey(p)).ToHashSet();
        if (free.Count == 0) return null;
        IEnumerable<(int, int)> Around((int X, int Y) p) =>
            [(p.X - 1, p.Y), (p.X + 1, p.Y), (p.X, p.Y - 1), (p.X, p.Y + 1)];
        return free
            .OrderByDescending(p => Around(p).Count(n => taken.GetValueOrDefault(n) == group))
            .ThenByDescending(p => Around(p).Count(free.Contains))
            .ThenBy(p => p.Y).ThenBy(p => p.X).First();
    }

    private static JsonObject NewSlot(string id, GameItem item, int x, int y)
    {
        // The game stores -1 for modules without a charge.
        int amount = id.Contains('#') && !item.IsChargeable ? -1 : item.ChargeValue;
        return NewSlot(id, "Technology", amount, item.ChargeValue, x, y);
    }

    internal static JsonObject NewSlot(string id, string type, int amount, int maxAmount, int x, int y)
    {
        var typeObject = new JsonObject();
        typeObject.Add("InventoryType", type);
        var slot = new JsonObject();
        slot.Add("Type", typeObject);
        slot.Add("Id", "^" + id);
        slot.Add("Amount", amount);
        slot.Add("MaxAmount", maxAmount);
        slot.Add("DamageFactor", 0.0);
        slot.Add("FullyInstalled", true);
        slot.Add("AddedAutomatically", false);
        slot.Add("Index", Index(x, y));
        return slot;
    }

    private static JsonObject Index(int x, int y)
    {
        var index = new JsonObject();
        index.Add("X", x);
        index.Add("Y", y);
        return index;
    }
}
