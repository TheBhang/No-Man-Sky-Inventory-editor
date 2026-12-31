using System.Drawing.Drawing2D;
using NMSE.Core;
using NMSE.Data;
using NMSE.UI.Controls;

namespace NMSE.UI.Dialogs;

/// <summary>One tile of the appearance gallery.</summary>
/// <param name="Favourite">Set for a look the user saved.</param>
internal sealed record AppearanceTile(AppearancePreset Preset, string Name, string TypeName, Image? Picture, FavouriteLook? Favourite = null);

/// <summary>Connects the gallery with the user's saved looks.</summary>
/// <param name="Kind">Kind of looks shown.</param>
/// <param name="Fits">Whether a saved look can be used on the selected multi-tool or ship.</param>
/// <param name="Capture">Describes the current look under a name; null when it cannot be saved.</param>
/// <param name="TypeName">Translated type name.</param>
internal sealed record FavouriteSource(FavouriteLooks Looks, string Kind, Func<FavouriteLook, bool> Fits,
    Func<string, FavouriteLook?> Capture, Func<FavouriteLook, string> TypeName);

/// <summary>Picture gallery of ready-made multi-tool or starship looks.</summary>
internal sealed class AppearanceGalleryDialog : Form
{
    private readonly List<AppearanceTile> _tiles;
    private readonly FavouriteSource? _favourites;
    private readonly List<Image> _ownPictures = [];
    private readonly Button _remove;
    private readonly ListView _list;
    private readonly ImageList _images;
    private readonly TextBox _filter;
    private readonly ComboBox _typeFilter;
    private readonly PictureBox _preview;
    private readonly Label _name;
    private readonly Label _details;
    private readonly AccentButton _use;

    /// <summary>The look the user picked; null when the dialog was cancelled.</summary>
    internal AppearancePreset? Selected { get; private set; }

    /// <summary>The saved look behind <see cref="Selected"/>, if it is one.</summary>
    internal FavouriteLook? SelectedFavourite { get; private set; }

    internal AppearanceGalleryDialog(string title, string hint, IReadOnlyList<AppearanceTile> tiles, FavouriteSource? favourites = null)
    {
        _tiles = tiles.ToList();
        _favourites = favourites;
        Text = title;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        ClientSize = new Size(980, 640);
        MinimumSize = new Size(720, 480);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;

        int px = LogicalToDeviceUnits(112);
        _images = new ImageList { ImageSize = new Size(px, px), ColorDepth = ColorDepth.Depth32Bit };
        foreach (var look in favourites?.Looks.All.Where(l => l.Kind == favourites.Kind && favourites.Fits(l)) ?? [])
            _tiles.Add(TileOf(look));
        foreach (var tile in _tiles)
            _images.Images.Add(Fit(tile.Picture, px));

        _filter = new TextBox { Width = 220, PlaceholderText = UiStrings.Get("gallery.search"), Margin = new Padding(0, 3, 8, 3) };
        _filter.TextChanged += (_, _) => Fill();
        _typeFilter = new ComboBox { Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
        _typeFilter.Items.Add(UiStrings.Get("gallery.all_types"));
        if (favourites != null) _typeFilter.Items.Add(UiStrings.Get("gallery.mine"));
        foreach (string type in tiles.Select(t => t.TypeName).Distinct().Order(StringComparer.CurrentCulture))
            _typeFilter.Items.Add(type);
        _typeFilter.SelectedIndex = 0;
        _typeFilter.SelectedIndexChanged += (_, _) => Fill();
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12, 10, 12, 6) };
        top.Controls.Add(_filter);
        top.Controls.Add(_typeFilter);

        _list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.LargeIcon,
            LargeImageList = _images,
            MultiSelect = false,
            HideSelection = false,
            BorderStyle = BorderStyle.None,
        };
        _list.SelectedIndexChanged += (_, _) => ShowSelected();
        _list.ItemActivate += (_, _) => Accept();

        _preview = new PictureBox { Dock = DockStyle.Top, Height = 230, SizeMode = PictureBoxSizeMode.Zoom };
        _name = new Label { Dock = DockStyle.Top, AutoSize = true, MaximumSize = new Size(250, 0), Font = new Font(Font.FontFamily, 12F, FontStyle.Bold), Padding = new Padding(0, 8, 0, 4) };
        _details = new Label { Dock = DockStyle.Top, AutoSize = true, MaximumSize = new Size(250, 0), Padding = new Padding(0, 0, 0, 12) };
        var note = new Label { Dock = DockStyle.Top, AutoSize = true, MaximumSize = new Size(250, 0), Text = hint };
        var side = new Panel { Dock = DockStyle.Right, Width = 280, Padding = new Padding(14, 6, 14, 6), AutoScroll = true };
        // Docked top to bottom, so the last one added is the highest.
        side.Controls.Add(note);
        side.Controls.Add(_details);
        side.Controls.Add(_name);
        side.Controls.Add(_preview);

        _use = new AccentButton { Text = UiStrings.Get("gallery.use"), AutoSize = true, MinimumSize = new Size(130, 32), Enabled = false };
        _use.Click += (_, _) => Accept();
        var cancel = new Button { Text = UiStrings.Get("common.cancel"), AutoSize = true, MinimumSize = new Size(100, 32), DialogResult = DialogResult.Cancel };
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12, 8, 12, 8) };
        bottom.Controls.Add(cancel);
        bottom.Controls.Add(_use);
        _remove = new Button { Text = UiStrings.Get("gallery.remove"), AutoSize = true, MinimumSize = new Size(100, 32), Enabled = false, Visible = favourites != null };
        _remove.Click += (_, _) => RemoveSelected();
        var save = new Button { Text = UiStrings.Get("gallery.save_current"), AutoSize = true, MinimumSize = new Size(100, 32), Visible = favourites != null };
        save.Click += (_, _) => SaveCurrent();
        bottom.Controls.Add(_remove);
        bottom.Controls.Add(save);

        Controls.Add(_list);
        Controls.Add(side);
        Controls.Add(top);
        Controls.Add(bottom);
        CancelButton = cancel;

        ThemeApplicator.ApplyToDialogForm(this);
        Fill();
        ShowSelected();
    }

    /// <summary>Tiles for the looks of one kind, named and pictured from the item database.</summary>
    internal static List<AppearanceTile> BuildTiles(IEnumerable<AppearancePreset> presets, Func<AppearancePreset, string> typeName,
        GameItemDatabase? database, IconManager? icons)
    {
        var tiles = new List<AppearanceTile>();
        foreach (var preset in presets)
        {
            var item = database?.GetItem(preset.ProductId);
            var picture = icons?.GetIcon(item?.Icon);
            if (item == null || picture == null) continue; // A look without its picture is of no use here.
            tiles.Add(new AppearanceTile(preset, item.Name, typeName(preset), picture));
        }
        return tiles;
    }

    private void Fill()
    {
        string text = _filter.Text.Trim();
        bool mine = _favourites != null && _typeFilter.SelectedIndex == 1;
        string? type = !mine && _typeFilter.SelectedIndex > 0 ? _typeFilter.SelectedItem as string : null;
        _list.BeginUpdate();
        _list.Items.Clear();
        // The user's own looks come first.
        foreach (int i in Enumerable.Range(0, _tiles.Count).OrderBy(i => _tiles[i].Favourite == null))
        {
            var tile = _tiles[i];
            if (mine && tile.Favourite == null) continue;
            if (type != null && tile.TypeName != type) continue;
            if (text.Length > 0 && !tile.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)) continue;
            _list.Items.Add(new ListViewItem(tile.Name, i) { Tag = tile });
        }
        _list.EndUpdate();
        ShowSelected();
    }

    private AppearanceTile? Current => _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as AppearanceTile : null;

    private void ShowSelected()
    {
        var tile = Current;
        _use.Enabled = tile != null;
        _remove.Enabled = tile?.Favourite != null;
        _preview.Image = tile?.Picture;
        _name.Text = tile?.Name ?? UiStrings.Get("gallery.pick");
        _details.Text = tile == null ? "" : $"{tile.TypeName}\nSeed: {tile.Preset.Seed}";
    }

    private void Accept()
    {
        if (Current is not { } tile) return;
        Selected = tile.Preset;
        SelectedFavourite = tile.Favourite;
        DialogResult = DialogResult.OK;
    }

    /// <summary>A saved look has a real picture only when it matches a look from the gallery.</summary>
    private AppearanceTile TileOf(FavouriteLook look)
    {
        var picture = _tiles.Find(t => t.Favourite == null && t.Picture != null && t.Preset.Seed.Equals(look.Seed, StringComparison.OrdinalIgnoreCase)
            && t.Preset.Filename.Equals(look.Filename, StringComparison.OrdinalIgnoreCase))?.Picture;
        if (picture == null) _ownPictures.Add(picture = Star());
        return new AppearanceTile(new AppearancePreset("", look.Kind, look.Filename, look.Seed), look.Name, _favourites!.TypeName(look), picture, look);
    }

    private static Bitmap Star()
    {
        const int size = 256;
        var bitmap = new Bitmap(size, size);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var points = Enumerable.Range(0, 10).Select(i =>
        {
            double angle = Math.PI * (i / 5.0 - 0.5), radius = size * (i % 2 == 0 ? 0.34 : 0.14);
            return new PointF((float)(size / 2.0 + Math.Cos(angle) * radius), (float)(size / 2.0 + Math.Sin(angle) * radius));
        }).ToArray();
        using var brush = new SolidBrush(Color.FromArgb(230, 180, 60));
        g.FillPolygon(brush, points);
        return bitmap;
    }

    private void SaveCurrent()
    {
        if (_favourites!.Capture("") == null)
        {
            MessageBox.Show(this, UiStrings.Get("gallery.cannot_save"), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (PromptDialog.AskText(this, UiStrings.Get("gallery.save_title"), UiStrings.Get("gallery.save_text"), "") is not { } name) return;
        var old = _favourites.Looks.Find(_favourites.Kind, name);
        if (old != null && MessageBox.Show(this, UiStrings.Format("gallery.replace", old.Name), Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        var look = _favourites.Capture(name)!;
        if (!Change(() => _favourites.Looks.Add(look))) return;
        if (old != null) Drop(old);
        var tile = TileOf(look);
        _tiles.Add(tile);
        _images.Images.Add(Fit(tile.Picture, _images.ImageSize.Width));
        _filter.Clear();
        _typeFilter.SelectedIndex = 1;
        Fill();
        foreach (ListViewItem item in _list.Items)
            if (ReferenceEquals(item.Tag, tile)) item.Selected = true;
    }

    private void RemoveSelected()
    {
        if (Current?.Favourite is not { } look) return;
        if (MessageBox.Show(this, UiStrings.Format("gallery.remove_confirm", look.Name), Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        if (!Change(() => _favourites!.Looks.Remove(look))) return;
        Drop(look);
        Fill();
    }

    private void Drop(FavouriteLook look)
    {
        int index = _tiles.FindIndex(t => t.Favourite?.Name == look.Name);
        if (index < 0) return;
        _tiles.RemoveAt(index); // Tiles and images share their positions.
        _images.Images.RemoveAt(index);
    }

    private bool Change(Action change)
    {
        try
        {
            change();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, UiStrings.Format("gallery.save_failed", ex.Message), Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    /// <summary>Opens the saved looks; a damaged file is reported and left as it is.</summary>
    internal static bool TryOpenFavourites(IWin32Window owner, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out FavouriteLooks? looks)
    {
        looks = null;
        try
        {
            if (Config.AppConfig.Instance.Folder is not { } folder) return false;
            looks = new FavouriteLooks(folder);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner, UiStrings.Format("gallery.open_failed", FavouriteLooks.FileName, ex.Message),
                UiStrings.Get("gallery.mine"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }

    private static Bitmap Fit(Image? source, int size)
    {
        var bitmap = new Bitmap(size, size);
        if (source == null) return bitmap;
        using var g = Graphics.FromImage(bitmap);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        float scale = Math.Min((float)size / source.Width, (float)size / source.Height);
        float w = source.Width * scale, h = source.Height * scale;
        g.DrawImage(source, (size - w) / 2, (size - h) / 2, w, h);
        return bitmap;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _preview.Image = null; // Pictures belong to the icon manager.
            _images.Dispose();
            foreach (var picture in _ownPictures) picture.Dispose();
        }
        base.Dispose(disposing);
    }
}
