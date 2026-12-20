using System.Collections.Generic;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;

namespace Terra.UI;

internal static class FormLayout
{
	public sealed class Section
	{
		private readonly string _title;

		private readonly Label _head;

		public Expander Expander { get; }

		public Section(string title, Control content)
		{
			//IL_000e: Unknown result type (might be due to invalid IL or missing references)
			//IL_0013: Unknown result type (might be due to invalid IL or missing references)
			//IL_001a: Unknown result type (might be due to invalid IL or missing references)
			//IL_002f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0035: Unknown result type (might be due to invalid IL or missing references)
			//IL_0044: Expected O, but got Unknown
			//IL_0045: Unknown result type (might be due to invalid IL or missing references)
			//IL_004a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0056: Unknown result type (might be due to invalid IL or missing references)
			//IL_005d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0069: Expected O, but got Unknown
			_title = title;
			_head = new Label
			{
				Text = title,
				Font = SystemFonts.Bold((float?)null, (FontDecoration)0),
				TextColor = Color.FromArgb(Accessibility.Palette.Navy)
			};
			Expander = new Expander
			{
				Header = (Control)(object)_head,
				Content = content,
				Expanded = false
			};
		}

		public void SetCount(int n)
		{
			((TextControl)_head).Text = FormSpec.SectionTitle(_title, n);
		}
	}

	public static Size Spacing => new Size(8, 6);

	public static FormSpec.Kind KindOf(Control c)
	{
		if (!(c is TextBox))
		{
			if (!(c is TextArea))
			{
				if (!(c is DropDown) && !(c is ComboBox))
				{
					if (c is CheckBox)
					{
						return FormSpec.Kind.Check;
					}
					return FormSpec.Kind.Other;
				}
				return FormSpec.Kind.DropDown;
			}
			return FormSpec.Kind.Text;
		}
		return FormSpec.Kind.Text;
	}

	public static Control Sized(Control c, int? minWidth = null)
	{
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Expected O, but got Unknown
		int num = minWidth ?? FormSpec.MinControlWidth(KindOf(c));
		if (num != 0)
		{
			return (Control)new Panel
			{
				Content = c,
				MinimumSize = new Size(num, 0)
			};
		}
		return c;
	}

	public static TableLayout Form(IReadOnlyList<(string label, Control control, string? tip)> rows)
	{
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0048: Expected O, but got Unknown
		//IL_0070: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		//IL_007c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0083: Unknown result type (might be due to invalid IL or missing references)
		//IL_008a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0093: Expected O, but got Unknown
		//IL_00bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c5: Expected O, but got Unknown
		//IL_00d9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00df: Expected O, but got Unknown
		//IL_00df: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e9: Expected O, but got Unknown
		int width = FormSpec.LabelWidth(rows.Select<(string, Control, string), string>(((string label, Control control, string tip) r) => r.label));
		TableLayout val = new TableLayout
		{
			Spacing = Spacing,
			Padding = new Padding(0)
		};
		foreach (var row in rows)
		{
			string item = row.label;
			Control item2 = row.control;
			string item3 = row.tip;
			Label val2 = new Label
			{
				Text = item,
				Width = width,
				Wrap = (WrapMode)1,
				VerticalAlignment = (VerticalAlignment)1
			};
			if (!string.IsNullOrEmpty(item3))
			{
				((Control)val2).ToolTip = item3;
				item2.ToolTip = item3;
			}
			val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[2]
			{
				new TableCell((Control)(object)val2, false),
				new TableCell(Sized(item2), true)
			}));
		}
		return val;
	}

	public static TableLayout Form(params (string label, Control control)[] rows)
	{
		return Form(rows.Select(((string label, Control control) r) => ((string label, Control control, string))(label: r.label, control: r.control, null)).ToList());
	}

	public static TableLayout Stack(params Control?[] items)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Expected O, but got Unknown
		//IL_005b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0065: Expected O, but got Unknown
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0041: Expected O, but got Unknown
		//IL_0041: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Expected O, but got Unknown
		TableLayout val = new TableLayout
		{
			Padding = new Padding(12),
			Spacing = Spacing
		};
		foreach (Control val2 in items)
		{
			if (val2 != null)
			{
				val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
				{
					new TableCell(val2, true)
				}));
			}
		}
		val.Rows.Add(new TableRow());
		return val;
	}

	public static TableLayout Column(params Control?[] items)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Expected O, but got Unknown
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0041: Expected O, but got Unknown
		//IL_0041: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Expected O, but got Unknown
		TableLayout val = new TableLayout
		{
			Padding = new Padding(4, 2),
			Spacing = Spacing
		};
		foreach (Control val2 in items)
		{
			if (val2 != null)
			{
				val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
				{
					new TableCell(val2, true)
				}));
			}
		}
		return val;
	}

	public static Control Bar(params Control[] items)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0014: Expected O, but got Unknown
		StackLayout val = new StackLayout
		{
			Orientation = (Orientation)0,
			Spacing = 6
		};
		foreach (Control val2 in items)
		{
			val.Items.Add((StackLayoutItem)(val2));
		}
		return (Control)(object)val;
	}

	public static Scrollable Scroll(Control content)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Expected O, but got Unknown
		return new Scrollable
		{
			Content = content,
			Border = (BorderType)2,
			ExpandContentWidth = true,
			ExpandContentHeight = false
		};
	}
}
