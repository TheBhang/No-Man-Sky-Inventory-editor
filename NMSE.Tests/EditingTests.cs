using NMSE.Core;
using NMSE.IO;
using NMSE.Models;

namespace NMSE.Tests;

public class EditingTests
{
    [Fact]
    public void UndoAndRedoKeepRootAndContextAndDiscardOnlyDivergentFuture()
    {
        var save = JsonObject.Parse("""{"BaseContext":{"PlayerStateData":{"Units":10}},"Exact":1.23000000000001,"Seed":"0x1234"}""");
        SaveFileManager.RegisterContextTransforms(save);
        var history = new SessionHistory();
        var original = save.ToString();
        history.Start(save, "load");
        save.GetObject("BaseContext")!.GetObject("PlayerStateData")!.Set("Units", 42);
        history.Record(save, "edit");
        history.Record(save, "duplicate");
        Assert.Equal(2, history.Count);
        history.Restore(save, 0);
        Assert.Equal(original, save.ToString());
        history.Record(save, "unchanged");
        Assert.Equal(2, history.Count);
        history.Restore(save, 1);
        Assert.Equal(42, save.GetObject("BaseContext")!.GetObject("PlayerStateData")!.GetInt("Units"));
        history.Restore(save, 0);
        save.Set("Seed", "new");
        history.Record(save, "branch");
        Assert.Equal("new", history.Read(1).GetString("Seed"));
        history.Start(JsonObject.Parse("{}"), "other");
        Assert.Single(Enumerable.Range(0, history.Count));
        Assert.False(history.Owns(save));
    }

    [Fact]
    public void HistoryKeepsRecentCheckpointsAndBoundsTheCursor()
    {
        var save = JsonObject.Parse("{}");
        var history = new SessionHistory();
        history.Start(save, "first");
        for (int i = 0; i < 50; i++)
        {
            save.Set("Index", i);
            history.Record(save, "update");
        }
        Assert.Equal(31, history.Count);
        history.Restore(save, -1);
        Assert.Equal(49, save.GetInt("Index"));
        history.Restore(save, 0);
        Assert.Equal(19, save.GetInt("Index"));
    }

    private static JsonObject Grid()
    {
        var grid = JsonObject.Parse("""
            {"Width":5,"Height":1,"ValidSlotIndices":[{"X":0,"Y":0},{"X":1,"Y":0},{"X":2,"Y":0},{"X":3,"Y":0},{"X":4,"Y":0}],
            "SpecialSlots":[{"Type":{"InventorySpecialSlotType":"TechBonus"},"Index":{"X":1,"Y":0}},
            {"Type":{"InventorySpecialSlotType":"BlockedByBrokenTech"},"Index":{"X":3,"Y":0}}],"Slots":[]}
            """);
        var slots = grid.GetArray("Slots")!;
        slots.Add(UpgradeLogic.NewSlot("JET1", "Technology", 45, 100, 0, 0));
        slots.Add(UpgradeLogic.NewSlot("UP_JET4#00001", "Technology", -1, 0, 4, 0));
        slots.Add(UpgradeLogic.NewSlot("UNKNOWN", "Technology", 1, 1, 2, 0));
        return grid;
    }

    [Fact]
    public void PreviewIsReadOnlyAndApplyChangesOnlyPositions()
    {
        var grid = Grid();
        string before = grid.ToString();
        var plan = TechLayout.Build(grid)!;
        Assert.Equal(before, grid.ToString());
        Assert.Equal(0, plan.Links);
        Assert.Equal(1, plan.NewLinks);
        Assert.Equal(1, plan.NewBoosts);
        var move = Assert.Single(plan.Moves);
        Assert.Equal(new TechLayout.Cell(1, 0), move.To);
        plan.Apply();
        Assert.Empty(TechLayout.Build(grid)!.Moves);
        move.Slot.GetObject("Index")!.Set("X", move.From.X);
        Assert.Equal(before, grid.ToString());
    }

    [Fact]
    public void DamagedModulesStayInPlaceAndAmbiguousCoordinatesAreRejected()
    {
        var grid = Grid();
        var slots = grid.GetArray("Slots")!;
        slots.GetObject(1)!.Set("DamageFactor", 0.5);
        Assert.DoesNotContain(TechLayout.Build(grid)!.Moves, m => m.From.X == 4);
        slots.GetObject(1)!.GetObject("Index")!.Set("X", 0);
        Assert.Null(TechLayout.Build(grid));
    }
}
