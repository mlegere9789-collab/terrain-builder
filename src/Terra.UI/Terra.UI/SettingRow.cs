using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;
using Terra.Style;
using Terra.Verify;

namespace Terra.UI;

internal class SettingRow
{
	private readonly CheckBox? _check;

	private readonly DropDown? _drop;

	private readonly TextBox? _text;

	private readonly Label _error = new Label
	{
		TextColor = Color.FromArgb(Accessibility.Palette.Block),
		Wrap = (WrapMode)1,
		Visible = false
	};

	private string _baseline = "";

	public SettingEntry Entry { get; }

	public Label Label { get; }

	public Control Editor { get; protected set; }

	public Action? Changed { get; set; }

	public virtual string Text
	{
		get
		{
			object obj;
			if (_check == null)
			{
				if (_drop == null)
				{
					obj = ((TextControl)_text).Text;
					if (obj == null)
					{
						return "";
					}
				}
				else
				{
					obj = ((ListControl)_drop).SelectedKey;
					if (obj == null)
					{
						return "";
					}
				}
			}
			else
			{
				if (_check.Checked != true)
				{
					return "false";
				}
				obj = "true";
			}
			return (string)obj;
		}
	}

	public bool IsEdited => Text != _baseline;

	public SettingRow(SettingEntry e)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Expected O, but got Unknown
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_0080: Expected O, but got Unknown
		//IL_00b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c1: Expected O, but got Unknown
		//IL_013d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0147: Expected O, but got Unknown
		//IL_01cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01de: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f8: Expected O, but got Unknown
		//IL_00ef: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f4: Unknown result type (might be due to invalid IL or missing references)
		//IL_0102: Unknown result type (might be due to invalid IL or missing references)
		//IL_010f: Expected O, but got Unknown
		Entry = e;
		Type type = Nullable.GetUnderlyingType(e.Type) ?? e.Type;
		string text = ChoiceLabels.SourceOf(e.Path);
		if (type == typeof(bool))
		{
			_check = new CheckBox();
			Editor = (Control)(object)_check;
			_check.CheckedChanged += delegate
			{
				Changed?.Invoke();
			};
		}
		else if (type.IsEnum || text != null)
		{
			_drop = new DropDown();
			Editor = (Control)(object)_drop;
			foreach (string item in ValuesOf(e, text))
			{
				((Collection<IListItem>)(object)((ListControl)_drop).Items).Add((IListItem)new ListItem
				{
					Text = TextOf(e, item),
					Key = item
				});
			}
			((ListControl)_drop).SelectedIndexChanged += delegate
			{
				Changed?.Invoke();
			};
		}
		else
		{
			_text = new TextBox();
			Editor = (Control)(object)_text;
			((TextControl)_text).TextChanged += delegate
			{
				if (((Control)_error).Visible)
				{
					Validate();
				}
				Changed?.Invoke();
			};
			((Control)_text).LostFocus += delegate
			{
				Validate();
			};
		}
		string text2 = e.Tip();
		if (e.RangeText.Length > 0 && _text != null)
		{
			text2 = text2 + "  [" + e.RangeText + "]";
		}
		text2 = text2 + "\n(" + e.Path + ")";
		Label = new Label
		{
			Text = e.Label(),
			Wrap = (WrapMode)1,
			VerticalAlignment = (VerticalAlignment)1,
			ToolTip = text2
		};
		Editor.ToolTip = text2;
	}

	private static IEnumerable<string> ValuesOf(SettingEntry e, string? source)
	{
		return source switch
		{
			"ramp" => ChoiceLabels.Ramps, 
			"colorvision" => ChoiceLabels.ColorVisions, 
			"colormode" => Compat.EnumGetNames<ColorMode>(), 
			"materials" => MaterialScheme.PresetNames, 
			"printer" => new string[1] { "" }.Concat(MachineProfile.Presets.Select((MachineProfile p) => p.Name)), 
			"overlap" => ChoiceLabels.Overlaps, 
			"closed" => (ChoiceLists.AllowsEmpty(e.Path) ? new string[1] { "" } : Array.Empty<string>()).Concat(ChoiceLists.For(e.Path) ?? Array.Empty<string>()), 
			_ => e.Choices ?? Array.Empty<string>(), 
		};
	}

	private static string TextOf(SettingEntry e, string value)
	{
		if (value.Length != 0 || ChoiceLists.AllowsEmpty(e.Path))
		{
			return ChoiceLabels.Text(e.Path, value);
		}
		return Loc.T("printer.none");
	}

	protected virtual void SetText(string t)
	{
		//IL_0093: Unknown result type (might be due to invalid IL or missing references)
		//IL_0098: Unknown result type (might be due to invalid IL or missing references)
		//IL_00aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b6: Expected O, but got Unknown
		if (_check != null)
		{
			_check.Checked = t == "true";
		}
		else if (_drop != null)
		{
			string text = t;
			if (text == "auto")
			{
				text = "";
			}
			int num = -1;
			for (int i = 0; i < ((Collection<IListItem>)(object)((ListControl)_drop).Items).Count; i++)
			{
				if (string.Equals(((Collection<IListItem>)(object)((ListControl)_drop).Items)[i].Key, text, StringComparison.OrdinalIgnoreCase))
				{
					num = i;
					break;
				}
			}
			if (num < 0)
			{
				((Collection<IListItem>)(object)((ListControl)_drop).Items).Add((IListItem)new ListItem
				{
					Text = TextOf(Entry, text),
					Key = text
				});
				num = ((Collection<IListItem>)(object)((ListControl)_drop).Items).Count - 1;
			}
			((ListControl)_drop).SelectedIndex = num;
		}
		else
		{
			((TextControl)_text).Text = t;
		}
	}

	public virtual void Load(Job j)
	{
		SetText(Entry.Option.GetText(j));
		_baseline = Text;
		((Control)_error).Visible = false;
	}

	public virtual bool TryApply(Job j, out string err)
	{
		err = "";
		string text = Text;
		if (text == _baseline)
		{
			return true;
		}
		if (!JobOptions.TrySet(j, Entry.Path, text, out err))
		{
			ShowError(err);
			return false;
		}
		_baseline = text;
		((Control)_error).Visible = false;
		return true;
	}

	private void Validate()
	{
		if (_text != null)
		{
			if (JobOptions.TrySet(new Job(), Entry.Path, ((TextControl)_text).Text ?? "", out string error))
			{
				((Control)_error).Visible = false;
			}
			else
			{
				ShowError(error);
			}
		}
	}

	protected void ShowError(string err)
	{
		((TextControl)_error).Text = err;
		((Control)_error).Visible = true;
	}

	public void AddTo(TableLayout t, int labelWidth)
	{
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		//IL_001f: Expected O, but got Unknown
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_003a: Expected O, but got Unknown
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0044: Expected O, but got Unknown
		//IL_0059: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Expected O, but got Unknown
		//IL_005f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Expected O, but got Unknown
		//IL_007e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0084: Expected O, but got Unknown
		//IL_0088: Unknown result type (might be due to invalid IL or missing references)
		//IL_008e: Expected O, but got Unknown
		//IL_008e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0098: Expected O, but got Unknown
		((Control)Label).Width = labelWidth;
		TableLayout val = new TableLayout
		{
			Spacing = new Size(0, 2)
		};
		val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell(EditorCell(), true)
		}));
		val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell((Control)(object)_error, true)
		}));
		t.Rows.Add(new TableRow((TableCell[])(object)new TableCell[2]
		{
			new TableCell((Control)(object)Label, false),
			new TableCell((Control)(object)val, true)
		}));
	}

	protected virtual Control EditorCell()
	{
		return FormLayout.Sized(Editor);
	}

	public static TableLayout Form(IReadOnlyList<SettingRow> rows)
	{
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0048: Expected O, but got Unknown
		int labelWidth = FormSpec.LabelWidth(rows.Select((SettingRow r) => r.Entry.Label()));
		TableLayout val = new TableLayout
		{
			Spacing = FormLayout.Spacing,
			Padding = new Padding(0)
		};
		foreach (SettingRow row in rows)
		{
			row.AddTo(val, labelWidth);
		}
		return val;
	}
}
