using NMSE.Core;
using NMSE.Data;

namespace NMSE.UI.Dialogs;

/// <summary>Lets the user pick which leftover base teleports to remove. Nothing is ticked at first.</summary>
internal sealed class LeftoverTeleportsDialog : Form
{
    private readonly IReadOnlyList<LeftoverTeleport> _teleports;
    private readonly CheckedListBox _list;

    internal LeftoverTeleportsDialog(IReadOnlyList<LeftoverTeleport> teleports)
    {
        _teleports = teleports;
        Text = UiStrings.Get("teleports.title");
        Size = new Size(620, 440);
        MinimumSize = new Size(460, 300);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;

        var hint = new Label
        {
            Text = UiStrings.Get("teleports.hint"),
            Dock = DockStyle.Top,
            Height = 76,
            Padding = new Padding(10)
        };
        _list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
        foreach (var teleport in teleports)
        {
            string name = teleport.Name.Length == 0 ? UiStrings.Get("common.unknown") : teleport.Name;
            _list.Items.Add($"{name}  ({teleport.PortalCode})");
        }

        var remove = new Button { Text = UiStrings.Get("common.remove_selected"), DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = UiStrings.Get("common.cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8)
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(remove);

        Controls.Add(_list);
        Controls.Add(hint);
        Controls.Add(buttons);
        CancelButton = cancel;
        ThemeApplicator.ApplyToDialogForm(this);
    }

    /// <summary>The ticked teleports.</summary>
    internal IReadOnlyList<LeftoverTeleport> Selected =>
        _list.CheckedIndices.Cast<int>().Select(i => _teleports[i]).ToList();
}
