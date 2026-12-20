using System;
using System.Collections.Generic;
using Eto.Drawing;
using Eto.Forms;

namespace Terra.UI;

internal sealed class EntryList : Panel
{
	public void Set(IEnumerable<(string text, Action remove)> entries)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Expected O, but got Unknown
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0060: Expected O, but got Unknown
		//IL_008a: Unknown result type (might be due to invalid IL or missing references)
		//IL_008f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0096: Unknown result type (might be due to invalid IL or missing references)
		//IL_009d: Unknown result type (might be due to invalid IL or missing references)
		//IL_00aa: Expected O, but got Unknown
		//IL_00a5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ab: Expected O, but got Unknown
		//IL_00b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b6: Expected O, but got Unknown
		//IL_00b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c0: Expected O, but got Unknown
		//IL_00dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e7: Expected O, but got Unknown
		TableLayout val = new TableLayout
		{
			Spacing = new Size(6, 2)
		};
		foreach (var entry in entries)
		{
			string item = entry.text;
			Action item2 = entry.remove;
			Button val2 = new Button
			{
				Text = Loc.T("remove"),
				ToolTip = Loc.T("remove")
			};
			Action rm = item2;
			val2.Click += delegate
			{
				rm();
			};
			val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[2]
			{
				new TableCell((Control)new Label
				{
					Text = item,
					VerticalAlignment = (VerticalAlignment)1,
					Wrap = (WrapMode)1
				}, true),
				new TableCell((Control)(object)val2, false)
			}));
		}
		val.Rows.Add(new TableRow());
		((Panel)this).Content = (Control)(object)val;
	}
}
