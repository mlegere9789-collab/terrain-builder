using Eto.Drawing;
using Eto.Forms;
using Terra.Core;

namespace Terra.UI;

/// <summary>
/// The list of every setting with its search box, as one window: the one that the wizard's "Show every setting as a list" and the command TerrainSettings both open (QC-4 M-1).
/// It returns "close" or, when the person pressed the button for presets, log, text size and language, "more" (only when <c>withMore</c>). The caller applies the changes with <see cref="Panel"/>.
/// </summary>
public sealed class SettingsDialog : Dialog<string>
{
	public SettingsPanel Panel { get; }

	public SettingsDialog(Job job, Window? owner, bool withMore)
	{
		Panel = new SettingsPanel(job);
		((Window)this).Title = Loc.T("settings.dlg.title");
		((Window)this).Resizable = true;
		((Panel)this).Padding = new Padding(8);
		RectangleF wa = (owner?.Screen ?? Screen.PrimaryScreen).WorkingArea;
		WindowPlacement.Rect placement = WindowPlacement.Compute(null, wa.X, wa.Y, wa.Width, wa.Height, 640, 420, 900, 640);
		((Window)this).AutoSize = false;
		((Panel)this).MinimumSize = new Size(placement.MinWidth, placement.MinHeight);
		((Control)this).Size = new Size(placement.Width, placement.Height);
		((Window)this).Location = new Point(placement.X, placement.Y);
		Button close = new Button { Text = Loc.T("close") };
		close.Click += delegate
		{
			Close("close");
		};
		((Dialog)this).AbortButton = close; // Esc closes (the changes made so far are applied by the caller)
		Label hint = new Label { Text = Loc.T("settings.dlg.hint"), Wrap = WrapMode.Word, TextColor = Color.FromArgb(Accessibility.Palette.HintText) };
		StackLayout buttons = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6 };
		if (withMore)
		{
			Button more = new Button { Text = Loc.T("settings.dlg.more"), ToolTip = Loc.T("settings.dlg.more.tip") };
			more.Click += delegate
			{
				Close("more");
			};
			buttons.Items.Add(new StackLayoutItem(more));
		}
		buttons.Items.Add(new StackLayoutItem((Control)null, true));
		buttons.Items.Add(new StackLayoutItem(close));
		TableLayout layout = new TableLayout { Spacing = new Size(4, 6) };
		layout.Rows.Add(new TableRow(new TableCell(hint, true)));
		// the list keeps a usable height of its own; the whole window scrolls on a small screen, so the buttons are never lost
		Panel.MinimumSize = new Size(300, 300);
		layout.Rows.Add(new TableRow(new TableCell(Panel, true)) { ScaleHeight = true });
		layout.Rows.Add(new TableRow(new TableCell(buttons, true)));
		((Panel)this).Content = FormLayout.Scroll(layout);
	}
}
