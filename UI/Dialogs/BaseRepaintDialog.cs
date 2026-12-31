using NMSE.Core;
using NMSE.Data;
using NMSE.Models;

namespace NMSE.UI.Dialogs;

/// <summary>Recolours many parts of a base at once. Changes stay in memory until the save is written.</summary>
internal sealed class BaseRepaintDialog : Form
{
    private sealed record Choice<T>(T Value, string Text)
    {
        public override string ToString() => Text;
    }

    private readonly ComboBox _base = NewCombo();
    private readonly ComboBox _group = NewCombo();
    private readonly ComboBox _from = NewCombo();
    private readonly ComboBox _to = NewCombo();
    private readonly Button _apply = new() { AutoSize = true };
    private readonly Label _result = new() { AutoSize = true, Margin = new Padding(3, 10, 3, 3) };

    internal BaseRepaintDialog(IReadOnlyList<JsonObject> bases)
    {
        Text = UiStrings.Get("repaint.title");
        Size = new Size(600, 400);
        MinimumSize = new Size(480, 380);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;

        var hint = new Label
        {
            Text = UiStrings.Get("repaint.hint"),
            Dock = DockStyle.Top,
            Height = 92,
            Padding = new Padding(10)
        };
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(8) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(table, "repaint.base", _base);
        AddRow(table, "repaint.group", _group);
        AddRow(table, "repaint.from", _from);
        AddRow(table, "repaint.to", _to);
        table.Controls.Add(_result, 1, table.RowCount);

        _apply.Text = UiStrings.Get("repaint.apply");
        var close = new Button { Text = UiStrings.Get("common.close"), DialogResult = DialogResult.OK, AutoSize = true };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8)
        };
        buttons.Controls.AddRange([close, _apply]);

        _base.SelectedIndexChanged += (_, _) => LoadGroups(0);
        _group.SelectedIndexChanged += (_, _) => LoadColours();
        _from.SelectedIndexChanged += (_, _) => _result.Text = "";
        _apply.Click += (_, _) => ApplyColour();

        Controls.Add(table);
        Controls.Add(hint);
        Controls.Add(buttons);
        CancelButton = close;
        ThemeApplicator.ApplyToDialogForm(this);

        foreach (var baseObj in bases)
        {
            string name = baseObj.GetString("Name") is { Length: > 0 } text ? text : UiStrings.Get("common.unknown");
            _base.Items.Add(new Choice<JsonObject>(baseObj, name));
        }
        if (_base.Items.Count > 0) _base.SelectedIndex = 0;
    }

    /// <summary>How many parts were recoloured.</summary>
    internal int ChangedCount { get; private set; }

    private static ComboBox NewCombo() =>
        new() { DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Left | AnchorStyles.Right };

    private static void AddRow(TableLayoutPanel table, string key, Control control)
    {
        int row = table.RowCount++;
        table.Controls.Add(new Label { Text = UiStrings.Get(key), AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        table.Controls.Add(control, 1, row);
    }

    private static T? Value<T>(ComboBox combo) => combo.SelectedItem is Choice<T> choice ? choice.Value : default;

    private void LoadGroups(int select)
    {
        _group.Items.Clear();
        if (Value<JsonObject>(_base) is { } baseObj)
            foreach (var group in BaseRepaintLogic.GetGroups(baseObj))
                _group.Items.Add(new Choice<RepaintGroup>(group,
                    UiStrings.Format("repaint.counted", UiStrings.Get("repaint.group_" + group.Id), group.Count)));
        if (_group.Items.Count > 0) _group.SelectedIndex = Math.Min(select, _group.Items.Count - 1);
        else LoadColours();
    }

    private void LoadColours()
    {
        _from.Items.Clear();
        _to.Items.Clear();
        _result.Text = "";
        var group = Value<RepaintGroup>(_group);
        _apply.Enabled = group != null;
        if (group == null) return;

        _from.Items.Add(new Choice<int?>(null, UiStrings.Get("repaint.from_all")));
        foreach (var (colour, count) in group.Used)
            _from.Items.Add(new Choice<int?>(colour,
                UiStrings.Format("repaint.counted", ColourName(group.Colours.First(c => c.Index == colour)), count)));
        foreach (var colour in group.Colours) _to.Items.Add(new Choice<int>(colour.Index, ColourName(colour)));
        _from.SelectedIndex = 0;
        _to.SelectedIndex = 0;
    }

    private void ApplyColour()
    {
        if (Value<JsonObject>(_base) is not { } baseObj || Value<RepaintGroup>(_group) is not { } group) return;
        int count = BaseRepaintLogic.Repaint(baseObj, group.Id, Value<int?>(_from), Value<int>(_to));
        ChangedCount += count;
        LoadGroups(_group.SelectedIndex);
        _result.Text = UiStrings.Format("repaint.result", count);
    }

    private static string ColourName(RepaintColour colour) =>
        colour.Name.Length == 0 ? UiStrings.Format("repaint.colour_number", colour.Index) : colour.Name;
}
