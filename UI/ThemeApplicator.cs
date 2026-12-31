using NMSE.Core;
using NMSE.UI.Controls;
using NMSE.UI.Panels;
using NMSE.UI.Util;

namespace NMSE.UI;

/// <summary>
/// Walks a Form or Control tree and applies the current <see cref="ThemeColors.Palette"/>
/// colours. Leverages WinForms ambient property propagation for ForeColor/BackColor
/// so controls with explicit semantic colours (e.g. warning labels) are not overwritten.
/// </summary>
internal static class ThemeApplicator
{
	// Track original BorderStyle for panels so we can restore them in light mode.
	private static readonly Dictionary<Panel, BorderStyle> _panelBorders = new();

	/// <summary>
	/// Applies the active theme palette to the entire form, including menu strip,
	/// tool strips, status strip, and all child controls.
	/// </summary>
	internal static void ApplyToForm(Form form)
	{
		var p = ThemeColors.Get(ThemeManager.Effective == AppTheme.Dark ? "Dark" : "Light");

		form.BackColor = p.Background;
		form.ForeColor = p.ForegroundText;
		NativeTheme.Apply(form, ThemeManager.Effective == AppTheme.Dark);

		form.SuspendLayout();
		foreach (Control child in form.Controls)
			ApplyToControl(child, p);
		form.ResumeLayout(false);
	}

	/// <summary>
	/// Applies the current theme colours to a single control and its children.
	/// Use this when creating controls dynamically after the initial theme application.
	/// </summary>
	internal static void ApplyToControlTree(Control control)
	{
		var p = ThemeColors.Get(ThemeManager.Effective == AppTheme.Dark ? "Dark" : "Light");
		ApplyToControl(control, p);
	}

	private static void ApplyToControl(Control control, ThemeColors.Palette p)
	{
		// Only controls with scroll bars or arrows drawn by Windows need it.
		if (control is ScrollableControl or ScrollBar or ListControl or TextBoxBase or TreeView or ListView)
			NativeTheme.Apply(control, ThemeManager.Effective == AppTheme.Dark);

		switch (control)
		{
			case TabControl tab:
				ApplyTabControl(tab, p);
				break;

			case TabPage tabPage:
				tabPage.BackColor = p.Background;
				break;

			case SplitContainer split:
				split.BackColor = p.SplitterColor;
				break;

			case DataGridView grid:
				ApplyDataGridView(grid, p);
				break;

			case TextBox textBox:
				textBox.BackColor = p.InputBackground;
				textBox.ForeColor = p.InputForeground;
				break;

			case RichTextBox rtb:
				rtb.BackColor = p.InputBackground;
				rtb.ForeColor = p.InputForeground;
				break;

			case ComboBox combo:
				if (ThemeManager.Effective == AppTheme.Dark)
				{
					combo.FlatStyle = FlatStyle.Standard; // Windows draws it dark, see NativeTheme
					combo.BackColor = p.InputBackground;
					combo.ForeColor = p.InputForeground;
				}
				else
				{
					combo.FlatStyle = FlatStyle.Standard;
					combo.ResetBackColor();
					combo.ResetForeColor();
				}
				break;

			case AccentButton accent:
				accent.FlatStyle = FlatStyle.Flat;
				accent.FlatAppearance.BorderSize = 0;
				accent.BackColor = p.Accent;
				accent.ForeColor = p.AccentForeground;
				break;

			case Button button:
				button.BackColor = p.ButtonBackground;
				button.ForeColor = p.ButtonForeground;
				button.FlatStyle = FlatStyle.Flat;
				button.FlatAppearance.BorderColor = p.MenuBorder;
				button.FlatAppearance.MouseOverBackColor = p.MenuHighlightBackground;
				button.Paint -= PaintDisabledText;
				button.Paint += PaintDisabledText;
				break;

			case NumericUpDown numeric:
				numeric.BackColor = p.InputBackground;
				numeric.ForeColor = p.InputForeground;
				break;

			case DateTimePicker dtp:
				ApplyDateTimePicker(dtp, p);
				break;

			case ListBox listBox:
				listBox.BorderStyle = BorderStyle.None;
                listBox.BackColor = p.CardBackground;
				listBox.ForeColor = p.InputForeground;
				break;

			case ListView listView:
				listView.BackColor = p.InputBackground;
				listView.ForeColor = p.InputForeground;
				break;

			case TreeView treeView:
				treeView.BorderStyle = BorderStyle.None;
                treeView.BackColor = p.CardBackground;
				treeView.ForeColor = p.InputForeground;
				break;

			case PropertyGrid propGrid:
				propGrid.BackColor = p.InputBackground;
				propGrid.HelpBackColor = p.Background;
				propGrid.HelpForeColor = p.ForegroundText;
				break;

			case MenuStrip menuStrip:
				ApplyMenuStrip(menuStrip, p);
				break;

			case StatusStrip statusStrip:
				ApplyStatusStrip(statusStrip, p);
				break;

			case ToolStrip toolStrip:
				ApplyToolStrip(toolStrip, p);
				break;

			case GroupBox groupBox:
				groupBox.BackColor = p.CardBackground;
                groupBox.ForeColor = p.Accent; // The title ignores an inherited colour
				break;

			case LinkLabel linkLabel:
				linkLabel.LinkColor = IsInCard(linkLabel) ? p.Accent : p.InfoBlue;
				break;

			case JsonSyntaxTextBox jsonBox:
				jsonBox.ApplyThemePalette(p);
				break;

			case InvariantNumericTextBox numericBox:
				numericBox.ApplyThemePalette(p);
				ApplyToControl(numericBox.TextBox, p);
				ApplyToControl(numericBox.Spinner, p);
				break;

			case InventoryGridPanel gridPanel:
				gridPanel.ApplyThemePalette(p);
				break;

			case UserControl userControl:
				userControl.BackColor = p.Background;
				break;

			case Label { AutoSize: false, Text: "", Image: null, Height: <= 4 } separator:
				separator.BorderStyle = BorderStyle.None;
				separator.BackColor = p.ToolStripBorder;
				break;

			case Label { Tag: "grade" } grade:
				grade.ForeColor = Panels.OverviewPanel.GradeColor(grade.Text);
				break;
			case Label label:
				label.Paint -= PaintDisabledLabel;
				label.Paint += PaintDisabledLabel;
				if (ThemeManager.Effective == AppTheme.Dark)
					label.ForeColor = p.ForegroundText;
				else
					label.ResetForeColor();
				break;

			case Panel panel:
				if (panel.Tag is string tag && tag == "theme:custom")
					break;

				panel.BackColor = IsInCard(panel) ? p.CardBackground : p.Background;
				ApplyPanelBorder(panel, p);
				break;
		}

		foreach (Control child in control.Controls)
			ApplyToControl(child, p);
	}

	private static void PaintDisabledLabel(object? sender, PaintEventArgs e)
	{
		if (sender is not Label { Enabled: false, AutoSize: true, Image: null } label ||
			label is LinkLabel || ThemeManager.Effective != AppTheme.Dark || string.IsNullOrEmpty(label.Text)) return;
		if (label.BackColor.A != 255) return;
		e.Graphics.Clear(label.BackColor);
		var pad = label.Padding;
		var bounds = new Rectangle(pad.Left, pad.Top, label.Width - pad.Horizontal, label.Height - pad.Vertical);
		TextRenderer.DrawText(e.Graphics, label.Text, label.Font, bounds, ThemeColors.Dark.SecondaryText,
			TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
	}

	/// <summary>Windows Forms draws disabled text almost black, which cannot be read on a dark button.</summary>
	private static void PaintDisabledText(object? sender, PaintEventArgs e)
	{
		if (sender is not Button { Enabled: false, Image: null } button || ThemeManager.Effective != AppTheme.Dark) return;
		using var back = new SolidBrush(button.BackColor);
		e.Graphics.FillRectangle(back, Rectangle.Inflate(button.ClientRectangle, -2, -2));
		TextRenderer.DrawText(e.Graphics, button.Text, button.Font, button.ClientRectangle, Color.FromArgb(125, 131, 142),
			TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
	}

	/// <summary>Panels tagged as cards, and everything inside them, use the card colour.</summary>
	private static bool IsInCard(Control control)
	{
		for (Control? c = control; c != null; c = c.Parent)
			if (c is GroupBox || c.Tag is "theme:card") return true;
		return false;
	}

	private static void ApplyDataGridView(DataGridView grid, ThemeColors.Palette p)
	{
		grid.BackgroundColor = p.GridBackground;
		grid.GridColor = p.GridLineColor;
        grid.AlternatingRowsDefaultCellStyle.BackColor = p.CardBackground;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = p.GridHeaderBackground;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = p.GridHeaderForeground;
        if (grid.ColumnHeadersHeightSizeMode == DataGridViewColumnHeadersHeightSizeMode.EnableResizing)
            grid.ColumnHeadersHeight = Math.Max(grid.ColumnHeadersHeight, grid.LogicalToDeviceUnits(30));

		grid.DefaultCellStyle.BackColor = p.GridCellBackground;
		grid.DefaultCellStyle.ForeColor = p.GridCellForeground;
		grid.DefaultCellStyle.SelectionBackColor = p.SelectionBackground;

		grid.ColumnHeadersDefaultCellStyle.BackColor = p.GridHeaderBackground;
		grid.ColumnHeadersDefaultCellStyle.ForeColor = p.GridHeaderForeground;
		grid.RowHeadersDefaultCellStyle.BackColor = p.GridHeaderBackground;
		grid.RowHeadersDefaultCellStyle.ForeColor = p.GridHeaderForeground;

		grid.EnableHeadersVisualStyles = false;
		grid.BorderStyle = BorderStyle.None;
		grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
		grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
		grid.DefaultCellStyle.SelectionForeColor = Color.White;
	}

	private static void ApplyTabControl(TabControl tab, ThemeColors.Palette p)
	{
		tab.BackColor = p.Background;

		// DoubleBufferedTabControl handles its own tab headers via OwnerDraw.
		// For plain TabControls, use FlatButtons appearance to suppress the
		// OS-drawn 3D border which is always light.
		if (tab is not DoubleBufferedTabControl)
		{
			if (ThemeManager.Effective == AppTheme.Dark)
				tab.Appearance = TabAppearance.FlatButtons;
			else
				tab.Appearance = TabAppearance.Normal;
		}
	}

	/// <summary>
	/// Handles border styling for panels. In dark mode, <see cref="BorderStyle.FixedSingle"/>
	/// and <see cref="BorderStyle.Fixed3D"/> are drawn by the OS in light colours,
	/// so we switch to <see cref="BorderStyle.None"/> and use the panel's own
	/// <c>Paint</c> event to draw a dark border instead.
	/// </summary>
	private static void ApplyPanelBorder(Panel panel, ThemeColors.Palette p)
	{
		if (ThemeManager.Effective == AppTheme.Dark)
		{
			if (panel.BorderStyle != BorderStyle.None)
			{
				_panelBorders[panel] = panel.BorderStyle;
				panel.BorderStyle = BorderStyle.None;
				panel.Paint -= PaintDarkPanelBorder;
				panel.Paint += PaintDarkPanelBorder;
			}
		}
		else
		{
			if (_panelBorders.TryGetValue(panel, out var original))
			{
				panel.Paint -= PaintDarkPanelBorder;
				panel.BorderStyle = original;
				_panelBorders.Remove(panel);
			}
		}
	}

	private static void PaintDarkPanelBorder(object? sender, PaintEventArgs e)
	{
		if (sender is not Panel panel) return;
		var g = e.Graphics;

		using var pen = new Pen(ThemeColors.Dark.MenuBorder);
		var rect = new Rectangle(0, 0, panel.ClientSize.Width - 1, panel.ClientSize.Height - 1);
		g.DrawRectangle(pen, rect);
	}

	private static void ApplyDateTimePicker(DateTimePicker dtp, ThemeColors.Palette p)
	{
		if (ThemeManager.Effective == AppTheme.Dark)
		{
			dtp.BackColor = p.InputBackground;
			dtp.ForeColor = p.InputForeground;
			dtp.CalendarMonthBackground = p.InputBackground;
			dtp.CalendarForeColor = p.InputForeground;
			dtp.CalendarTitleBackColor = p.GridHeaderBackground;
			dtp.CalendarTitleForeColor = p.InputForeground;
			dtp.CalendarTrailingForeColor = p.SecondaryText;
		}
		else
		{
			dtp.ResetBackColor();
			dtp.ResetForeColor();
			dtp.CalendarMonthBackground = SystemColors.Window;
			dtp.CalendarForeColor = SystemColors.ControlText;
			dtp.CalendarTitleBackColor = SystemColors.ActiveCaption;
			dtp.CalendarTitleForeColor = SystemColors.ActiveCaptionText;
			dtp.CalendarTrailingForeColor = SystemColors.GrayText;
		}
	}

	private static void ApplyToolStrip(ToolStrip strip, ThemeColors.Palette p)
	{
		strip.Renderer = new ThemedToolStripRenderer(p);
		strip.BackColor = p.MenuBackground;
		strip.ForeColor = p.MenuForeground;

		// Theme any ToolStripComboBox or ToolStripTextBox hosted controls
		foreach (ToolStripItem item in strip.Items)
			ApplyToToolStripItem(item, p);
	}

	private static void ApplyMenuStrip(MenuStrip menu, ThemeColors.Palette p)
	{
		menu.Renderer = new ThemedToolStripRenderer(p);
		menu.BackColor = p.MenuBackground;
		menu.ForeColor = p.MenuForeground;

		ApplyToToolStripItems(menu.Items, p);
	}

	private static void ApplyToToolStripItems(ToolStripItemCollection items, ThemeColors.Palette p)
	{
		foreach (ToolStripItem item in items)
		{
			ApplyToToolStripItem(item, p);
			if (item is ToolStripMenuItem menuItem)
				ApplyToToolStripItems(menuItem.DropDownItems, p);
		}
	}

	internal static void ApplyToToolStripItem(ToolStripItem item, ThemeColors.Palette p)
	{
		// Theme the hosted control inside ToolStripControlHost items (e.g. ToolStripComboBox)
		if (item is ToolStripControlHost host && host.Control is ComboBox hostCombo)
		{
			NativeTheme.Apply(hostCombo, ThemeManager.Effective == AppTheme.Dark);
			if (ThemeManager.Effective == AppTheme.Dark)
			{
				hostCombo.FlatStyle = FlatStyle.Standard; // Windows draws it dark, see NativeTheme
				hostCombo.BackColor = p.InputBackground;
				hostCombo.ForeColor = p.InputForeground;
			}
			else
			{
				hostCombo.FlatStyle = FlatStyle.Standard;
				hostCombo.ResetBackColor();
				hostCombo.ResetForeColor();
			}
		}

		item.BackColor = p.MenuBackground;
		item.ForeColor = p.MenuForeground;
	}

	private static void ApplyStatusStrip(StatusStrip status, ThemeColors.Palette p)
	{
		status.Renderer = new ThemedToolStripRenderer(p);
		status.BackColor = p.StatusBarBackground;
		status.ForeColor = p.StatusBarForeground;

		foreach (ToolStripItem item in status.Items)
		{
			item.ForeColor = p.StatusBarForeground;
		}
	}

	internal static void ApplyToDialogForm(Form form)
	{
		var p = ThemeColors.Get(ThemeManager.Effective == AppTheme.Dark ? "Dark" : "Light");
		form.BackColor = p.Background;
		form.ForeColor = p.ForegroundText;
		NativeTheme.Apply(form, ThemeManager.Effective == AppTheme.Dark);

		form.SuspendLayout();
		foreach (Control child in form.Controls)
			ApplyToControl(child, p);
		form.ResumeLayout(false);
	}

	/// <summary>Tag of a tool strip button that is painted in the accent colour while enabled.</summary>
	internal const string AccentItemTag = "theme:accent";

	private sealed class ThemedToolStripRenderer(ThemeColors.Palette p)
		: ToolStripProfessionalRenderer(new ThemeColorTable(p))
	{
		private static bool IsAccent(ToolStripItem item) => item.Enabled && item.Tag is AccentItemTag;

		protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
		{
			if (!IsAccent(e.Item))
			{
				base.OnRenderButtonBackground(e);
				return;
			}
			using var brush = new SolidBrush(p.Accent);
			e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.Item.Size));
		}

		protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
		{
			if (IsAccent(e.Item)) e.TextColor = p.AccentForeground;
			base.OnRenderItemText(e);
		}

		protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
		{
			e.ArrowColor = p.MenuForeground;
			base.OnRenderArrow(e);
		}

		protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
		{
			// Only pop-up menus have a frame; docked bars are told apart by their colour.
			if (e.ToolStrip is ToolStripDropDown) base.OnRenderToolStripBorder(e);
		}
	}

	private sealed class ThemeColorTable : ProfessionalColorTable
	{
		private readonly ThemeColors.Palette _p;

		internal ThemeColorTable(ThemeColors.Palette p) => _p = p;

		public override Color MenuStripGradientBegin => _p.MenuBackground;
		public override Color MenuStripGradientEnd => _p.MenuBackground;
		public override Color MenuItemSelected => _p.MenuHighlightBackground;
		public override Color MenuItemBorder => _p.MenuBorder;
		public override Color MenuItemSelectedGradientBegin => _p.MenuHighlightBackground;
		public override Color MenuItemSelectedGradientEnd => _p.MenuHighlightBackground;
		public override Color MenuBorder => _p.MenuBorder;
		public override Color ToolStripDropDownBackground => _p.MenuBackground;
		public override Color ToolStripBorder => _p.ToolStripBorder;
		public override Color ToolStripContentPanelGradientBegin => _p.MenuBackground;
		public override Color ToolStripContentPanelGradientEnd => _p.MenuBackground;
		public override Color ToolStripPanelGradientBegin => _p.MenuBackground;
		public override Color ToolStripPanelGradientEnd => _p.MenuBackground;
		public override Color ToolStripGradientBegin => _p.MenuBackground;
		public override Color ToolStripGradientEnd => _p.MenuBackground;
		public override Color ImageMarginGradientBegin => _p.MenuBackground;
		public override Color ImageMarginGradientEnd => _p.MenuBackground;
		public override Color ImageMarginGradientMiddle => _p.MenuBackground;
		public override Color CheckBackground => _p.MenuBackground;
		public override Color CheckSelectedBackground => _p.MenuHighlightBackground;
		public override Color CheckPressedBackground => _p.MenuHighlightBackground;
		public override Color ButtonSelectedHighlight => _p.MenuHighlightBackground;
		public override Color ButtonSelectedHighlightBorder => _p.MenuBorder;
		public override Color ButtonCheckedHighlight => _p.MenuHighlightBackground;
		public override Color ButtonCheckedHighlightBorder => _p.MenuBorder;
		public override Color ButtonPressedHighlight => _p.MenuHighlightBackground;
		public override Color ButtonPressedHighlightBorder => _p.MenuBorder;
		public override Color SeparatorDark => _p.MenuBorder;
		public override Color SeparatorLight => _p.MenuBackground;
		public override Color GripDark => _p.MenuBorder;
		public override Color GripLight => _p.MenuBackground;
		public override Color OverflowButtonGradientBegin => _p.MenuBackground;
		public override Color OverflowButtonGradientEnd => _p.MenuBackground;
		public override Color OverflowButtonGradientMiddle => _p.MenuBackground;
	}
}
