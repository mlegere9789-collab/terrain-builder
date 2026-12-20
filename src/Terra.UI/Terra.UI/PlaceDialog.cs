using Eto.Drawing;
using Eto.Forms;
using Terra.Core;

namespace Terra.UI;

/// <summary>
/// "Find data for my place": the "Where?" box of the panel in a window of its own, so that the wizard can offer it too (QC-4 M-4). Type a town, a country or coordinates, press Go and Use these;
/// the Online data switches are in the box, with the consent text of their tips. Close then lists the data published for the place.
/// </summary>
public sealed class PlaceDialog : Dialog<bool>
{
	public PlaceDialog(IPlaceHost host)
	{
		((Window)this).Title = Loc.T("finddata.dlg.title");
		((Window)this).Resizable = true;
		((Panel)this).Padding = new Padding(12);
		RectangleF wa = Screen.PrimaryScreen.WorkingArea;
		WindowPlacement.Rect placement = WindowPlacement.Compute(null, wa.X, wa.Y, wa.Width, wa.Height, 460, 420, 560, 560);
		((Window)this).AutoSize = false;
		((Panel)this).MinimumSize = new Size(placement.MinWidth, placement.MinHeight);
		((Control)this).Size = new Size(placement.Width, placement.Height);
		((Window)this).Location = new Point(placement.X, placement.Y);
		Button close = new Button { Text = Loc.T("finddata.dlg.go") };
		close.Click += delegate
		{
			Close(true);
		};
		Button cancel = new Button { Text = Loc.T("cancel") };
		cancel.Click += delegate
		{
			Close(false);
		};
		((Dialog)this).DefaultButton = close;
		((Dialog)this).AbortButton = cancel;
		Label help = new Label { Text = Loc.T("finddata.dlg.help"), Wrap = WrapMode.Word, TextColor = Color.FromArgb(Accessibility.Palette.HintText) };
		StackLayout buttons = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6 };
		buttons.Items.Add(new StackLayoutItem((Control)null, true));
		buttons.Items.Add(new StackLayoutItem(cancel));
		buttons.Items.Add(new StackLayoutItem(close));
		TableLayout layout = new TableLayout { Spacing = new Size(4, 8) };
		layout.Rows.Add(new TableRow(new TableCell(help, true)));
		layout.Rows.Add(new TableRow(new TableCell(FormLayout.Scroll(new PlaceBox(host)), true)) { ScaleHeight = true });
		layout.Rows.Add(new TableRow(new TableCell(buttons, true)));
		((Panel)this).Content = layout;
	}
}
