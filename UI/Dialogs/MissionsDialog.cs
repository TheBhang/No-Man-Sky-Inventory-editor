using NMSE.Core;
using NMSE.Data;
using NMSE.Models;

namespace NMSE.UI.Dialogs;

/// <summary>Finishes or resets quest lines. Changes stay in memory until the save is written.</summary>
internal sealed class MissionsDialog : Form
{
    private readonly JsonObject _playerState;
    private readonly DataGridView _grid;
    private readonly Button _finish;
    private readonly Button _reset;

    internal MissionsDialog(JsonObject playerState)
    {
        _playerState = playerState;
        Text = UiStrings.Get("missions.title");
        Size = new Size(760, 480);
        MinimumSize = new Size(560, 360);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;

        var hint = new Label
        {
            Text = UiStrings.Get("missions.hint"),
            Dock = DockStyle.Top,
            Height = 92,
            Padding = new Padding(10)
        };
        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            MultiSelect = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        _grid.Columns.Add("line", UiStrings.Get("missions.col_line"));
        _grid.Columns.Add("done", UiStrings.Get("missions.col_done"));
        _grid.Columns.Add("note", UiStrings.Get("missions.col_note"));
        _grid.Columns[1].FillWeight = 50;
        _grid.Columns[2].FillWeight = 130;
        foreach (var line in MissionLogic.Lines) _grid.Rows.Add(line.Title, "", "");

        _finish = new Button { Text = UiStrings.Get("missions.finish"), AutoSize = true };
        _reset = new Button { Text = UiStrings.Get("missions.reset"), AutoSize = true };
        var close = new Button { Text = UiStrings.Get("common.close"), DialogResult = DialogResult.OK, AutoSize = true };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8)
        };
        buttons.Controls.AddRange([close, _reset, _finish]);
        _finish.Click += (_, _) => Apply("missions.confirm_finish", MissionLogic.Finish);
        _reset.Click += (_, _) => Apply("missions.confirm_reset", MissionLogic.Reset);
        _grid.SelectionChanged += (_, _) => UpdateButtons();

        Controls.Add(_grid);
        Controls.Add(hint);
        Controls.Add(buttons);
        CancelButton = close;
        ThemeApplicator.ApplyToDialogForm(this);
        UpdateRows();
    }

    /// <summary>How many missions were changed.</summary>
    internal int ChangedCount { get; private set; }

    private MissionLine? Selected => _grid.CurrentRow is { } row ? MissionLogic.Lines[row.Index] : null;

    private void Apply(string question, Func<JsonObject, MissionLine, int> change)
    {
        if (Selected is not { } line) return;
        if (MessageBox.Show(this, UiStrings.Format(question, line.Title), Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;
        ChangedCount += change(_playerState, line);
        UpdateRows();
    }

    private void UpdateRows()
    {
        for (int i = 0; i < MissionLogic.Lines.Length; i++)
        {
            var line = MissionLogic.Lines[i];
            var missing = MissionLogic.MissingRequirements(_playerState, line);
            _grid.Rows[i].Cells[1].Value = $"{MissionLogic.CountDone(_playerState, line)} / {line.Steps.Length}";
            _grid.Rows[i].Cells[2].Value = MissionLogic.IsLocked(_playerState, line)
                ? UiStrings.Get("missions.locked")
                : missing.Count > 0
                    ? UiStrings.Format("missions.requires", string.Join(", ", missing.Select(l => l.Title)))
                    : "";
        }
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        bool usable = Selected is { } line && !MissionLogic.IsLocked(_playerState, line);
        _finish.Enabled = usable && MissionLogic.MissingRequirements(_playerState, Selected!).Count == 0
            && MissionLogic.CountDone(_playerState, Selected!) < Selected!.Steps.Length;
        _reset.Enabled = usable && MissionLogic.IsStarted(_playerState, Selected!);
    }
}
