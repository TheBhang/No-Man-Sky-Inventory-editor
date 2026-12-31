using System.Globalization;
using NMSE.Core;
using NMSE.Data;
using NMSE.Models;
using NMSE.UI.Controls;

namespace NMSE.UI.Dialogs;

/// <summary>Tops up fuel, ammunition, materials and parts in the exosuit cargo to chosen amounts.</summary>
internal sealed class SuppliesDialog : Form
{
    private const int MaxAmount = 99999;
    private readonly JsonObject _playerState;
    private readonly GameItemDatabase _database;
    private readonly DataGridView _grid;
    private readonly NumericUpDown _bulk;
    private readonly NumericUpDown _parts;
    private readonly CheckBox _recharge;

    internal SuppliesDialog(JsonObject playerState, GameItemDatabase database)
    {
        _playerState = playerState;
        _database = database;
        Text = UiStrings.Get("supplies.title");
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        ClientSize = new Size(700, 680);
        MinimumSize = new Size(600, 460);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;

        var hint = new Label { Dock = DockStyle.Top, AutoSize = true, MaximumSize = new Size(690, 0), Text = UiStrings.Get("supplies.hint"), Padding = new Padding(14, 10, 14, 4) };
        _bulk = new NumericUpDown { Maximum = MaxAmount, Value = 2000, Increment = 500, Width = 90, ThousandsSeparator = true };
        _parts = new NumericUpDown { Maximum = MaxAmount, Value = 20, Increment = 5, Width = 90, ThousandsSeparator = true };
        var amounts = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12, 4, 12, 8) };
        amounts.Controls.AddRange([Caption("supplies.amount_bulk"), _bulk, Caption("supplies.amount_parts"), _parts]);

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.CellSelect, EditMode = DataGridViewEditMode.EditOnEnter,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BorderStyle = BorderStyle.None,
        };
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "", FillWeight = 14 });
        foreach (var (key, weight) in new[] { ("col_group", 60), ("col_item", 90), ("col_have", 45), ("col_target", 45) })
            _grid.Columns[_grid.Columns.Add(key, UiStrings.Get("supplies." + key))].FillWeight = weight;
        for (int i = 1; i <= 3; i++) _grid.Columns[i].ReadOnly = true;
        foreach (var supply in SuppliesLogic.Items)
        {
            if (database.GetItem(supply.Id) is not { } item) continue;
            int row = _grid.Rows.Add(supply.Group != SupplyGroup.Salvage, UiStrings.Get("supplies.group_" + supply.Group.ToString().ToLowerInvariant()),
                item.Name, SuppliesLogic.Count(playerState, supply.Id), 0);
            _grid.Rows[row].Tag = supply;
        }
        SetTargets(true);
        SetTargets(false);
        _bulk.ValueChanged += (_, _) => SetTargets(true);
        _parts.ValueChanged += (_, _) => SetTargets(false);
        _grid.CellValidating += (_, e) =>
        {
            if (e.ColumnIndex != 4 || Parse(e.FormattedValue) != null) return;
            _grid.CancelEdit(); // Not a number: the last amount comes back.
        };
        _grid.CellValueChanged += (_, e) => { if (e is { ColumnIndex: 4, RowIndex: >= 0 } && _grid.IsCurrentCellInEditMode) _grid.Rows[e.RowIndex].Cells[0].Value = true; };

        _recharge = new CheckBox { Dock = DockStyle.Bottom, AutoSize = true, Checked = true, Text = UiStrings.Get("supplies.recharge"), Padding = new Padding(14, 8, 14, 0) };
        var apply = new AccentButton { Text = UiStrings.Get("supplies.apply"), AutoSize = true, MinimumSize = new Size(130, 32) };
        apply.Click += (_, _) => Apply();
        var cancel = new Button { Text = UiStrings.Get("common.cancel"), AutoSize = true, MinimumSize = new Size(100, 32), DialogResult = DialogResult.Cancel };
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12, 6, 12, 8) };
        bottom.Controls.Add(cancel);
        bottom.Controls.Add(apply);

        Controls.Add(_grid);
        Controls.Add(new PresetBar("Supplies", CapturePreset, RestorePreset));
        Controls.Add(amounts);
        Controls.Add(hint);
        Controls.Add(_recharge);
        Controls.Add(bottom);
        CancelButton = cancel;
        ThemeApplicator.ApplyToDialogForm(this);
    }

    /// <summary>How many kinds of items were topped up and technologies recharged.</summary>
    internal int ChangedCount { get; private set; }

    private static Label Caption(string key) =>
        new() { Text = UiStrings.Get(key), AutoSize = true, Margin = new Padding(3, 6, 4, 0) };

    private static int? Parse(object? value) =>
        int.TryParse(string.Concat((value?.ToString() ?? "").Where(c => !char.IsWhiteSpace(c))), NumberStyles.Integer | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out int number) && number is >= 0 and <= MaxAmount ? number : null;

    private string CapturePreset()
    {
        _grid.EndEdit();
        var values = new JsonObject();
        values.Set("Recharge", _recharge.Checked);
        foreach (DataGridViewRow row in _grid.Rows)
            if (row.Cells[0].Value is true && Parse(row.Cells[4].Value) is { } amount)
                values.Set(((SupplyItem)row.Tag!).Id, amount);
        return values.ToString();
    }

    private void RestorePreset(string text)
    {
        JsonObject values;
        try { values = JsonObject.Parse(text); }
        catch (JsonException ex) { MessageBox.Show(this, ex.Message, Text); return; }
        _grid.EndEdit();
        _recharge.Checked = values.Get("Recharge") is true;
        foreach (DataGridViewRow row in _grid.Rows)
        {
            int? amount = Parse(values.Get(((SupplyItem)row.Tag!).Id));
            if (amount.HasValue) row.Cells[4].Value = amount.Value;
            row.Cells[0].Value = amount.HasValue;
        }
    }

    private void SetTargets(bool bulk)
    {
        foreach (DataGridViewRow row in _grid.Rows)
            if (SuppliesLogic.IsBulk((SupplyItem)row.Tag!, _database) == bulk)
                row.Cells[4].Value = (int)(bulk ? _bulk : _parts).Value;
    }

    private void Apply()
    {
        _grid.EndEdit();
        var missing = new List<string>();
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.Cells[0].Value is not true || Parse(row.Cells[4].Value) is not { } target) continue;
            string id = ((SupplyItem)row.Tag!).Id;
            int before = SuppliesLogic.Count(_playerState, id);
            if (before >= target) continue; // Topping up never takes anything away.
            int reached = SuppliesLogic.SetTotal(_playerState, id, target, _database);
            if (reached > before) ChangedCount++;
            if (reached < target) missing.Add($"{row.Cells[2].Value}: {reached} / {target}");
        }
        if (_recharge.Checked) ChangedCount += InventoryBulkActions.RechargeAllTechnology(_playerState, _database);
        if (missing.Count > 0)
            MessageBox.Show(this, UiStrings.Format("supplies.full", string.Join("\n", missing)), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        DialogResult = DialogResult.OK;
    }
}
