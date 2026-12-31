using NMSE.Core;
using NMSE.Data;
using NMSE.Models;
using NMSE.UI.Controls;

namespace NMSE.UI.Dialogs;

/// <summary>Upgrades the character, a multi-tool and a ship to a chosen level, with a preview of every change.</summary>
internal sealed class UpgradeDialog : Form
{
    private readonly JsonObject _playerState;
    private readonly GameItemDatabase _database;
    private readonly CheckBox _suit;
    private readonly CheckBox _tool;
    private readonly CheckBox _ship;
    private readonly ComboBox _toolList;
    private readonly ComboBox _shipList;
    private readonly RadioButton[] _levels;
    private readonly DataGridView _grid;
    private readonly Label _summary;
    private readonly AccentButton _apply;
    private List<UpgradePlan> _plans = [];
    private int _request;

    /// <param name="target">The only part ticked at first; null ticks all of them.</param>
    internal UpgradeDialog(JsonObject playerState, GameItemDatabase database, UpgradeTarget? target)
    {
        _playerState = playerState;
        _database = database;
        Text = UiStrings.Get("upgrade.title");
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        ClientSize = new Size(880, 660);
        MinimumSize = new Size(720, 520);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;

        var tools = playerState.GetArray("Multitools") is { } t ? MultitoolLogic.BuildToolList(t) : [];
        var ships = playerState.GetArray("ShipOwnership") is { } s ? StarshipLogic.BuildShipList(s) : [];
        _suit = Part("upgrade.part_suit", target is null or UpgradeTarget.Exosuit);
        _tool = Part("upgrade.part_tool", target is null or UpgradeTarget.Multitool);
        _ship = Part("upgrade.part_ship", target is null or UpgradeTarget.Starship);
        _toolList = List(tools, tools.FindIndex(i => i.DataIndex == UpgradeLogic.ActiveToolIndex(playerState)));
        _shipList = List(ships, ships.FindIndex(i => i.DataIndex == UpgradeLogic.ActiveShipIndex(playerState)));
        if (tools.Count == 0) _tool.Enabled = _tool.Checked = false;
        if (ships.Count == 0) _ship.Enabled = _ship.Checked = false;

        var parts = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = new Padding(0, 4, 24, 0) };
        parts.Controls.Add(_suit, 0, 0);
        parts.Controls.Add(_tool, 0, 1);
        parts.Controls.Add(_toolList, 1, 1);
        parts.Controls.Add(_ship, 0, 2);
        parts.Controls.Add(_shipList, 1, 2);

        _levels = Enum.GetValues<UpgradeLevel>().Select(level => new RadioButton
        {
            Text = UiStrings.Get("upgrade.level_" + level.ToString().ToLowerInvariant()),
            Tag = level,
            AutoSize = true,
            Checked = level == UpgradeLevel.Medium,
            Margin = new Padding(3, 4, 3, 4),
        }).ToArray();
        var levels = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 4, 0, 0) };
        levels.Controls.AddRange(_levels);

        var top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(14, 10, 14, 8) };
        top.Controls.Add(Heading("upgrade.what"), 0, 0);
        top.Controls.Add(Heading("upgrade.level"), 1, 0);
        top.Controls.Add(parts, 0, 1);
        top.Controls.Add(levels, 1, 1);

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BorderStyle = BorderStyle.None,
        };
        foreach (var (key, weight) in new[] { ("col_where", 60), ("col_what", 75), ("col_before", 110), ("col_after", 130) })
            _grid.Columns[_grid.Columns.Add(key, UiStrings.Get("upgrade." + key))].FillWeight = weight;

        _summary = new Label { Dock = DockStyle.Bottom, AutoSize = true, MaximumSize = new Size(850, 0), Padding = new Padding(14, 8, 14, 0) };
        _apply = new AccentButton { Text = UiStrings.Get("upgrade.apply"), AutoSize = true, MinimumSize = new Size(150, 32), Enabled = false };
        _apply.Click += (_, _) => Apply();
        var cancel = new Button { Text = UiStrings.Get("common.cancel"), AutoSize = true, MinimumSize = new Size(100, 32), DialogResult = DialogResult.Cancel };
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12, 6, 12, 8) };
        bottom.Controls.Add(cancel);
        bottom.Controls.Add(_apply);

        Controls.Add(_grid);
        Controls.Add(new PresetBar("Upgrade", CapturePreset, RestorePreset));
        Controls.Add(top);
        Controls.Add(_summary);
        Controls.Add(bottom);
        CancelButton = cancel;
        ThemeApplicator.ApplyToDialogForm(this);

        foreach (var box in new[] { _suit, _tool, _ship }) box.CheckedChanged += (_, _) => Preview();
        foreach (var level in _levels) level.CheckedChanged += (_, _) => { if (level.Checked) Preview(); };
        _toolList.SelectedIndexChanged += (_, _) => Preview();
        _shipList.SelectedIndexChanged += (_, _) => Preview();
        Shown += (_, _) => Preview();
    }

    /// <summary>How many changes were made.</summary>
    internal int ChangedCount { get; private set; }

    private bool _restoring;

    private string CapturePreset() => string.Join("|", _levels.First(level => level.Checked).Tag,
        _suit.Checked, _tool.Checked, _ship.Checked);

    private void RestorePreset(string value)
    {
        string[] fields = value.Split('|');
        if (fields.Length != 4 || _levels.FirstOrDefault(l => l.Tag?.ToString() == fields[0]) is not { } level) return;
        _restoring = true;
        try
        {
            level.Checked = true;
            _suit.Checked = fields[1] == "True";
            _tool.Checked = _tool.Enabled && fields[2] == "True";
            _ship.Checked = _ship.Enabled && fields[3] == "True";
        }
        finally { _restoring = false; }
        Preview();
    }

    private static CheckBox Part(string key, bool ticked) =>
        new() { Text = UiStrings.Get(key), Checked = ticked, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 5, 10, 5) };

    private static Label Heading(string key) =>
        new() { Text = UiStrings.Get(key), AutoSize = true, Font = new Font(DefaultFont, FontStyle.Bold), Margin = new Padding(3, 0, 3, 0) };

    private static ComboBox List<T>(List<T> items, int selected) where T : class
    {
        var list = new ComboBox { Width = 230, DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Left, Enabled = items.Count > 0 };
        list.Items.AddRange(items.ToArray<object>());
        if (items.Count > 0) list.SelectedIndex = Math.Max(0, selected);
        return list;
    }

    /// <summary>Works the changes out in the background: the first search for the best modules takes a moment.</summary>
    private async void Preview()
    {
        if (_restoring) return;
        int request = ++_request;
        _apply.Enabled = false;
        _summary.Text = UiStrings.Get("upgrade.working");
        var level = (UpgradeLevel)_levels.First(l => l.Checked).Tag!;
        var wanted = new List<(UpgradeTarget Target, int Index, string Where)>();
        if (_suit.Checked) wanted.Add((UpgradeTarget.Exosuit, 0, _suit.Text));
        if (_tool.Checked && _toolList.SelectedItem is MultitoolLogic.ToolListItem tool) wanted.Add((UpgradeTarget.Multitool, tool.DataIndex, _tool.Text));
        if (_ship.Checked && _shipList.SelectedItem is StarshipLogic.ShipListItem ship) wanted.Add((UpgradeTarget.Starship, ship.DataIndex, _ship.Text));

        try
        {
            var plans = await Task.Run(() => wanted
                .Select(w => (w.Where, Plan: UpgradeLogic.Plan(_playerState, w.Target, w.Index, level, _database)))
                .Where(p => p.Plan != null).ToList());
            if (request != _request || IsDisposed) return; // Something else was picked meanwhile.

            _plans = plans.Select(p => p.Plan!).ToList();
            _grid.Rows.Clear();
            foreach (var (where, plan) in plans)
                foreach (var same in plan!.Changes.GroupBy(c => c)) // Equal modules share one line.
                {
                    var change = same.Key;
                    string times = same.Count() > 1 ? $"{same.Count()}× " : "";
                    _grid.Rows.Add(where, UiStrings.Get("upgrade.kind_" + change.Kind.ToString().ToLowerInvariant()),
                        Show(change.ItemId == null ? change.Before : ItemName(change.Before)),
                        change.ItemId == null ? change.After : times + ItemName(change.ItemId));
                }
            int count = Count();
            _summary.Text = wanted.Count == 0 ? UiStrings.Get("upgrade.nothing_picked")
                : count == 0 ? UiStrings.Get("upgrade.nothing_to_do") : UiStrings.Format("upgrade.summary", count);
            _apply.Enabled = count > 0;
        }
        catch (Exception ex)
        {
            if (request != _request || IsDisposed) return;
            _plans = [];
            _grid.Rows.Clear();
            _summary.Text = UiStrings.Format("upgrade.failed", ex.Message);
        }
    }

    private static string Show(string text) => text.Length == 0 ? "–" : text;

    private int Count() => _plans.Sum(p => p.Changes.Count(c => c.Kind != UpgradeChangeKind.NoRoom));

    private string ItemName(string id)
    {
        if (id.Length == 0 || _database.GetItem(id) is not { } item) return id;
        if (!item.IsProcedural) return item.Name;
        // Modules of every class share one name.
        string cls = item.Quality switch { "Legendary" => "S", "Epic" => "A", "Rare" => "B", "Normal" => "C", _ => "X" };
        return $"{item.Name} ({cls})";
    }

    private void Apply()
    {
        foreach (var plan in _plans) plan.Apply();
        ChangedCount = Count();
        DialogResult = DialogResult.OK;
    }
}
