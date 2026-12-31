using NMSE.Core;
using NMSE.Data;
using NMSE.Models;
using NMSE.UI.Controls;
using NMSE.UI.Dialogs;

namespace NMSE.UI;

public partial class MainFormResources
{
    private readonly SessionHistory _history = new();
    private readonly System.Windows.Forms.Timer _checkpoint = new() { Interval = 750 };
    private readonly ToolStripButton _stepBack = new() { Padding = new Padding(6, 2, 6, 2) };
    private readonly ToolStripButton _stepForward = new() { Padding = new Padding(6, 2, 6, 2) };
    private readonly ToolStripMenuItem _undoEdit = new();
    private readonly ToolStripMenuItem _redoEdit = new();
    private readonly ToolStripMenuItem _showHistory = new();
    private readonly ToolStripMenuItem _optimize = new();
    private bool _syncingHistory;

    private void InstallEditingCommands(ToolStripMenuItem edit, ToolStripMenuItem tools)
    {
        edit.DropDownItems.AddRange(new ToolStripItem[] { new ToolStripSeparator(), _undoEdit, _redoEdit, _showHistory });
        tools.DropDownItems.Add(_optimize);
        _undoEdit.Click += (_, _) => NavigateHistory(-1);
        _redoEdit.Click += (_, _) => NavigateHistory(1);
        _showHistory.Click += (_, _) => NavigateHistory(0);
        _optimize.Click += (_, _) => Optimize();
        _undoEdit.ShortcutKeyDisplayString = "Ctrl+Z";
        _redoEdit.ShortcutKeyDisplayString = "Ctrl+Y";
        _showHistory.ShortcutKeys = Keys.Control | Keys.Shift | Keys.H;
        _checkpoint.Tick += (_, _) =>
        {
            _checkpoint.Stop();
            if (Form.ActiveForm == this && _tabControl.SelectedIndex != 14) CaptureEdits();
        };
        Disposed += (_, _) => _checkpoint.Dispose();
        UpdateCommands();
    }

    private void UpdateCommands()
    {
        _stepBack.Enabled = _undoEdit.Enabled = _history.Index > 0 || _checkpoint.Enabled;
        _stepForward.Enabled = _redoEdit.Enabled = _history.Index + 1 < _history.Count;
        _showHistory.Enabled = _optimize.Enabled = _currentSaveData != null;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_currentSaveData != null && _tabControl.SelectedIndex != 14 &&
            keyData is (Keys.Control | Keys.Z) or (Keys.Control | Keys.Y) or (Keys.Control | Keys.Shift | Keys.Z))
        {
            Control? focused = ActiveControl;
            while (focused is ContainerControl parent && parent.ActiveControl != null) focused = parent.ActiveControl;
            if (focused is not (TextBoxBase or ComboBox or NumericUpDown) && !_menuStrip.ContainsFocus)
            {
                NavigateHistory(keyData == (Keys.Control | Keys.Z) ? -1 : 1);
                return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void StartHistory()
    {
        _checkpoint.Stop();
        if (_currentSaveData != null) _history.Start(_currentSaveData, UiStrings.Get("history.loaded"));
        UpdateCommands();
    }

    private void RecordEdit(string label)
    {
        _checkpoint.Stop();
        if (_currentSaveData != null) _history.Record(_currentSaveData, label);
        UpdateCommands();
    }

    private bool CaptureEdits()
    {
        if (_currentSaveData == null || !_history.Owns(_currentSaveData) || _syncingHistory || !CheckJsonText()) return false;
        _syncingHistory = true;
        try
        {
            SyncAllPanelData(writeSettings: false);
            RecordEdit(_tabControl.SelectedTab?.Text ?? AppName);
            return true;
        }
        finally { _syncingHistory = false; }
    }

    private void NavigateHistory(int direction)
    {
        ActiveControl = null;
        if (!CaptureEdits() || _currentSaveData == null) return;
        int target = _history.Index + direction;
        if (direction == 0)
        {
            using var dialog = new EditReviewDialog(_history);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            target = dialog.Selected;
        }
        if (target < 0 || target >= _history.Count || target == _history.Index) return;
        _syncingHistory = true;
        try
        {
            _history.Restore(_currentSaveData, target);
            _loadedTabIndices.Clear();
            int active = _tabControl.SelectedIndex;
            LoadPanelForTab(active);
            _loadedTabIndices.Add(active);
            _rawJsonPanel.NotifyDataChanged();
            _hasUnsavedChanges = HasUnsavedEdits();
            _statusLabel.Text = _history.Title(target);
        }
        finally { _syncingHistory = false; UpdateCommands(); }
    }

    private void Optimize()
    {
        if (!CaptureEdits() || _currentSaveData?.GetObject("PlayerStateData") is not { } player) return;
        var tool = UpgradeLogic.ObjectAt(player.GetArray("Multitools"), UpgradeLogic.ActiveToolIndex(player));
        var ship = UpgradeLogic.ObjectAt(player.GetArray("ShipOwnership"), UpgradeLogic.ActiveShipIndex(player));
        var targets = new (string Key, JsonObject? Inventory)[]
        {
            ("overview.character", player.GetObject(ExosuitLogic.TechInventoryKey)),
            ("overview.tool", tool?.GetObject("Store")),
            ("overview.ship", ship?.GetObject("Inventory_TechOnly")),
            ("layout.freighter", player.GetObject("FreighterInventory_TechOnly"))
        };
        using var dialog = new EditReviewDialog(targets, _database);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.LayoutPlan is not { } plan) return;
        plan.Apply();
        if (dialog.Selected == 1 && tool?.GetObject("Store") is { } store)
            player.Set("WeaponInventory", store.DeepClone());
        ApplyToolChanges("layout.applied", plan.Moves.Count);
    }

    private void EditBalance(string field)
    {
        if (!CaptureEdits() || _currentSaveData?.GetObject("PlayerStateData") is not { } player) return;
        var (key, caption) = field switch
        {
            "units" => ("Units", "overview.units"),
            "nanites" => ("Nanites", "overview.nanites"),
            _ => ("Specials", "overview.quicksilver")
        };
        decimal original = MainStatsLogic.ReadRawStatValue(player, key);
        using var dialog = new Form { Text = UiStrings.Get(caption), StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(340, 112), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
        var amount = new NumericUpDown { Maximum = uint.MaxValue, Value = Math.Clamp(original, 0, uint.MaxValue),
            ThousandsSeparator = true, Dock = DockStyle.Top };
        var ok = new AccentButton { Text = UiStrings.Get("editing.apply"), Dock = DockStyle.Bottom, Height = 34, DialogResult = DialogResult.OK };
        dialog.Padding = new Padding(16);
        dialog.Controls.AddRange([amount, ok]);
        dialog.AcceptButton = ok;
        ThemeApplicator.ApplyToDialogForm(dialog);
        if (dialog.ShowDialog(this) != DialogResult.OK || amount.Value == original) return;
        int encoded = unchecked((int)(uint)amount.Value);
        if (player.Get(key) is JsonObject wrapper)
            wrapper.Set(wrapper.Contains("Value") ? "Value" : "value", encoded);
        else player.Set(key, encoded);
        _hasUnsavedChanges = true;
        ReloadLoadedPanels();
        RecordEdit(UiStrings.Get(caption));
    }
}
