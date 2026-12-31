using NMSE.Data;
using NMSE.Models;

namespace NMSE.Core;

internal static class TechLayout
{
    internal readonly record struct Cell(int X, int Y)
    {
        public override string ToString() => $"{X + 1}, {Y + 1}";
    }

    internal record Move(JsonObject Slot, string Id, Cell From, Cell To, bool Charged);
    internal record Plan(int Links, int NewLinks, int Boosts, int NewBoosts, List<Move> Moves)
    {
        internal void Apply()
        {
            foreach (var move in Moves)
            {
                var index = move.Slot.GetObject("Index")!;
                index.Set("X", move.To.X);
                index.Set("Y", move.To.Y);
            }
        }
    }

    private record Module(JsonObject Slot, string Id, int Group, Cell Start);

    private static Cell? Position(JsonObject? index) =>
        index?.Get("X") is int x && index.Get("Y") is int y && x >= 0 && y >= 0 ? new(x, y) : null;

    internal static Plan? Build(JsonObject inventory)
    {
        if (inventory.GetArray("ValidSlotIndices") is not { Length: > 0 and <= 200 } valid ||
            inventory.GetArray("Slots") is not { } slots) return null;
        var available = new HashSet<Cell>();
        var boosted = new HashSet<Cell>();
        for (int i = 0; i < valid.Length; i++)
        {
            if (Position(valid.Get(i) as JsonObject) is not { } cell || !available.Add(cell)) return null;
            if (inventory.Get("Width") is int width && cell.X >= width ||
                inventory.Get("Height") is int height && cell.Y >= height) return null;
        }
        if (inventory.GetArray("SpecialSlots") is { } special)
        {
            for (int i = 0; i < special.Length; i++)
            {
                if (special.Get(i) is not JsonObject entry || Position(entry.GetObject("Index")) is not { } cell) return null;
                if (entry.GetObject("Type")?.GetString("InventorySpecialSlotType") == "TechBonus") boosted.Add(cell);
                else available.Remove(cell);
            }
        }

        var modules = new Dictionary<Cell, Module>();
        var seen = new HashSet<Cell>();
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots.Get(i) is not JsonObject slot || Position(slot.GetObject("Index")) is not { } cell ||
                !seen.Add(cell)) return null;
            string id = InventoryBulkActions.ReadSlotItemId(slot).TrimStart('^');
            int group = TechAdjacencyDatabase.GetAdjacencyInfo(id)?.BaseStatType ?? 0;
            if (group == 0 || slot.GetObject("Type")?.GetString("InventoryType") != "Technology" ||
                slot.Get("FullyInstalled") is false || slot.Get("DamageFactor") != null && slot.GetDouble("DamageFactor") > 0)
            {
                available.Remove(cell);
                continue;
            }
            if (!available.Contains(cell)) continue;
            modules.Add(cell, new(slot, id, group, cell));
        }

        var cells = available.OrderBy(c => c.Y).ThenBy(c => c.X).ToArray();
        var board = cells.Select(c => modules.GetValueOrDefault(c)).ToArray();
        var bonus = cells.Select(boosted.Contains).ToArray();
        var neighbors = cells.Select(c => Enumerable.Range(0, cells.Length)
            .Where(i => Math.Abs((long)c.X - cells[i].X) + Math.Abs((long)c.Y - cells[i].Y) == 1).ToArray()).ToArray();

        int Links(int i, int skip, Module? module)
        {
            if (module == null) return 0;
            int count = 0;
            foreach (int j in neighbors[i])
                if (j != skip && board[j]?.Group == module.Group) count++;
            return count;
        }

        int links = Enumerable.Range(0, cells.Length).Sum(i => Links(i, -1, board[i])) / 2;
        int boosts = modules.Keys.Count(boosted.Contains);
        int startLinks = links, startBoosts = boosts;

        // A swap preserves the mutual edge. Only the other edges of the two cells can change.
        while (true)
        {
            int bestLinks = 0, bestBoosts = 0, left = -1, right = -1;
            for (int i = 0; i < board.Length; i++)
            for (int j = i + 1; j < board.Length; j++)
            {
                var a = board[i];
                var b = board[j];
                if (a?.Group == b?.Group) continue;
                int gain = Links(i, j, b) + Links(j, i, a) - Links(i, j, a) - Links(j, i, b);
                int extra = (bonus[i] == bonus[j] || a != null && b != null) ? 0
                    : (bonus[i] == (a == null) ? 1 : -1);
                if (extra < 0 || gain < 0 || gain * 2 + extra <= bestLinks * 2 + bestBoosts) continue;
                (bestLinks, bestBoosts, left, right) = (gain, extra, i, j);
            }
            if (left < 0) break;
            (board[left], board[right]) = (board[right], board[left]);
            links += bestLinks;
            boosts += bestBoosts;
        }
        var moves = new List<Move>();
        for (int i = 0; i < board.Length; i++)
            if (board[i] is { } module && module.Start != cells[i])
                moves.Add(new(module.Slot, module.Id, module.Start, cells[i], bonus[i]));
        return new(startLinks, links, startBoosts, boosts, moves);
    }
}
