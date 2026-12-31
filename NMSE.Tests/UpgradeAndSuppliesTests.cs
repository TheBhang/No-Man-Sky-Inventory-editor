using NMSE.Core;
using NMSE.Data;
using NMSE.Models;

namespace NMSE.Tests;

public class UpgradeAndSuppliesTests
{
    private static readonly GameItemDatabase Database = LoadDatabase();

    private static GameItemDatabase LoadDatabase()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Resources", "json", "Upgrades.json"))) dir = dir.Parent;
        var database = new GameItemDatabase();
        Assert.True(database.LoadItemsFromJsonDirectory(Path.Combine(dir!.FullName, "Resources", "json")));
        return database;
    }
    private static string Slot(string id, int x, int y, int amount = 100, int max = 100, string type = "Technology") =>
        UpgradeLogic.NewSlot(id, type, amount, max, x, y).ToFormattedString();

    private static string Inventory(string cls, int width, int height, params string[] slots)
    {
        var valid = Enumerable.Range(0, width * height).Select(i => $"{{\"X\":{i % width},\"Y\":{i / width}}}");
        return "{\"Slots\":[" + string.Join(",", slots) + "],\"ValidSlotIndices\":[" + string.Join(",", valid)
            + "],\"Class\":{\"InventoryClass\":\"" + cls + "\"},\"SpecialSlots\":[],\"Width\":" + width + ",\"Height\":" + height + "}";
    }

    private static JsonObject Player(string ship = "MODELS/COMMON/SPACECRAFT/FIGHTERS/FIGHTER_PROC.SCENE.MBIN", params string[] shipTech)
    {
        string cargo = Inventory("C", 3, 1, Slot("FUEL1", 0, 0, 100, 9999, "Substance"));
        string suit = Inventory("C", 6, 2, Slot("JET1", 0, 0), Slot("UP_JET4#00001", 1, 0, -1), Slot("UP_JETX#00002", 2, 0, -1),
            Slot("UP_ENGY1#00003", 3, 0, -1), Slot("T_BOBBLE_APOLLO", 5, 1));
        string tool = Inventory("A", 5, 1, Slot("LASER", 0, 0), Slot("BOLT", 1, 0));
        return JsonObject.Parse("{\"ActiveMultioolIndex\":0,\"PrimaryShip\":0,\"Inventory\":" + cargo + ",\"Inventory_TechOnly\":" + suit
            + ",\"WeaponInventory\":{},\"WeaponLayout\":{\"Slots\":5},\"Multitools\":[{\"Layout\":{\"Slots\":5},\"Store\":" + tool
            + "}],\"ShipOwnership\":[{\"Resource\":{\"Filename\":\"" + ship + "\"},\"Inventory\":" + Inventory("C", 5, 3)
            + ",\"Inventory_TechOnly\":" + Inventory("C", 5, 3, shipTech) + "}]}");
    }
    private static List<string> Ids(JsonObject inventory)
    {
        var slots = inventory.GetArray("Slots")!;
        return Enumerable.Range(0, slots.Length).Select(i => slots.GetObject(i).GetString("Id")!.TrimStart('^')).ToList();
    }

    private static JsonObject Tech(JsonObject player, UpgradeTarget target) => target switch
    {
        UpgradeTarget.Exosuit => player.GetObject("Inventory_TechOnly")!,
        UpgradeTarget.Multitool => player.GetArray("Multitools")!.GetObject(0).GetObject("Store")!,
        _ => player.GetArray("ShipOwnership")!.GetObject(0).GetObject("Inventory_TechOnly")!,
    };

    private static UpgradePlan Upgrade(JsonObject player, UpgradeTarget target, UpgradeLevel level)
    {
        var plan = UpgradeLogic.Plan(player, target, 0, level, Database)!;
        plan.Apply();
        return plan;
    }

    [Theory]
    [InlineData("MODELS/COMMON/SPACECRAFT/FIGHTERS/FIGHTER_PROC.SCENE.MBIN", "Ship")]
    [InlineData("MODELS/COMMON/SPACECRAFT/SENTINELSHIP/SENTINELSHIP_PROC.SCENE.MBIN", "RobotShip")]
    [InlineData("MODELS/COMMON/SPACECRAFT/S-CLASS/BIOPARTS/BIOSHIP_PROC.SCENE.MBIN", "AlienShip")]
    [InlineData("MODELS/COMMON/SPACECRAFT/BIGGS/BIGGS.SCENE.MBIN", "Corvette")]
    public void EveryLevel_InstallsOnlyValidTechnologyInOwnSlots(string ship, string shipOwner)
    {
        foreach (var level in Enum.GetValues<UpgradeLevel>())
            foreach (var target in Enum.GetValues<UpgradeTarget>())
            {
                var player = Player(ship);
                var plan = Upgrade(player, target, level);
                Assert.DoesNotContain(plan.Changes, c => c.Kind == UpgradeChangeKind.NoRoom);
                var tech = Tech(player, target);
                string owner = target switch { UpgradeTarget.Exosuit => "Suit", UpgradeTarget.Multitool => "Weapon", _ => shipOwner };

                var ids = Ids(tech);
                foreach (string id in ids.Where(i => i != "T_BOBBLE_APOLLO"))
                    Assert.True(Database.GetItem(id.Split('#')[0])?.IsValidForOwner(owner), $"{id} / {owner}");
                Assert.Equal(ids.Count, ids.Distinct().Count());
                Assert.All(ids.Where(i => i.Contains('#')).GroupBy(i => i[..(i.IndexOf('#') - 1)]), g => Assert.InRange(g.Count(), 1, 3));

                var slots = tech.GetArray("Slots")!;
                var places = Enumerable.Range(0, slots.Length).Select(i => slots.GetObject(i).GetObject("Index")!).Select(i => (i.GetInt("X"), i.GetInt("Y"))).ToList();
                var valid = tech.GetArray("ValidSlotIndices")!;
                var open = Enumerable.Range(0, valid.Length).Select(i => valid.GetObject(i)).Select(i => (i.GetInt("X"), i.GetInt("Y"))).ToList();
                Assert.Equal(places.Count, places.Distinct().Count());
                Assert.Equal(open.Count, open.Distinct().Count());
                Assert.All(places, p => Assert.Contains(p, open));
                Assert.All(open, p => Assert.True(p.Item1 < tech.GetInt("Width") && p.Item2 < tech.GetInt("Height")));

                Assert.Empty(UpgradeLogic.Plan(player, target, 0, level, Database)!.Changes); // A second run finds nothing to do.
            }
    }

    [Fact]
    public void Plan_ChangesNothingUntilApplied()
    {
        var player = Player();
        string before = player.ToFormattedString();
        foreach (var target in Enum.GetValues<UpgradeTarget>())
            Assert.NotEmpty(UpgradeLogic.Plan(player, target, 0, UpgradeLevel.Max, Database)!.Changes);
        Assert.Equal(before, player.ToFormattedString());
        Assert.Null(UpgradeLogic.Plan(player, UpgradeTarget.Starship, 7, UpgradeLevel.Low, Database));
    }

    [Fact]
    public void Upgrade_KeepsWhatIsBetterAndWhatItDoesNotKnow()
    {
        var player = Player();
        Upgrade(player, UpgradeTarget.Exosuit, UpgradeLevel.Low);
        var ids = Ids(Tech(player, UpgradeTarget.Exosuit));
        Assert.Contains("UP_JET4#00001", ids);
        Assert.Contains("UP_JETX#00002", ids);
        Assert.Contains("T_BOBBLE_APOLLO", ids);
        Assert.Contains("UP_ENGY1#00003", ids); // Class B already.

        Upgrade(player, UpgradeTarget.Exosuit, UpgradeLevel.Max);
        ids = Ids(Tech(player, UpgradeTarget.Exosuit));
        Assert.Contains("UP_JETX#00002", ids);
        Assert.DoesNotContain(ids, i => i.StartsWith("UP_ENGY1", StringComparison.Ordinal) || i.StartsWith("UP_ENGY2", StringComparison.Ordinal));
        Assert.Equal(60, Tech(player, UpgradeTarget.Exosuit).GetArray("ValidSlotIndices")!.Length);
        Assert.Equal(120, player.GetObject("Inventory")!.GetArray("ValidSlotIndices")!.Length);

        Upgrade(player, UpgradeTarget.Multitool, UpgradeLevel.Low); // Class A stays.
        Assert.Equal("A", Tech(player, UpgradeTarget.Multitool).GetObject("Class")!.GetString("InventoryClass"));
    }

    [Fact]
    public void Multitool_KeepsItsWeaponAndUpdatesTheCopyInHand()
    {
        var player = Player();
        Upgrade(player, UpgradeTarget.Multitool, UpgradeLevel.Max);
        var store = Tech(player, UpgradeTarget.Multitool);
        var ids = Ids(store);
        Assert.Contains("UT_BOLT", ids);
        Assert.DoesNotContain("SMG", ids);
        Assert.Equal(3, ids.Count(i => i.StartsWith("UP_BOLT4#", StringComparison.Ordinal)));
        Assert.Equal("S", store.GetObject("Class")!.GetString("InventoryClass"));
        Assert.Equal(4, store.GetArray("SpecialSlots")!.Length);
        Assert.Equal(store.ToFormattedString(), player.GetObject("WeaponInventory")!.ToFormattedString());
        Assert.Equal(60, player.GetObject("WeaponLayout")!.GetInt("Slots"));
    }

    [Fact]
    public void SetTotal_FillsStacksOpensNewOnesAndTakesAway()
    {
        var player = Player();
        Assert.Equal(0, SuppliesLogic.Count(player, SuppliesLogic.SalvagedData));
        Assert.Equal(40, SuppliesLogic.SetTotal(player, SuppliesLogic.SalvagedData, 40, Database)); // 30 + 10
        Assert.Equal(3, player.GetObject("Inventory")!.GetArray("Slots")!.Length);
        Assert.Equal(60, SuppliesLogic.SetTotal(player, SuppliesLogic.SalvagedData, 500, Database)); // Cargo is full.
        Assert.Equal(5, SuppliesLogic.SetTotal(player, SuppliesLogic.SalvagedData, 5, Database));
        Assert.Equal(2, player.GetObject("Inventory")!.GetArray("Slots")!.Length);
        Assert.Equal(0, SuppliesLogic.SetTotal(player, SuppliesLogic.SalvagedData, 0, Database));
        Assert.Equal(1000, SuppliesLogic.SetTotal(player, "FUEL1", 1000, Database));
        Assert.Single(Ids(player.GetObject("Inventory")!));
    }

    [Fact]
    public void Supplies_AllExistAndFitTheCargo()
    {
        foreach (var supply in SuppliesLogic.Items)
        {
            var item = Database.GetItem(supply.Id);
            Assert.True(item != null, supply.Id);
            Assert.True(InventoryStackDatabase.CanAddItemToInventory(item!, false, true), supply.Id);
        }
        Assert.Equal(SuppliesLogic.Items.Length, SuppliesLogic.Items.Select(i => i.Id).Distinct().Count());
    }

    [Fact]
    public void Favourites_SurviveReloadReplaceAndRemove()
    {
        string folder = Directory.CreateTempSubdirectory("nmse-looks").FullName;
        try
        {
            var looks = new FavouriteLooks(folder);
            var custom = JsonObject.Parse("""{"SelectedPreset":"^","CustomData":{"PaletteID":"^X","Scale":1.0}}""");
            looks.Add(new("Moje loď", AppearancePresets.Starship, "A.MBIN", "0x1", "Fighter", null, true, custom));
            looks.Add(new("Hůl", AppearancePresets.Multitool, "B.MBIN", "0x2", "Staff", false));
            looks.Add(new("hůl", AppearancePresets.Multitool, "B.MBIN", "0x3", "Staff", false));

            var again = new FavouriteLooks(folder);
            Assert.Equal(2, again.All.Count);
            Assert.Equal("0x3", again.Find(AppearancePresets.Multitool, "HŮL")!.Seed);
            var ship = again.Find(AppearancePresets.Starship, "Moje loď")!;
            Assert.True(ship.OldColours);
            Assert.Null(ship.IsLarge);
            Assert.Equal(custom.ToFormattedString(), ship.Customisation!.ToFormattedString());
            again.Remove(ship);
            Assert.Single(new FavouriteLooks(folder).All);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void Favourites_KeepUnusualNamesAndLeaveADamagedFileAlone()
    {
        string folder = Directory.CreateTempSubdirectory("nmse-looks").FullName;
        try
        {
            const string name = "Žluťoučký \"kůň\" \\ 星 {0}";
            new FavouriteLooks(folder).Add(new(name, AppearancePresets.Multitool, "B.MBIN", "0x2", "Staff"));
            Assert.Equal(name, Assert.Single(new FavouriteLooks(folder).All).Name);

            string path = Path.Combine(folder, FavouriteLooks.FileName);
            File.WriteAllText(path, "{ broken");
            Assert.ThrowsAny<Exception>(() => new FavouriteLooks(folder));
            Assert.Equal("{ broken", File.ReadAllText(path));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void JsonText_ReplacesTheSharedObjectOnlyWhenValid()
    {
        var root = JsonObject.Parse("""{"A":1.50,"B":{"C":"x"}}""");
        string before = root.ToDisplayString();
        Assert.ThrowsAny<Exception>(() => RawJsonLogic.ApplyRootSnippet(root, "{ \"A\": 2, "));
        Assert.Equal(before, root.ToDisplayString());
        RawJsonLogic.ApplyRootSnippet(root, before);
        Assert.Equal(before, root.ToDisplayString());
        RawJsonLogic.ApplyRootSnippet(root, before.Replace("1.5", "2.5"));
        Assert.Equal(2.5, root.GetDouble("A"));
    }
}
