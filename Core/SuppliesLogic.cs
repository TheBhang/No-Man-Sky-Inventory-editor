using NMSE.Data;
using NMSE.Models;

namespace NMSE.Core;

internal enum SupplyGroup { Fuel, Ammo, Material, Component, Salvage }

/// <summary>An item offered in the supplies dialog.</summary>
internal sealed record SupplyItem(string Id, SupplyGroup Group);

/// <summary>Counts and sets amounts of single items in the exosuit cargo.</summary>
internal static class SuppliesLogic
{
    /// <summary>Salvaged Data, the item found in Buried Technology Modules.</summary>
    internal const string SalvagedData = "BP_SALVAGE";
    private const int StackLimit = 9999;

    internal static readonly SupplyItem[] Items =
    [
        new("LAUNCHSUB", SupplyGroup.Fuel), new("ROCKETSUB", SupplyGroup.Fuel), new("FUEL1", SupplyGroup.Fuel),
        new("FUEL2", SupplyGroup.Fuel), new("OXYGEN", SupplyGroup.Fuel), new("CATALYST1", SupplyGroup.Fuel),
        new("CATALYST2", SupplyGroup.Fuel), new("LAUNCHFUEL", SupplyGroup.Fuel), new("HYPERFUEL1", SupplyGroup.Fuel),
        new("POWERCELL", SupplyGroup.Fuel), new("PRODFUEL2", SupplyGroup.Fuel),
        new("AMMO", SupplyGroup.Ammo), new("GRENFUEL1", SupplyGroup.Ammo),
        new("LAND1", SupplyGroup.Material), new("LAND2", SupplyGroup.Material), new("LAND3", SupplyGroup.Material),
        new("YELLOW2", SupplyGroup.Material), new("STELLAR2", SupplyGroup.Material), new("CAVE1", SupplyGroup.Material),
        new("CAVE2", SupplyGroup.Material), new("SAND1", SupplyGroup.Material), new("WATER1", SupplyGroup.Material),
        new("CASING", SupplyGroup.Component), new("NANOTUBES", SupplyGroup.Component), new("CARBON_SEAL", SupplyGroup.Component),
        new("MICROCHIP", SupplyGroup.Component), new("TECH_COMP", SupplyGroup.Component), new("ANTIMATTER", SupplyGroup.Component),
        new(SalvagedData, SupplyGroup.Salvage),
    ];

    /// <summary>True for things carried by the hundreds, false for crafted parts.</summary>
    internal static bool IsBulk(SupplyItem supply, GameItemDatabase database) =>
        supply.Id == "AMMO" || (database.GetItem(supply.Id) is { } item && TypeOf(item) == "Substance");

    /// <summary>How many of the item are in the exosuit cargo.</summary>
    internal static int Count(JsonObject playerState, string id) =>
        Stacks(playerState.GetObject(ExosuitLogic.CargoInventoryKey), id).Sum(slot => Math.Max(0, slot.GetInt("Amount")));

    /// <summary>
    /// Sets the total amount of an item in the exosuit cargo: fills stacks that exist, then opens new
    /// ones in empty slots; taking away starts from the last stack.
    /// </summary>
    /// <returns>The total reached, which is lower than asked for when the cargo is full.</returns>
    internal static int SetTotal(JsonObject playerState, string id, int total, GameItemDatabase database)
    {
        var cargo = playerState.GetObject(ExosuitLogic.CargoInventoryKey);
        var slots = cargo?.GetArray("Slots");
        int current = Count(playerState, id);
        if (cargo == null || slots == null || database.GetItem(id) is not { } item) return current;
        int difference = Math.Max(0, total) - current;

        if (difference < 0)
        {
            foreach (var slot in Enumerable.Reverse(Stacks(cargo, id)))
            {
                int amount = Math.Max(0, slot.GetInt("Amount")), taken = Math.Min(amount, -difference);
                difference += taken;
                if (taken < amount) slot.Set("Amount", amount - taken);
                else if (taken > 0) Remove(slots, slot);
                if (difference == 0) break;
            }
            return Count(playerState, id);
        }

        foreach (var slot in Stacks(cargo, id))
        {
            int amount = Math.Max(0, slot.GetInt("Amount")), added = Math.Clamp(slot.GetInt("MaxAmount") - amount, 0, difference);
            if (added > 0) slot.Set("Amount", amount + added);
            difference -= added;
        }

        string type = TypeOf(item);
        int stack = Math.Min(StackLimit, InventoryStackDatabase.GetMaxAmount(item, type, "Personal"));
        foreach (var (x, y) in FreePlaces(cargo))
        {
            if (difference <= 0) break;
            int added = Math.Min(stack, difference);
            slots.Add(UpgradeLogic.NewSlot(id, type, added, stack, x, y));
            difference -= added;
        }
        return Count(playerState, id);
    }

    private static string TypeOf(GameItem item) => InventoryStackDatabase.ResolveSaveInventoryType(item);

    private static List<JsonObject> Stacks(JsonObject? cargo, string id)
    {
        var result = new List<JsonObject>();
        var slots = cargo?.GetArray("Slots");
        for (int i = 0; i < (slots?.Length ?? 0); i++)
            if (slots!.Get(i) is JsonObject slot && InventoryBulkActions.ReadSlotItemId(slot).TrimStart('^') == id) result.Add(slot);
        return result;
    }

    private static void Remove(JsonArray slots, JsonObject slot)
    {
        for (int i = slots.Length - 1; i >= 0; i--)
            if (ReferenceEquals(slots.Get(i), slot)) slots.RemoveAt(i);
    }

    private static List<(int X, int Y)> FreePlaces(JsonObject cargo)
    {
        static (int, int) At(object? o) => o is JsonObject i ? (i.GetInt("X"), i.GetInt("Y")) : (-1, -1);
        var taken = new HashSet<(int, int)>();
        var slots = cargo.GetArray("Slots");
        for (int i = 0; i < (slots?.Length ?? 0); i++) taken.Add(At((slots!.Get(i) as JsonObject)?.GetObject("Index")));
        var valid = cargo.GetArray("ValidSlotIndices");
        return Enumerable.Range(0, valid?.Length ?? 0).Select(i => At(valid!.Get(i)))
            .Where(p => !taken.Contains(p)).OrderBy(p => p.Item2).ThenBy(p => p.Item1).ToList();
    }
}
