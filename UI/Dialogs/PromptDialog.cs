using NMSE.Data;
using NMSE.UI.Controls;

namespace NMSE.UI.Dialogs;

/// <summary>Asks for one number or one line of text.</summary>
internal sealed class PromptDialog : Form
{
    private PromptDialog(string title, string text, Control field)
    {
        Text = title;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var ok = new AccentButton { Text = UiStrings.Get("common.ok"), AutoSize = true, MinimumSize = new Size(100, 32), DialogResult = DialogResult.OK };
        var cancel = new Button { Text = UiStrings.Get("common.cancel"), AutoSize = true, MinimumSize = new Size(100, 32), DialogResult = DialogResult.Cancel };
        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Anchor = AnchorStyles.Right, Margin = new Padding(0, 14, 0, 0) };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        field.Width = 260;
        field.Margin = new Padding(3, 8, 3, 0);
        var layout = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(16, 14, 16, 12) };
        layout.Controls.Add(new Label { Text = text, AutoSize = true, MaximumSize = new Size(400, 0) });
        layout.Controls.Add(field);
        layout.Controls.Add(buttons);
        Controls.Add(layout);
        AcceptButton = ok;
        CancelButton = cancel;
        ThemeApplicator.ApplyToDialogForm(this);
        Shown += (_, _) => field.Focus();
    }

    /// <returns>The number, or null when cancelled.</returns>
    internal static int? AskNumber(IWin32Window owner, string title, string text, int value, int maximum)
    {
        using var field = new NumericUpDown { Maximum = Math.Max(value, maximum), Value = value, ThousandsSeparator = true };
        field.Enter += (_, _) => field.Select(0, field.Text.Length);
        using var dialog = new PromptDialog(title, text, field);
        return dialog.ShowDialog(owner) == DialogResult.OK ? (int)field.Value : null;
    }

    /// <returns>The trimmed text, or null when cancelled or empty.</returns>
    internal static string? AskText(IWin32Window owner, string title, string text, string value)
    {
        using var field = new TextBox { Text = value, MaxLength = 60 };
        using var dialog = new PromptDialog(title, text, field);
        return dialog.ShowDialog(owner) == DialogResult.OK && field.Text.Trim() is { Length: > 0 } result ? result : null;
    }
}
