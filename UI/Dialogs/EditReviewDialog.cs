using NMSE.Core;
using NMSE.Data;
using NMSE.Models;
using NMSE.UI.Controls;

namespace NMSE.UI.Dialogs;

internal sealed class EditReviewDialog : Form
{
    private readonly ComboBox _choice = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label _summary = new() { Dock = DockStyle.Top, AutoSize = true, Padding = new(0, 14, 0, 12) };
    private readonly DataGridView _table = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BorderStyle = BorderStyle.None
    };
    private readonly AccentButton _apply = new() { AutoSize = true, Padding = new(14, 6, 14, 6), DialogResult = DialogResult.OK };
    internal int Selected => _choice.SelectedIndex;
    internal TechLayout.Plan? LayoutPlan { get; private set; }

    private EditReviewDialog(string title, string column, string action)
    {
        Text = UiStrings.Get(title);
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(840, 540);
        MinimumSize = new Size(580, 360);
        Padding = new Padding(20);
        _apply.Text = UiStrings.Get(action);
        var cancel = new Button { AutoSize = true, Padding = _apply.Padding, Text = UiStrings.Get("common.cancel"), DialogResult = DialogResult.Cancel };
        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 12, 0, 0) };
        footer.Controls.AddRange([_apply, cancel]);
        CancelButton = cancel;
        foreach (string key in new[] { column, "review.col_before", "review.col_after" })
            _table.Columns.Add(key, UiStrings.Get(key));
        _table.Columns[0].FillWeight = 190;
        Controls.AddRange([_table, _summary, _choice, footer]);
        ThemeApplicator.ApplyToDialogForm(this);
    }

    internal EditReviewDialog(SessionHistory history) : this("history.title", "review.col_path", "history.restore")
    {
        for (int i = 0; i < history.Count; i++)
            _choice.Items.Add(history.Title(i) + (i == history.Index ? "  • " + UiStrings.Get("history.current") : ""));
        _choice.SelectedIndexChanged += (_, _) =>
        {
            _table.Rows.Clear();
            int from = Selected == history.Index ? Math.Max(0, Selected - 1) : history.Index;
            var changes = SaveSafetyLogic.Compare(history.Read(from), history.Read(Selected), 500, out int total);
            foreach (var change in changes) _table.Rows.Add(change.Path, change.Before, change.After);
            _summary.Text = UiStrings.Format("history.summary", from + 1, Selected + 1, changes.Count, total);
            _apply.Enabled = Selected != history.Index;
        };
        _choice.SelectedIndex = history.Index;
    }

    internal EditReviewDialog((string Key, JsonObject? Inventory)[] targets, GameItemDatabase database)
        : this("layout.title", "finder.item", "editing.apply")
    {
        foreach (var target in targets) _choice.Items.Add(UiStrings.Get(target.Key));
        _choice.SelectedIndexChanged += (_, _) =>
        {
            _table.Rows.Clear();
            LayoutPlan = targets[Selected].Inventory is { } inventory ? TechLayout.Build(inventory) : null;
            _apply.Enabled = LayoutPlan?.Moves.Count > 0;
            if (LayoutPlan is not { } plan)
            {
                _summary.Text = UiStrings.Get("layout.unavailable");
                return;
            }
            _summary.Text = UiStrings.Format("layout.summary", plan.Links, plan.NewLinks, plan.Boosts, plan.NewBoosts, plan.Moves.Count);
            foreach (var move in plan.Moves)
            {
                string name = database.GetItem(move.Id.Split('#')[0])?.Name ?? move.Id;
                _table.Rows.Add(name, move.From.ToString(), move.To + (move.Charged ? " ⚡" : ""));
            }
        };
        _choice.SelectedIndex = 0;
    }
}
