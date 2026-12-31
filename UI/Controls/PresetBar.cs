using NMSE.Config;
using NMSE.Data;
using NMSE.UI.Dialogs;

namespace NMSE.UI.Controls;

internal sealed class PresetBar : FlowLayoutPanel
{
    internal PresetBar(string category, Func<string> capture, Action<string> restore)
    {
        Dock = DockStyle.Top;
        AutoSize = true;
        Padding = new Padding(12, 6, 12, 6);
        string prefix = $"Preset.{category}.";
        var config = AppConfig.Instance;
        var list = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
        foreach (var setting in config.GetProperties(prefix)) list.Items.Add(setting.Key[prefix.Length..]);
        if (list.Items.Count > 0) list.SelectedIndex = 0;
        var load = new Button { AutoSize = true, Text = UiStrings.Get("preset.load") };
        var save = new Button { AutoSize = true, Text = UiStrings.Get("preset.save") };
        var remove = new Button { AutoSize = true, Text = UiStrings.Get("preset.remove") };
        Controls.AddRange([list, load, save, remove]);
        load.Enabled = remove.Enabled = list.Items.Count > 0;
        load.Click += (_, _) =>
        {
            if (config.GetProperty(prefix + list.Text) is { } data) restore(data);
        };
        save.Click += (_, _) =>
        {
            string? name = PromptDialog.AskText(this, save.Text, UiStrings.Get("preset.name"), list.Text)?.Trim();
            if (string.IsNullOrEmpty(name)) return;
            if (list.Items.Contains(name) && MessageBox.Show(this, UiStrings.Get("preset.replace"), name,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            config.SetProperty(prefix + name, capture());
            config.Save();
            if (!list.Items.Contains(name)) list.Items.Add(name);
            list.SelectedItem = name;
            load.Enabled = remove.Enabled = true;
        };
        remove.Click += (_, _) =>
        {
            if (list.SelectedIndex < 0 || MessageBox.Show(this, UiStrings.Get("preset.delete"), list.Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            config.SetProperty(prefix + list.Text, null);
            config.Save();
            list.Items.RemoveAt(list.SelectedIndex);
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            load.Enabled = remove.Enabled = list.Items.Count > 0;
        };
    }
}
