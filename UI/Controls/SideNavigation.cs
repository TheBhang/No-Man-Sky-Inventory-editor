using System.Drawing.Text;
using NMSE.Core;
using NMSE.Data;

namespace NMSE.UI.Controls;

/// <summary>
/// Grouped list of editor sections shown at the left edge of the main window.
/// Entries are radio buttons, so arrow keys and screen readers work as usual.
/// </summary>
internal sealed class SideNavigation : Panel
{
    private readonly List<NavButton> _buttons = new();
    private readonly List<(NavHeader Header, string Key)> _headers = new();
    private bool _selecting;

    /// <summary>Raised with the page index when the user picks an entry.</summary>
    public event Action<int>? PageSelected;

    public SideNavigation()
    {
        Dock = DockStyle.Left;
        Width = 212;
        AutoScroll = true;
        DoubleBuffered = true;
        Tag = "theme:custom"; // Paints itself, the theme walker leaves it alone.
        ApplyPalette();
        ThemeManager.ThemeChanged += ApplyPalette;
    }

    internal static ThemeColors.Palette Palette =>
        ThemeColors.Get(ThemeManager.Effective == AppTheme.Dark ? "Dark" : "Light");

    public void AddGroup(string localisationKey)
    {
        var header = new NavHeader { Text = UiStrings.Get(localisationKey) };
        _headers.Add((header, localisationKey));
        Controls.Add(header);
    }

    /// <param name="pageIndex">Index of the page the entry opens.</param>
    /// <param name="glyph">Character from the Windows icon font.</param>
    public void AddPage(int pageIndex, char glyph)
    {
        var button = new NavButton(pageIndex, glyph);
        button.CheckedChanged += (_, _) =>
        {
            if (button.Checked && !_selecting) PageSelected?.Invoke(pageIndex);
        };
        _buttons.Add(button);
        Controls.Add(button);
    }

    /// <summary>Highlights the entry of a page that was opened some other way.</summary>
    public void SelectPage(int pageIndex)
    {
        _selecting = true;
        try
        {
            foreach (var button in _buttons)
                button.Checked = button.PageIndex == pageIndex;
        }
        finally { _selecting = false; }
    }

    public void SetPageText(int pageIndex, string text)
    {
        foreach (var button in _buttons)
            if (button.PageIndex == pageIndex) button.Text = text;
    }

    public void RefreshLocalisation()
    {
        foreach (var (header, key) in _headers)
            header.Text = UiStrings.Get(key);
    }

    /// <summary>Moves keyboard focus to the highlighted entry.</summary>
    public void FocusSelected() => _buttons.Find(b => b.Checked)?.Focus();

    protected override void OnLayout(LayoutEventArgs levent)
    {
        int margin = LogicalToDeviceUnits(8);
        int y = AutoScrollPosition.Y + LogicalToDeviceUnits(4);
        int width = ClientSize.Width - 2 * margin;
        // Low windows get tighter rows before a scroll bar appears.
        int gap = LogicalToDeviceUnits(1);
        int comfortable = _headers.Count * (LogicalToDeviceUnits(26) + gap) + _buttons.Count * (LogicalToDeviceUnits(30) + gap);
        bool compact = Height < comfortable + 2 * LogicalToDeviceUnits(4);
        foreach (Control child in Controls)
        {
            int height = LogicalToDeviceUnits(child is NavHeader ? compact ? 21 : 26 : compact ? 25 : 30);
            child.SetBounds(margin, y, width, height);
            y += height + gap;
        }
        base.OnLayout(levent);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Palette.ToolStripBorder);
        e.Graphics.DrawLine(pen, ClientSize.Width - 1, 0, ClientSize.Width - 1, ClientSize.Height);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) ThemeManager.ThemeChanged -= ApplyPalette;
        base.Dispose(disposing);
    }

    private void ApplyPalette()
    {
        BackColor = Palette.NavBackground;
        Invalidate(true);
    }

    private sealed class NavHeader : Label
    {
        public NavHeader() => AutoSize = false;

        protected override void OnPaint(PaintEventArgs e)
        {
            using var font = new Font(Font.FontFamily, Font.Size * 0.9f, FontStyle.Bold);
            var bounds = ClientRectangle;
            bounds.X += LogicalToDeviceUnits(6);
            TextRenderer.DrawText(e.Graphics, Text, font, bounds, Palette.SecondaryText,
                TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    private sealed class NavButton : RadioButton
    {
        private static readonly string? IconFontName = FindIconFont();
        private readonly string _glyph;
        private bool _hovered;

        public int PageIndex { get; }

        public NavButton(int pageIndex, char glyph)
        {
            PageIndex = pageIndex;
            _glyph = glyph.ToString();
            AutoSize = false;
            UseMnemonic = false;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        /// <summary>Windows 11 and 10 ship different icon fonts with the same characters.</summary>
        private static string? FindIconFont()
        {
            using var installed = new InstalledFontCollection();
            return new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" }
                .FirstOrDefault(name => installed.Families.Any(f => f.Name == name));
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = Palette;
            var g = e.Graphics;
            var back = Checked ? p.NavSelectedBackground : _hovered ? p.MenuHighlightBackground : p.NavBackground;
            g.Clear(p.NavBackground);
            if (Checked || _hovered)
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var surface = new SolidBrush(back);
                using var outline = new System.Drawing.Drawing2D.GraphicsPath();
                int radius = Math.Min(Height / 2, LogicalToDeviceUnits(8));
                if (radius > 0 && Width > radius * 2)
                {
                    outline.AddRoundedRectangle(ClientRectangle, new Size(radius, radius));
                    g.FillPath(surface, outline);
                }
            }
            if (Checked)
            {
                using var accent = new SolidBrush(p.Accent);
                int inset = LogicalToDeviceUnits(6);
                g.FillRectangle(accent, LogicalToDeviceUnits(3), inset, LogicalToDeviceUnits(3), Height - 2 * inset);
            }

            int x = LogicalToDeviceUnits(10);
            if (IconFontName != null)
            {
                int iconWidth = LogicalToDeviceUnits(22);
                using var icons = new Font(IconFontName, Font.Size * 1.25f);
                TextRenderer.DrawText(g, _glyph, icons, new Rectangle(x, 0, iconWidth, Height),
                    Checked ? p.Accent : p.SecondaryText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                x += iconWidth + LogicalToDeviceUnits(6);
            }

            using var bold = Checked ? new Font(Font, FontStyle.Bold) : null;
            TextRenderer.DrawText(g, Text, bold ?? Font, new Rectangle(x, 0, Width - x, Height), p.ForegroundText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, ClientRectangle, p.ForegroundText, back);
        }
    }
}
