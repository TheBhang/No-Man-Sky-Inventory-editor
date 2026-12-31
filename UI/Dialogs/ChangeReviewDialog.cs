using NMSE.Core;
using NMSE.Data;

namespace NMSE.UI.Dialogs;

/// <summary>Lists what is about to be written and asks for confirmation.</summary>
internal sealed class ChangeReviewDialog : Form
{
    internal ChangeReviewDialog(IReadOnlyList<SaveChange> changes, int total)
    {
        Text = UiStrings.Get("review.title");
        Size = new Size(900, 540);
        MinimumSize = new Size(600, 320);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;

        var header = new Label
        {
            Text = total == 0
                ? UiStrings.Get("review.no_changes")
                : changes.Count < total
                    ? UiStrings.Format("review.summary_limited", total, changes.Count)
                    : UiStrings.Format("review.summary", total),
            Dock = DockStyle.Top,
            Height = 44,
            Padding = new Padding(10, 12, 10, 4)
        };

        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        grid.Columns.Add("path", UiStrings.Get("review.col_path"));
        grid.Columns.Add("before", UiStrings.Get("review.col_before"));
        grid.Columns.Add("after", UiStrings.Get("review.col_after"));
        grid.Columns[0].FillWeight = 200;
        foreach (var change in changes)
            grid.Rows.Add(change.Path, change.Before, change.After);

        var save = new Button { Text = UiStrings.Get("common.save"), DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = UiStrings.Get("common.cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8)
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(save);

        Controls.Add(grid);
        Controls.Add(header);
        Controls.Add(buttons);
        AcceptButton = save;
        CancelButton = cancel;
        ThemeApplicator.ApplyToDialogForm(this);
    }
}
