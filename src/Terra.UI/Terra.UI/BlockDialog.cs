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
		((Window)this).Resizable = true;
		((Panel)this).Padding = (Padding)(12);
		RectangleF workingArea = (Screen.PrimaryScreen != null) ? Screen.PrimaryScreen.WorkingArea : new RectangleF(0f, 0f, 1366f, 768f);
		WindowPlacement.Rect rect = WindowPlacement.Compute(null, workingArea.X, workingArea.Y, workingArea.Width, workingArea.Height, 380, 240, 540, 380);
		((Window)this).AutoSize = false;
		((Panel)this).MinimumSize = new Size(rect.MinWidth, rect.MinHeight);
		((Control)this).Size = new Size(rect.Width, rect.Height);
		((Window)this).Location = new Point(rect.X, rect.Y);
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
		Button abort = null;
		foreach (BlockFix fix in fixes)
		{
			Button val3 = new Button
			{
				Text = Loc.T(fix.LabelKey)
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
			if (fix.Id == "cancel")
			{
				abort = val3;
			}
			val2.Items.Add((StackLayoutItem)((Control)(object)val3));
		}
		if (abort == null)
		{
			abort = new Button
			{
				Text = Loc.T("block.exit")
			};
			abort.Click += delegate
			{
				base.Close("cancel");
			};
			val2.Items.Add((StackLayoutItem)((Control)(object)abort));
		}
		((Panel)this).Content = (Control)(object)FormLayout.Scroll((Control)(object)FormLayout.Column((Control)val, (Control)val2));
		((Dialog)this).AbortButton = abort;
		((Window)this).Closed += delegate
		{
		};
	}
}
