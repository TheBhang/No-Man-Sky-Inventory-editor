using System.Globalization;
using NMSE.Core;
using NMSE.Data;
using NMSE.Models;
using NMSE.UI.Controls;
using NMSE.UI.Util;

namespace NMSE.UI.Panels;

/// <summary>First page: what the loaded save contains, with shortcuts to the pages where it is edited.</summary>
internal sealed class OverviewPanel : UserControl
{
    private readonly List<(Control Control, string Key)> _texts = [];
    private readonly Dictionary<string, Label> _values = [];
    private readonly Label _title;
    private readonly Label _subtitle;
    private readonly TableLayoutPanel _cards;

    /// <summary>Asks for the page with the given index.</summary>
    internal event Action<int>? PageRequested;
    /// <summary>Asks for the upgrade dialog; null means all parts.</summary>
    internal event Action<UpgradeTarget?>? UpgradeRequested;
    internal event Action? FindRequested;
    private readonly Dictionary<string, ProgressBar> _meters = [];
    internal event Action? SuppliesRequested;
    internal event Action? SalvagedDataRequested;
    internal event Action? MissionsRequested;

    internal OverviewPanel()
    {
        SuspendLayout();
        AutoScroll = true;
        _title = new Label { AutoSize = true, Margin = new Padding(6, 0, 6, 0) };
        FontManager.ApplyHeadingFont(_title, 16F);
        _texts.Add((_title, "overview.title"));
        _subtitle = new Label { AutoSize = true, Margin = new Padding(8, 0, 6, 6) };

        var actions = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(4, 0, 0, 8) };
        actions.Controls.Add(Button(new AccentButton(), "overview.upgrade_all", () => UpgradeRequested?.Invoke(null)));
        actions.Controls.Add(Button(new Button(), "overview.supplies", () => SuppliesRequested?.Invoke()));

        actions.Controls.Add(Button(new Button(), "finder.title", () => FindRequested?.Invoke()));

        _cards = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(10, 10, 10, 10) };
        _cards.SuspendLayout();
        _cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        foreach (var head in new Control[] { _title, _subtitle, actions })
        {
            _cards.Controls.Add(head);
            _cards.SetColumnSpan(head, 2);
        }
        _cards.Controls.Add(Card("overview.character", ["suit_tech", "suit_modules", "suit_cargo"],
            Button(new Button(), "overview.edit", () => PageRequested?.Invoke(1)),
            Button(new Button(), "overview.upgrade", () => UpgradeRequested?.Invoke(UpgradeTarget.Exosuit))));
        _cards.Controls.Add(Card("overview.money", ["units", "nanites", "quicksilver", "salvaged"],
            Button(new Button(), "overview.edit", () => PageRequested?.Invoke(0)),
            Button(new Button(), "overview.change_salvaged", () => SalvagedDataRequested?.Invoke())));
        _cards.Controls.Add(Card("overview.tool", ["tool_name", "tool_class", "tool_tech", "tool_modules"],
            Button(new Button(), "overview.edit", () => PageRequested?.Invoke(2)),
            Button(new Button(), "overview.upgrade", () => UpgradeRequested?.Invoke(UpgradeTarget.Multitool))));
        _cards.Controls.Add(Card("overview.ship", ["ship_name", "ship_class", "ship_tech", "ship_modules", "ship_cargo"],
            Button(new Button(), "overview.edit", () => PageRequested?.Invoke(3)),
            Button(new Button(), "overview.upgrade", () => UpgradeRequested?.Invoke(UpgradeTarget.Starship))));
        var missions = Card("overview.missions", ["missions"],
            Button(new Button(), "overview.edit_missions", () => MissionsRequested?.Invoke()));
        _cards.Controls.Add(missions);
        _cards.SetColumnSpan(missions, 2);
        _cards.ResumeLayout(false);
        Controls.Add(_cards);
        ResumeLayout(false);
    }

    internal void ApplyUiLocalisation()
    {
        foreach (var (control, key) in _texts) control.Text = UiStrings.Get(key);
    }

    internal void LoadData(JsonObject saveData, GameItemDatabase database)
    {
        if (saveData.GetObject("PlayerStateData") is not { } player) return;
        _cards.SuspendLayout();
        try
        {
            var common = saveData.GetObject("CommonStateData");
            var time = TimeSpan.FromSeconds(common?.Get("TotalPlayTime") is int seconds ? seconds : 0);
            string name = common?.Get("SaveName") as string ?? "";
            _subtitle.Text = UiStrings.Format("overview.subtitle", name.Length > 0 ? name : UiStrings.Get("overview.unnamed"), (int)time.TotalHours, time.Minutes)
                + (player.Get("SaveSummary") is string { Length: > 0 } summary ? " · " + summary : "");

            var suit = player.GetObject(ExosuitLogic.TechInventoryKey);
            SetSlots("suit_tech", suit);
            Set("suit_modules", Modules(suit, database));
            SetSlots("suit_cargo", player.GetObject(ExosuitLogic.CargoInventoryKey));

            Set("units", Number(MainStatsLogic.ReadRawStatValue(player, "Units")));
            Set("nanites", Number(MainStatsLogic.ReadRawStatValue(player, "Nanites")));
            Set("quicksilver", Number(MainStatsLogic.ReadRawStatValue(player, "Specials")));
            Set("salvaged", Number(SuppliesLogic.Count(player, SuppliesLogic.SalvagedData)));

            var tools = player.GetArray("Multitools");
            int toolIndex = UpgradeLogic.ActiveToolIndex(player);
            var tool = UpgradeLogic.ObjectAt(tools, toolIndex);
            var store = tool?.GetObject("Store");
            Set("tool_name", tool == null || tools == null ? None : MultitoolLogic.BuildToolList(tools).Find(t => t.DataIndex == toolIndex)?.DisplayName ?? None);
            Set("tool_class", Class(store));
            SetSlots("tool_tech", store);
            Set("tool_modules", Modules(store, database));

            var ship = UpgradeLogic.ObjectAt(player.GetArray("ShipOwnership"), UpgradeLogic.ActiveShipIndex(player));
            var shipTech = ship?.GetObject("Inventory_TechOnly");
            string type = StarshipLogic.GetLocalisedShipTypeName(StarshipLogic.LookupShipTypeName(ship?.GetObject("Resource")?.GetString("Filename") ?? ""));
            Set("ship_name", ship == null ? None : ship.Get("Name") is string { Length: > 0 } shipName ? $"{shipName} ({type})" : type);
            Set("ship_class", Class(ship?.GetObject("Inventory")));
            SetSlots("ship_tech", shipTech);
            Set("ship_modules", Modules(shipTech, database));
            SetSlots("ship_cargo", ship?.GetObject("Inventory"));

            var started = MissionLogic.Lines
                .Where(l => MissionLogic.IsStarted(player, l) && MissionLogic.CountDone(player, l) < l.Steps.Length)
                .Select(l => $"{l.Title}: {MissionLogic.CountDone(player, l)} / {l.Steps.Length}").ToList();
            Set("missions", started.Count > 0 ? string.Join("\n", started) : UiStrings.Get("overview.no_missions"));
        }
        finally { _cards.ResumeLayout(true); }
    }

    private const string None = "–";

    private void Set(string key, string text) => _values[key].Text = text;

    private static string Number(decimal value) => value.ToString("N0", CultureInfo.CurrentCulture);

    private static string Class(JsonObject? inventory) => inventory?.GetObject("Class")?.GetString("InventoryClass") ?? None;

    private void SetSlots(string key, JsonObject? inventory)
    {
        int used = inventory?.GetArray("Slots")?.Length ?? 0;
        int capacity = inventory?.GetArray("ValidSlotIndices")?.Length ?? 0;
        Set(key, inventory == null ? None : UiStrings.Format("overview.slots", used, capacity));
        var meter = _meters[key];
        meter.Visible = capacity > 0;
        meter.Maximum = Math.Max(1, capacity);
        meter.Value = Math.Min(used, meter.Maximum);
    }

    private static string Modules(JsonObject? inventory, GameItemDatabase database)
    {
        var counts = UpgradeLogic.CountModules(inventory, database);
        return counts.Count == 0 ? None : string.Join(", ", counts.Select(c => $"{c.Count}× {c.Class}"));
    }

    private Button Button(Button button, string key, Action click)
    {
        button.AutoSize = true;
        button.Padding = new Padding(8, 3, 8, 3);
        button.Margin = new Padding(0, 0, 8, 0);
        button.Click += (_, _) => click();
        _texts.Add((button, key));
        return button;
    }

    private TableLayoutPanel Card(string titleKey, string[] rows, params Button[] buttons)
    {
        var card = new TableLayoutPanel
        {
            Tag = "theme:card", ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill, Padding = new Padding(14, 10, 14, 12), Margin = new Padding(6),
        };
        card.SuspendLayout();
        card.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var title = new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6) };
        FontManager.ApplyFont(title, 11F, FontStyle.Bold);
        _texts.Add((title, titleKey));
        card.Controls.Add(title, 0, 0);
        card.SetColumnSpan(title, 2);
        int row = 1;
        foreach (string key in rows)
        {
            var value = new Label { AutoSize = true, Margin = new Padding(0, 3, 0, 3), UseMnemonic = false };
            _values[key] = value;
            if (rows.Length > 1)
            {
                var caption = new Label { AutoSize = true, Margin = new Padding(0, 3, 18, 3) };
                _texts.Add((caption, "overview." + key));
                card.Controls.Add(caption, 0, row);
                card.Controls.Add(value, 1, row++);
                if (key.EndsWith("_tech", StringComparison.Ordinal) || key.EndsWith("_cargo", StringComparison.Ordinal))
                {
                    var meter = new ProgressBar { Height = 6, Dock = DockStyle.Top, Margin = new Padding(0, 0, 12, 4) };
                    _meters.Add(key, meter);
                    card.Controls.Add(meter, 1, row++);
                }
            }
            else
            {
                card.Controls.Add(value, 0, row++);
                card.SetColumnSpan(value, 2);
            }
        }
        var bar = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 10, 0, 0), Anchor = AnchorStyles.Left | AnchorStyles.Bottom };
        bar.Controls.AddRange(buttons);
        card.Controls.Add(bar, 0, row);
        card.SetColumnSpan(bar, 2);
        card.RowStyles.Clear();
        for (int i = 0; i < row; i++) card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // Buttons line up along the bottom edge.
        card.ResumeLayout(false);
        return card;
    }
}
