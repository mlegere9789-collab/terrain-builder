using System;
using System.Collections.Generic;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;

namespace Terra.UI;

public sealed class SettingsPanel : Panel
{
	private readonly Job _job;

	private readonly List<(JobOption opt, Control editor, Label label)> _rows = new List<(JobOption, Control, Label)>();

	private readonly Dictionary<string, string> _baseline = new Dictionary<string, string>();

	private readonly TextBox _filter = new TextBox
	{
		PlaceholderText = Loc.T("settings.filter")
	};

	private readonly Panel _list = new Panel();

	private readonly bool _compact;

	private readonly Label _msg = new Label
	{
		TextColor = Color.FromArgb(Accessibility.Palette.NodataOutline)
	};

	public string Error => ((TextControl)_msg).Text ?? "";

	public SettingsPanel(Job job, IReadOnlyCollection<string>? only = null)
	{
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Expected O, but got Unknown
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Expected O, but got Unknown
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_0048: Unknown result type (might be due to invalid IL or missing references)
		//IL_0057: Expected O, but got Unknown
		//IL_02d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02db: Expected O, but got Unknown
		//IL_02de: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_030c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0312: Expected O, but got Unknown
		//IL_0312: Unknown result type (might be due to invalid IL or missing references)
		//IL_031c: Expected O, but got Unknown
		//IL_0337: Unknown result type (might be due to invalid IL or missing references)
		//IL_033d: Expected O, but got Unknown
		//IL_033d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0342: Unknown result type (might be due to invalid IL or missing references)
		//IL_034e: Expected O, but got Unknown
		//IL_0364: Unknown result type (might be due to invalid IL or missing references)
		//IL_036a: Expected O, but got Unknown
		//IL_036a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0374: Expected O, but got Unknown
		//IL_026c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0273: Expected O, but got Unknown
		//IL_0276: Unknown result type (might be due to invalid IL or missing references)
		//IL_0284: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02aa: Expected O, but got Unknown
		//IL_02aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b4: Expected O, but got Unknown
		//IL_00ca: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_0174: Unknown result type (might be due to invalid IL or missing references)
		//IL_0179: Unknown result type (might be due to invalid IL or missing references)
		//IL_0187: Expected O, but got Unknown
		//IL_010d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0114: Expected O, but got Unknown
		//IL_00f7: Expected O, but got Unknown
		//IL_01dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ed: Unknown result type (might be due to invalid IL or missing references)
		//IL_0202: Unknown result type (might be due to invalid IL or missing references)
		//IL_0209: Unknown result type (might be due to invalid IL or missing references)
		//IL_0210: Unknown result type (might be due to invalid IL or missing references)
		//IL_021a: Expected O, but got Unknown
		_job = job;
		bool flag = (_compact = only != null);
		foreach (JobOption item2 in JobOptions.All)
		{
			if (only != null && !only.Contains<string>(item2.Path, StringComparer.OrdinalIgnoreCase))
			{
				continue;
			}
			Type type = Nullable.GetUnderlyingType(item2.Type) ?? item2.Type;
			Control val2;
			if (type == typeof(bool))
			{
				CheckBox val = new CheckBox();
				object obj = item2.Get(job);
				val.Checked = obj is bool && (bool)obj;
				val2 = (Control)val;
			}
			else if (item2.Choices != null && type.IsEnum)
			{
				DropDown val3 = new DropDown();
				string[] choices = item2.Choices;
				foreach (string text in choices)
				{
					((ListControl)val3).Items.Add(text);
				}
				((ListControl)val3).SelectedIndex = Math.Max(0, Array.IndexOf<string>(item2.Choices, item2.Get(job)?.ToString()));
				val2 = (Control)(object)val3;
			}
			else
			{
				val2 = (Control)new TextBox
				{
					Text = item2.GetText(job)
				};
			}
			string text2 = Loc.T("tip." + item2.Path);
			if (text2 == "tip." + item2.Path)
			{
				text2 = item2.Path + " (" + item2.TypeName + ")";
			}
			val2.ToolTip = text2;
			Label item = new Label
			{
				Text = OptionLabel(item2),
				Width = (flag ? 150 : 280),
				Wrap = (WrapMode)1,
				VerticalAlignment = (VerticalAlignment)1,
				ToolTip = text2
			};
			_rows.Add((item2, val2, item));
		}
		((TextControl)_filter).TextChanged += delegate
		{
			Rebuild();
		};
		Refresh();
		Rebuild();
		if (flag)
		{
			TableLayout val4 = new TableLayout();
			val4.Padding = (Padding)(2);
			val4.Spacing = new Size(4, 4);
			val4.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
			{
				new TableCell((Control)(object)_list, true)
			}));
			val4.Rows.Add((TableRow)((Control)(object)_msg));
			((Panel)this).Content = (Control)(object)val4;
		}
		else
		{
			TableLayout val4 = new TableLayout();
			val4.Padding = (Padding)(6);
			val4.Spacing = new Size(4, 4);
			val4.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
			{
				new TableCell((Control)(object)_filter, true)
			}));
			val4.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
			{
				new TableCell((Control)(object)FormLayout.Scroll((Control)(object)_list), true)
			})
			{
				ScaleHeight = true
			});
			val4.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
			{
				new TableCell((Control)(object)_msg, true)
			}));
			((Panel)this).Content = (Control)(object)val4;
		}
	}

	public static string OptionLabel(JobOption o)
	{
		string text = "opt." + o.Path;
		string text2 = Loc.T(text);
		if (!(text2 != text))
		{
			return Humanize(o.Name);
		}
		return text2;
	}

	public static string Humanize(string id)
	{
		return OptionNames.Humanize(id);
	}

	private void Rebuild()
	{
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_003b: Expected O, but got Unknown
		//IL_0166: Unknown result type (might be due to invalid IL or missing references)
		//IL_0170: Expected O, but got Unknown
		//IL_0109: Unknown result type (might be due to invalid IL or missing references)
		//IL_010f: Expected O, but got Unknown
		//IL_00bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e3: Expected O, but got Unknown
		//IL_00de: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e4: Expected O, but got Unknown
		//IL_00e8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ee: Expected O, but got Unknown
		//IL_00ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f8: Expected O, but got Unknown
		//IL_0134: Unknown result type (might be due to invalid IL or missing references)
		//IL_013a: Expected O, but got Unknown
		//IL_013a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0144: Expected O, but got Unknown
		string text = (((TextControl)_filter).Text ?? "").Trim();
		string text2 = null;
		// the same ranked search as the wizard's search box: English and French words, accents ignored, keywords and tips (QC-4 M-1)
		ISet<string> found = SettingsCommandModel.MatchingPaths(text, Loc.French);
		TableLayout val = new TableLayout
		{
			Padding = new Padding(4),
			Spacing = new Size(8, 4)
		};
		foreach (var (jobOption, c, val2) in _rows)
		{
			if (text.Length <= 0 || found.Contains(jobOption.Path) || ((TextControl)val2).Text.Contains(text, StringComparison.OrdinalIgnoreCase))
			{
				if (jobOption.Group != text2)
				{
					text2 = jobOption.Group;
					val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[2]
					{
						new TableCell((Control)new Label
						{
							Text = text2,
							Font = SystemFonts.Bold((float?)null, (FontDecoration)0)
						}, false),
						new TableCell((Control)null, true)
					}));
				}
				val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[2]
				{
					new TableCell((Control)(object)val2, false),
					new TableCell(FormLayout.Sized(c, _compact ? new int?(90) : null), true)
				}));
			}
		}
		val.Rows.Add(new TableRow());
		_list.Content = (Control)(object)val;
	}

	private static string TextOf(JobOption o, Control ed)
	{
		CheckBox val = (CheckBox)(object)((ed is CheckBox) ? ed : null);
		if (val == null)
		{
			DropDown val2 = (DropDown)(object)((ed is DropDown) ? ed : null);
			if (val2 == null)
			{
				TextBox val3 = (TextBox)(object)((ed is TextBox) ? ed : null);
				if (val3 != null)
				{
					return ((TextControl)val3).Text ?? "";
				}
				return "";
			}
			return o.Choices[Math.Max(0, ((ListControl)val2).SelectedIndex)];
		}
		return (val.Checked == true) ? "true" : "false";
	}

	public bool Apply(out bool changed)
	{
		((TextControl)_msg).Text = "";
		changed = false;
		foreach (var row in _rows)
		{
			JobOption item = row.opt;
			Control item2 = row.editor;
			string text = TextOf(item, item2);
			if (!_baseline.TryGetValue(item.Path, out string value) || !(value == text))
			{
				if (!JobOptions.TrySet(_job, item.Path, text, out string error))
				{
					((TextControl)_msg).Text = error;
					item2.Focus();
					return false;
				}
				changed = true;
				_baseline[item.Path] = text;
			}
		}
		return true;
	}

	public bool Apply()
	{
		bool changed;
		return Apply(out changed);
	}

	public void Refresh()
	{
		foreach (var row in _rows)
		{
			JobOption item = row.opt;
			Control item2 = row.editor;
			CheckBox val = (CheckBox)(object)((item2 is CheckBox) ? item2 : null);
			if (val == null)
			{
				DropDown val2 = (DropDown)(object)((item2 is DropDown) ? item2 : null);
				if (val2 == null)
				{
					TextBox val3 = (TextBox)(object)((item2 is TextBox) ? item2 : null);
					if (val3 != null)
					{
						((TextControl)val3).Text = item.GetText(_job);
					}
				}
				else
				{
					((ListControl)val2).SelectedIndex = Math.Max(0, Array.IndexOf<string>(item.Choices, item.Get(_job)?.ToString()));
				}
			}
			else
			{
				object obj = item.Get(_job);
				val.Checked = obj is bool && (bool)obj;
			}
			_baseline[item.Path] = TextOf(item, item2);
		}
	}
}
