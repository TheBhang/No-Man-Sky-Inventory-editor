using System.Globalization;
using NMSE.Core;
using NMSE.Core.Utilities;
using System.Drawing.Drawing2D;
using NMSE.Data;
using NMSE.Models;
using NMSE.UI.Controls;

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
    internal event Action? OptimizeRequested;
    internal event Action? HistoryRequested;
    internal event Action<string>? BalanceRequested;
    private readonly Dictionary<string, Emblem> _emblems = [];
    private readonly FlowLayoutPanel _actions;
    private bool _singleColumn;
    private readonly Dictionary<string, Capacity> _meters = [];
    internal event Action? SuppliesRequested;
    internal event Action? SalvagedDataRequested;
    internal event Action? MissionsRequested;

    internal OverviewPanel()
    {
        SuspendLayout();
        AutoScroll = true;
        _title = new Label { AutoSize = true, Margin = new Padding(6, 0, 6, 0) };
        _title.Font = new Font("Segoe UI", 18F, FontStyle.Bold);
        _texts.Add((_title, "overview.title"));
        _subtitle = new Label { AutoSize = true, Margin = new Padding(8, 0, 6, 6) };

        var actions = _actions = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill, Margin = new Padding(6, 6, 6, 8) };
        actions.Controls.Add(Button(new AccentButton(), "overview.upgrade_all", () => UpgradeRequested?.Invoke(null)));
        actions.Controls.Add(Button(new Button(), "overview.supplies", () => SuppliesRequested?.Invoke()));

        actions.Controls.Add(Button(new Button(), "finder.title", () => FindRequested?.Invoke()));

        actions.Controls.Add(Button(new Button(), "layout.title", () => OptimizeRequested?.Invoke()));
        actions.Controls.Add(Button(new Button(), "history.title", () => HistoryRequested?.Invoke()));

        _cards = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(16, 14, 16, 18) };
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
        Resize += (_, _) => ArrangeCards();
        Load += (_, _) => ArrangeCards();
    }

    private void ArrangeCards()
    {
        int width = Math.Max(1, ClientSize.Width - _cards.Padding.Horizontal - LogicalToDeviceUnits(16));
        _actions.MaximumSize = new Size(width, 0);
        _subtitle.MaximumSize = new Size(width, 0);
        bool narrow = width < LogicalToDeviceUnits(664);
        if (_singleColumn == narrow) return;
        _singleColumn = narrow;
        _cards.SuspendLayout();
        var children = _cards.Controls.Cast<Control>().ToArray();
        _cards.Controls.Clear();
        for (int i = 0; i < children.Length; i++)
        {
            _cards.Controls.Add(children[i]);
            _cards.SetColumnSpan(children[i], narrow || i < 3 || i == children.Length - 1 ? 2 : 1);
        }
        _cards.ResumeLayout(true);
    }

    internal void ApplyUiLocalisation()
    {
        foreach (var (control, key) in _texts) control.Text = UiStrings.Get(key);
    }

    internal void LoadData(JsonObject saveData, GameItemDatabase database, IconManager? icons)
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
            ShowLook("overview.tool", tool, tool?.GetArray("Seed"), AppearancePresets.Multitool);
            ShowLook("overview.ship", ship, ship?.GetObject("Resource")?.GetArray("Seed"), AppearancePresets.Starship);

            void ShowLook(string key, JsonObject? owner, JsonArray? seed, string kind)
            {
                string? model = owner?.GetObject("Resource")?.GetString("Filename");
                string? number = seed is { Length: > 1 } ? SeedHelper.NormalizeSeed(seed.Get(1)?.ToString()) : null;
                var preset = AppearancePresets.All.FirstOrDefault(p => p.Kind == kind && number != null &&
                    string.Equals(p.Filename, model, StringComparison.OrdinalIgnoreCase) && SeedHelper.NormalizeSeed(p.Seed) == number);
                var emblem = _emblems[key];
                emblem.Picture = preset == null ? null : icons?.GetIconForItem(preset.ProductId, database);
                emblem.Invalidate();
            }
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

    private void Set(string key, string text)
    {
        var value = _values[key];
        value.Text = text;
        if (value is LinkLabel link) link.LinkColor = link.ActiveLinkColor = SideNavigation.Palette.Accent;
        if (value.Tag is "grade") value.ForeColor = GradeColor(text);
    }

    internal static Color GradeColor(string grade)
    {
        bool dark = ThemeManager.Effective == AppTheme.Dark;
        return grade switch
        {
            "S" => dark ? Color.Gold : Color.DarkGoldenrod,
            "A" => dark ? Color.Plum : Color.DarkOrchid,
            "B" => dark ? Color.LightSkyBlue : Color.RoyalBlue,
            "X" => dark ? Color.Salmon : Color.Firebrick,
            _ => SideNavigation.Palette.SecondaryText
        };
    }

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
        meter.Invalidate();
    }

    private static string Modules(JsonObject? inventory, GameItemDatabase database)
    {
        var counts = UpgradeLogic.CountModules(inventory, database);
        return counts.Count == 0 ? None : string.Join(", ", counts.Select(c => $"{c.Count}× {c.Class}"));
    }

    private Button Button(Button button, string key, Action click)
    {
        button.AutoSize = true;
        button.Padding = new Padding(8, 4, 8, 4);
        button.Cursor = Cursors.Hand;
        button.Margin = new Padding(0, 0, 8, 5);
        button.Click += (_, _) => click();
        _texts.Add((button, key));
        return button;
    }

    private TableLayoutPanel Card(string titleKey, string[] rows, params Button[] buttons)
    {
        var card = new Surface
        {
            Tag = "theme:card", ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill, Padding = new Padding(14, 10, 14, 8), Margin = new Padding(7),
        };
        card.SuspendLayout();
        card.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var title = new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6) };
        title.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        _texts.Add((title, titleKey));
        var heading = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 6) };
        var emblem = new Emblem(titleKey) { Size = new Size(38, 38), Margin = new Padding(0, 0, 10, 0) };
        _emblems[titleKey] = emblem;
        title.Anchor = AnchorStyles.Left;
        title.Margin = Padding.Empty;
        heading.Controls.AddRange([emblem, title]);
        card.Controls.Add(heading, 0, 0);
        card.SetColumnSpan(heading, 2);
        int row = 1;
        foreach (string key in rows)
        {
            var value = new Label { AutoSize = true, Margin = new Padding(0, 3, 0, 3), UseMnemonic = false };
            _values[key] = value;
            if (key is "units" or "nanites" or "quicksilver" or "salvaged")
            {
                value.Dispose();
                var link = new LinkLabel { AutoSize = true, Margin = new Padding(0, 3, 0, 3), LinkBehavior = LinkBehavior.HoverUnderline };
                link.LinkClicked += (_, _) =>
                {
                    if (key == "salvaged") SalvagedDataRequested?.Invoke();
                    else BalanceRequested?.Invoke(key);
                };
                _values[key] = value = link;
                value.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            }
            if (key is "ship_class" or "tool_class") value.Tag = "grade";
            if (rows.Length > 1)
            {
                var caption = new Label { AutoSize = true, Margin = new Padding(0, 3, 10, 3) };
                _texts.Add((caption, "overview." + key));
                card.Controls.Add(caption, 0, row);
                card.Controls.Add(value, 1, row++);
                if (key.EndsWith("_tech", StringComparison.Ordinal) || key.EndsWith("_cargo", StringComparison.Ordinal))
                {
                    var meter = new Capacity { Height = 6, Dock = DockStyle.Top, Margin = new Padding(0, 0, 12, 4) };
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

    private sealed class Surface : TableLayoutPanel
    {
        public Surface() { DoubleBuffered = true; ResizeRedraw = true; }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var palette = SideNavigation.Palette;
            e.Graphics.Clear(palette.Background);
            int radius = LogicalToDeviceUnits(12);
            if (Width <= 2 * radius || Height <= 2 * radius) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var shape = new GraphicsPath();
            shape.AddRoundedRectangle(Rectangle.Inflate(ClientRectangle, -1, -1), new Size(radius, radius));
            using var fill = new SolidBrush(palette.CardBackground);
            using var line = new Pen(palette.GridLineColor);
            e.Graphics.FillPath(fill, shape);
            e.Graphics.DrawPath(line, shape);
        }
    }

    private sealed class Emblem(string key) : Control
    {
        internal Image? Picture;
        protected override void OnPaint(PaintEventArgs e)
        {
            var palette = SideNavigation.Palette;
            var graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(palette.CardBackground);
            using var tint = new SolidBrush(Color.FromArgb(28, palette.Accent));
            graphics.FillEllipse(tint, ClientRectangle);
            if (Picture != null)
            {
                graphics.DrawImage(Picture, ClientRectangle);
                return;
            }
            string glyph = key switch
            {
                "overview.character" => "\uE77B", "overview.money" => "\uE8C7",
                "overview.ship" => "\uE709", "overview.tool" => "\uE90F", _ => "\uE9D5"
            };
            using var icons = new Font("Segoe MDL2 Assets", 14);
            TextRenderer.DrawText(graphics, glyph, icons, ClientRectangle, palette.Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    private sealed class Capacity : Control
    {
        internal int Maximum;
        internal int Value;
        public Capacity() { DoubleBuffered = true; ResizeRedraw = true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var palette = SideNavigation.Palette;
            e.Graphics.Clear(palette.GridLineColor);
            if (Maximum <= 0 || Width < 1) return;
            using var fill = new SolidBrush(Value == Maximum ? palette.WarningOrange : palette.Accent);
            e.Graphics.FillRectangle(fill, 0, 0, Width * Value / Maximum, Height);
        }
    }
}
