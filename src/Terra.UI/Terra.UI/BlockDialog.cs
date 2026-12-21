using System.Collections.Generic;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;

namespace Terra.UI;

public sealed class BlockDialog : Dialog<string>
{
	public BlockDialog(string explanation, IReadOnlyList<BlockFix> fixes)
	{
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0056: Expected O, but got Unknown
		//IL_0056: Unknown result type (might be due to invalid IL or missing references)
		//IL_005b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0062: Unknown result type (might be due to invalid IL or missing references)
		//IL_006a: Expected O, but got Unknown
		//IL_008c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0091: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a4: Expected O, but got Unknown
		((Window)this).Title = Loc.T("block.title");
		// resizable, clamped to the screen, and scrolling: a long explanation or many choices never push the buttons off a small screen
		((Window)this).Resizable = true;
		((Panel)this).Padding = (Padding)(12);
		RectangleF wa = Screen.PrimaryScreen.WorkingArea;
		WindowPlacement.Rect placement = WindowPlacement.Compute(null, wa.X, wa.Y, wa.Width, wa.Height, 420, 240, 520, 420);
		((Window)this).AutoSize = false;
		((Panel)this).MinimumSize = new Size(placement.MinWidth, placement.MinHeight);
		((Control)this).Size = new Size(placement.Width, placement.Height);
		((Window)this).Location = new Point(placement.X, placement.Y);
		Label val = new Label
		{
			Text = explanation,
			Wrap = (WrapMode)1
		};
		StackLayout val2 = new StackLayout
		{
			Orientation = (Orientation)1,
			Spacing = 6
		};
		foreach (BlockFix fix in fixes)
		{
			Button val3 = new Button
			{
				// the way out is called Exit in every window of the plug-in (QC12-18); the other buttons are the fixes
				Text = Loc.T(fix.Action == BlockFixAction.Cancel ? "block.exit" : fix.LabelKey)
			};
			if (fix.Recommended)
			{
				((CommonControl)val3).Font = SystemFonts.Bold((float?)null, (FontDecoration)0);
			}
			string id = fix.Id;
			val3.Click += delegate
			{
				base.Close(id);
			};
			if (fix.Action == BlockFixAction.Cancel)
			{
				((Dialog)this).AbortButton = val3; // Esc takes the way out
			}
			val2.Items.Add((StackLayoutItem)((Control)(object)val3));
		}
		((Panel)this).Content = (Control)(object)FormLayout.Scroll(FormLayout.Column((Control)val, (Control)val2));
		((Window)this).Closed += delegate
		{
		};
	}
}
