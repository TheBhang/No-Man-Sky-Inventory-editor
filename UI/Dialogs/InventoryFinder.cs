using NMSE.Core;
using NMSE.Data;
using NMSE.Models;

namespace NMSE.UI.Dialogs;

internal sealed class InventoryFinder : Form
{
    private sealed record Entry(string Item, string Id, string Location, int Amount, string Slot, string Issue);

    internal InventoryFinder(JsonObject player, GameItemDatabase database)
    {
        Text = UiStrings.Get("finder.title");
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(920, 580);
        MinimumSize = new Size(620, 360);
        var search = new TextBox { Dock = DockStyle.Top, PlaceholderText = Text };
        var issues = new CheckBox { Dock = DockStyle.Top, Text = UiStrings.Get("finder.issues"), AutoSize = true };
        var table = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
            AllowUserToDeleteRows = false, RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect
        };
        var summary = new Label { Dock = DockStyle.Bottom, AutoSize = true };
        Padding = new Padding(14);
        Controls.AddRange([table, issues, search, summary]);
        var entries = new List<Entry>();
        foreach (var (location, inventory) in Inventories(player))
        {
            if (inventory.GetArray("Slots") is not { } slots) continue;
            var occupied = new HashSet<(int, int)>();
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots.Get(i) is not JsonObject slot) continue;
                string id = InventoryBulkActions.ReadSlotItemId(slot).TrimStart('^');
                var index = slot.GetObject("Index");
                int x = index?.Get("X") as int? ?? -1;
                int y = index?.Get("Y") as int? ?? -1;
                int amount = slot.Get("Amount") as int? ?? 0;
                int max = slot.Get("MaxAmount") as int? ?? 0;
                // A procedural, uncharged upgrade stores -1 instead of a stack count.
                if (amount == -1 && max <= 0 && id.Contains('#') &&
                    slot.GetObject("Type")?.Get("InventoryType") as string == "Technology") amount = 1;
                string issue = x < 0 || y < 0 ? UiStrings.Get("finder.slot")
                    : !occupied.Add((x, y)) ? UiStrings.Get("finder.duplicate")
                    : amount < 0 || (max > 0 && amount > max) ? UiStrings.Get("finder.amount")
                    : id.Length == 0 ? "ID" : "";
                string name = id.Length == 0 ? "—" : database.GetItem(id)?.Name ?? database.GetItem(id.Split('#')[0])?.Name ?? id;
                entries.Add(new(name, id, location, amount, $"{x + 1}, {y + 1}", issue));
            }
        }

        void Filter()
        {
            string query = search.Text.Trim();
            bool Matches(string value) => value.Contains(query, StringComparison.OrdinalIgnoreCase);
            var results = entries.Where(row => (!issues.Checked || row.Issue.Length > 0)
                && (Matches(row.Item) || Matches(row.Id) || Matches(row.Location))).ToList();
            table.DataSource = results;
            foreach (DataGridViewColumn column in table.Columns)
                column.HeaderText = column.Name == "Id" ? "ID" : UiStrings.Get("finder." + column.Name.ToLowerInvariant());
            summary.Text = $"{results.Count} / {entries.Count}    ·    {UiStrings.Get("finder.amount")}  {results.Sum(row => (long)row.Amount):N0}";
        }
        search.TextChanged += (_, _) => Filter();
        issues.CheckedChanged += (_, _) => Filter();
        Filter();
        ThemeApplicator.ApplyToDialogForm(this);
        Shown += (_, _) => search.Focus();
    }

    private static IEnumerable<(string, JsonObject)> Inventories(JsonObject player)
    {
        foreach (string key in new[] { ExosuitLogic.CargoInventoryKey, ExosuitLogic.TechInventoryKey,
            "FreighterInventory", "FreighterInventory_TechOnly" }.Concat(BaseLogic.ChestInventoryKeys)
            .Concat(BaseLogic.StorageInventories.Select(storage => storage.Item1)).Distinct())
            if (player.GetObject(key) is { } inventory) yield return (key, inventory);

        foreach (string group in new[] { "ShipOwnership", "Multitools", "VehicleOwnership" })
        {
            if (player.GetArray(group) is not { } owners) continue;
            for (int i = 0; i < owners.Length; i++)
            {
                if (owners.Get(i) is not JsonObject owner) continue;
                string label = owner.GetString("Name") is { Length: > 0 } name ? name : $"{group} {i + 1}";
                foreach (string key in new[] { "Inventory", "Inventory_TechOnly", "Store" })
                    if (owner.GetObject(key) is { } inventory) yield return ($"{label} · {key}", inventory);
            }
        }
    }
}
