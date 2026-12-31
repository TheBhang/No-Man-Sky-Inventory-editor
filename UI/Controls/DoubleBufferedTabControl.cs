using System.ComponentModel;
using System.Runtime.InteropServices;
using NMSE.Core;

namespace NMSE.UI.Panels;

/// <summary>Flat, themed tab control painted entirely by the application.</summary>
internal class DoubleBufferedTabControl : TabControl
{
    private const int WM_ERASEBKGND = 0x0014;
    private const int WM_FONTCHANGE = 0x001D;
    private const int WM_SETFONT = 0x0030;
    private const int TCM_ADJUSTRECT = 0x1328;

    private bool _subscribed;
    private readonly bool _hideHeaders;
    private int _hoveredTab = -1;
    private IntPtr _headerFont;

    public DoubleBufferedTabControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        Padding = new Point(12, 6);
    }

    /// <summary>Hides the tab headers when the pages are switched from elsewhere.</summary>
    [DefaultValue(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool HideHeaders
    {
        get => _hideHeaders;
        init
        {
            _hideHeaders = value;
            if (!value) return;
            // One-pixel headers always fit, so Windows adds no scroll arrows for them.
            SizeMode = TabSizeMode.Fixed;
            ItemSize = new Size(1, 1);
        }
    }

    private static ThemeColors.Palette Palette =>
        ThemeManager.Effective == AppTheme.Dark ? ThemeColors.Dark : ThemeColors.Light;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_ERASEBKGND)
        {
            m.Result = 1; // OnPaint fills the background
            return;
        }
        if (m.Msg == TCM_ADJUSTRECT && HideHeaders)
        {
            m.Result = 1; // The page takes the whole control
            return;
        }
        base.WndProc(ref m);
        if (m.Msg == TCM_ADJUSTRECT && m.WParam == 0)
        {
            // Drop the space reserved for the 3D frame, which is not painted.
            var rect = Marshal.PtrToStructure<NativeRect>(m.LParam);
            rect.Left -= 4;
            rect.Right += 4;
            rect.Bottom += 4;
            Marshal.StructureToPtr(rect, m.LParam, false);
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        SendHeaderFont();
        if (_subscribed) return;
        ThemeManager.ThemeChanged += OnThemeChanged;
        _subscribed = true;
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        Unsubscribe();
        base.OnHandleDestroyed(e);
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        SendHeaderFont();
    }

    /// <summary>
    /// A self-painted tab control never gets its font from WinForms, so the native
    /// control would size the headers for the wrong font.
    /// </summary>
    private void SendHeaderFont()
    {
        if (!IsHandleCreated) return;
        var previous = _headerFont;
        _headerFont = Font.ToHfont();
        SendMessage(Handle, WM_SETFONT, _headerFont, 1);
        SendMessage(Handle, WM_FONTCHANGE, 0, 0);
        UpdateStyles();
        if (previous != 0) DeleteObject(previous);
    }

    private void OnThemeChanged() => Invalidate();

    /// <summary>Freeze painting just before the tab switch begins.</summary>
    protected override void OnSelecting(TabControlCancelEventArgs e)
    {
        SuspendLayout();
        base.OnSelecting(e);
    }

    /// <summary>Re-enable painting after the switch and force one full repaint.</summary>
    protected override void OnSelected(TabControlEventArgs e)
    {
        base.OnSelected(e);
        ResumeLayout(true);
        Invalidate(true);
        Update();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int hovered = -1;
        for (int i = 0; i < TabCount && hovered < 0; i++)
            if (GetTabRect(i).Contains(e.Location)) hovered = i;
        SetHoveredTab(hovered);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        SetHoveredTab(-1);
    }

    private void SetHoveredTab(int index)
    {
        if (_hoveredTab == index) return;
        _hoveredTab = index;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Palette;
        var g = e.Graphics;
        g.Clear(p.Background);
        if (HideHeaders || TabCount == 0) return;

        using var line = new Pen(p.ToolStripBorder);
        int lineY = DisplayRectangle.Top - 1;
        g.DrawLine(line, 0, lineY, Width, lineY);

        for (int i = 0; i < TabCount; i++)
        {
            var bounds = GetTabRect(i);
            var page = TabPages[i];
            bool selected = i == SelectedIndex;
            if (selected || i == _hoveredTab)
            {
                using var back = new SolidBrush(selected ? p.TabSelectedBackground : p.MenuHighlightBackground);
                var pill = Rectangle.Inflate(bounds, -2, -2);
                if (pill.Width > 0 && pill.Height > 0)
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.FillRoundedRectangle(back, pill, new Size(LogicalToDeviceUnits(7), LogicalToDeviceUnits(7)));
                }
            }
            if (selected)
            {
                using var accent = new SolidBrush(p.Accent);
                int height = LogicalToDeviceUnits(3);
                g.FillRectangle(accent, bounds.X + bounds.Width / 4, bounds.Bottom - height, bounds.Width / 2, height);
            }

            // A page with its own text colour uses it to signal something.
            var color = page.ForeColor != ForeColor ? page.ForeColor
                : selected ? p.Accent : p.TabForeground;
            TextRenderer.DrawText(g, page.Text, Font, bounds, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if (selected && Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(bounds, -3, -3));
        }
    }

    private void Unsubscribe()
    {
        if (!_subscribed) return;
        ThemeManager.ThemeChanged -= OnThemeChanged;
        _subscribed = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Unsubscribe();
        base.Dispose(disposing);
        if (_headerFont == 0) return;
        DeleteObject(_headerFont);
        _headerFont = 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);
}
