using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.Commands;
using Rhino.UI;
using Terra.Core;
using Terra.UI;

namespace Terra.Plugin;

[Guid("1f8fa0ba-cfdc-4102-823a-6ceddd5f9c6e")]
public sealed class TerrainPanelView : Panel
{
	public const string PanelGuid = "1f8fa0ba-cfdc-4102-823a-6ceddd5f9c6e";

	public static readonly Guid PanelId = new Guid("1f8fa0ba-cfdc-4102-823a-6ceddd5f9c6e");

	private const int MinRefreshMs = 400;

	private const int ThemePollMs = 1500;

	private readonly PanelReader _reader = new PanelReader();

	private Label _badge;

	private Label _oneLine;

	private readonly Dictionary<string, Label> _values = new Dictionary<string, Label>();

	private Panel _settingsHost;

	private SettingsPanel? _settings;

	private Job _defaults = new Job();

	private bool _dirty = true;

	private bool _hooked;

	private bool _dark;

	private long _lastRefresh;

	private long _lastThemePoll;

	private bool _settingsStale;

	public TerrainPanelView()
	{
		Loc.French = Help.French;
		_dark = IsDark();
		Accessibility.Dark = _dark;
		Build();
		Hook();
	}

	private static bool IsDark()
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		Color windowBackground = SystemColors.WindowBackground;
		return 0.2126 * (double)windowBackground.R + 0.7152 * (double)windowBackground.G + 0.0722 * (double)windowBackground.B < 0.45;
	}

	protected override void OnLoad(EventArgs e)
	{
		base.OnLoad(e);
		Hook();
		_dirty = true;
	}

	protected override void OnUnLoad(EventArgs e)
	{
		Unhook();
		base.OnUnLoad(e);
	}

	private void Hook()
	{
		if (!_hooked)
		{
			_hooked = true;
			RhinoApp.Idle += OnIdle;
			RhinoDoc.EndOpenDocument += OnChanged;
			RhinoDoc.CloseDocument += OnChanged;
			RhinoDoc.NewDocument += OnChanged;
			RhinoDoc.ActiveDocumentChanged += OnChanged;
			RhinoDoc.AddRhinoObject += OnChanged;
			RhinoDoc.DeleteRhinoObject += OnChanged;
			RhinoDoc.UndeleteRhinoObject += OnChanged;
			RhinoDoc.ReplaceRhinoObject += OnChanged;
			RhinoDoc.ModifyObjectAttributes += OnChanged;
			RhinoDoc.SelectObjects += OnChanged;
			RhinoDoc.DeselectObjects += OnChanged;
			RhinoDoc.DeselectAllObjects += OnChanged;
			Rhino.Commands.Command.UndoRedo += OnChanged;
			Rhino.Commands.Command.EndCommand += OnCommandEnded;
		}
	}

	private void Unhook()
	{
		if (_hooked)
		{
			_hooked = false;
			RhinoApp.Idle -= OnIdle;
			RhinoDoc.EndOpenDocument -= OnChanged;
			RhinoDoc.CloseDocument -= OnChanged;
			RhinoDoc.NewDocument -= OnChanged;
			RhinoDoc.ActiveDocumentChanged -= OnChanged;
			RhinoDoc.AddRhinoObject -= OnChanged;
			RhinoDoc.DeleteRhinoObject -= OnChanged;
			RhinoDoc.UndeleteRhinoObject -= OnChanged;
			RhinoDoc.ReplaceRhinoObject -= OnChanged;
			RhinoDoc.ModifyObjectAttributes -= OnChanged;
			RhinoDoc.SelectObjects -= OnChanged;
			RhinoDoc.DeselectObjects -= OnChanged;
			RhinoDoc.DeselectAllObjects -= OnChanged;
			Rhino.Commands.Command.UndoRedo -= OnChanged;
			Rhino.Commands.Command.EndCommand -= OnCommandEnded;
		}
	}

	private void OnChanged(object? sender, EventArgs e)
	{
		_dirty = true;
	}

	private void OnCommandEnded(object? sender, CommandEventArgs e)
	{
		_dirty = true;
		if (e.CommandEnglishName.StartsWith("Terrain", StringComparison.Ordinal))
		{
			_settingsStale = true;
		}
	}

	private static long Now()
	{
		return Stopwatch.GetTimestamp() / (Stopwatch.Frequency / 1000);
	}

	private void OnIdle(object? sender, EventArgs e)
	{
		try
		{
			long num = Now();
			if (num - _lastThemePoll >= 1500)
			{
				_lastThemePoll = num;
				if (IsDark() != _dark)
				{
					_dark = IsDark();
					Accessibility.Dark = _dark;
					Build();
					_dirty = true;
				}
			}
			if (_dirty && num - _lastRefresh >= 400 && Panels.IsPanelVisible(PanelId))
			{
				_dirty = false;
				_lastRefresh = num;
				if (_settingsStale)
				{
					_settingsStale = false;
					BuildSettings();
				}
				RefreshHeader();
			}
		}
		catch (Exception ex)
		{
			_dirty = false;
			TerraPlugin.Log("panel refresh failed: " + ex.Message);
		}
	}

	public void RefreshHeader()
	{
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		PanelSummary panelSummary = _reader.Read(RhinoDoc.ActiveDoc);
		((TextControl)_badge).Text = panelSummary.BadgeWord;
		((TextControl)_badge).TextColor = Color.FromArgb(panelSummary.BadgeColor);
		foreach (var (key, text) in PanelModel.Rows(panelSummary))
		{
			if (_values.TryGetValue(key, out Label value))
			{
				((TextControl)value).Text = text;
			}
		}
		string toolTip = PanelModel.OneLine(panelSummary);
		((TextControl)_oneLine).Text = (panelSummary.HasTerrain ? "" : Loc.T("panel.none"));
		((Control)_oneLine).Visible = !panelSummary.HasTerrain;
		((Control)_badge).ToolTip = toolTip;
	}

	private static Font Body(bool bold = false)
	{
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_002a: Expected O, but got Unknown
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Expected O, but got Unknown
		float value = Accessibility.Scaled(9f);
		if (bold)
		{
			return new Font((SystemFont)1, (float?)value, (FontDecoration)0);
		}
		return new Font((SystemFont)0, (float?)value, (FontDecoration)0);
	}

	/// <summary>The thin line between two blocks of the panel.</summary>
	private static Panel Divider()
	{
		return new Panel
		{
			Height = 1,
			BackgroundColor = Color.FromArgb(Accessibility.Palette.HintText)
		};
	}

	private static Label Heading(string text)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Expected O, but got Unknown
		return new Label
		{
			Text = text,
			Font = Body(bold: true),
			TextColor = Color.FromArgb(Accessibility.Palette.Navy)
		};
	}

	private void Build()
	{
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_003f: Expected O, but got Unknown
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_0058: Unknown result type (might be due to invalid IL or missing references)
		//IL_005e: Unknown result type (might be due to invalid IL or missing references)
		//IL_006d: Expected O, but got Unknown
		//IL_006d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		//IL_0080: Expected O, but got Unknown
		//IL_00a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c9: Expected O, but got Unknown
		//IL_00e6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ff: Unknown result type (might be due to invalid IL or missing references)
		//IL_0105: Unknown result type (might be due to invalid IL or missing references)
		//IL_0114: Expected O, but got Unknown
		//IL_011a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0120: Expected O, but got Unknown
		//IL_0120: Unknown result type (might be due to invalid IL or missing references)
		//IL_012a: Expected O, but got Unknown
		//IL_0144: Unknown result type (might be due to invalid IL or missing references)
		//IL_0149: Unknown result type (might be due to invalid IL or missing references)
		//IL_014b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0155: Unknown result type (might be due to invalid IL or missing references)
		//IL_0158: Unknown result type (might be due to invalid IL or missing references)
		//IL_0163: Expected O, but got Unknown
		//IL_01e0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ff: Expected O, but got Unknown
		//IL_0354: Unknown result type (might be due to invalid IL or missing references)
		//IL_0359: Unknown result type (might be due to invalid IL or missing references)
		//IL_036e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0375: Unknown result type (might be due to invalid IL or missing references)
		//IL_0381: Expected O, but got Unknown
		//IL_0397: Unknown result type (might be due to invalid IL or missing references)
		//IL_03a1: Expected O, but got Unknown
		//IL_03ad: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_03c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_03d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_03df: Expected O, but got Unknown
		//IL_0406: Unknown result type (might be due to invalid IL or missing references)
		//IL_040b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0412: Unknown result type (might be due to invalid IL or missing references)
		//IL_0419: Unknown result type (might be due to invalid IL or missing references)
		//IL_0420: Unknown result type (might be due to invalid IL or missing references)
		//IL_042c: Expected O, but got Unknown
		//IL_02a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ab: Expected O, but got Unknown
		//IL_02c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d3: Expected O, but got Unknown
		//IL_030a: Unknown result type (might be due to invalid IL or missing references)
		//IL_030f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0312: Unknown result type (might be due to invalid IL or missing references)
		//IL_031c: Unknown result type (might be due to invalid IL or missing references)
		//IL_032e: Expected O, but got Unknown
		//IL_02ff: Unknown result type (might be due to invalid IL or missing references)
		//IL_0309: Expected O, but got Unknown
		_values.Clear();
		_badge = new Label
		{
			Font = Body(bold: true),
			Text = PanelModel.Word(PanelBadge.None),
			TextColor = Color.FromArgb(PanelModel.Color(PanelBadge.None))
		};
		_oneLine = new Label
		{
			Font = Body(),
			Wrap = (WrapMode)1,
			TextColor = Color.FromArgb(Accessibility.Palette.HintText)
		};
		TableLayout val = new TableLayout
		{
			Spacing = new Size(8, 2)
		};
		foreach (var item2 in PanelModel.Rows(PanelModel.Empty))
		{
			string item = item2.Label;
			Label val2 = new Label
			{
				Font = Body(),
				Text = "-",
				Wrap = (WrapMode)0
			};
			_values[item] = val2;
			val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[2]
			{
				(TableCell)((Control)new Label
				{
					Text = item,
					Font = Body(),
					TextColor = Color.FromArgb(Accessibility.Palette.HintText)
				}),
				new TableCell((Control)(object)val2, true)
			}));
		}
		TableLayout val3 = new TableLayout
		{
			Padding = new Padding(8),
			Spacing = new Size(6, 6)
		};
		// the blocks, in the order of PanelLayout.HeadingKeys: Where, Current terrain, Actions, What do you want to do, More tools, Quick settings; a thin line above each heading
		AddRow(val3, (Control?)(object)new PlaceBox(new PanelPlaceHost()));
		AddRow(val3, (Control?)(object)Divider());
		AddRow(val3, (Control?)(object)Heading(Loc.T("panel.job")));
		AddRow(val3, (Control?)(object)_badge);
		AddRow(val3, (Control?)(object)_oneLine);
		AddRow(val3, (Control?)(object)val);
		AddRow(val3, (Control?)(object)Divider());
		AddRow(val3, (Control?)(object)Heading(Loc.T("panel.actions")));
		foreach (PanelAction item3 in PanelActions.Front)
		{
			Button val4 = Make(item3);
			((Control)val4).Height = 34;
			AddRow(val3, (Control?)(object)val4);
		}
		// "What do you want to do?": the city, trees, lawns, garden, people, sun, site report, pictures, materials and the words command, in two drop-down lists
		AddRow(val3, (Control?)(object)Divider());
		AddRow(val3, (Control?)(object)Heading(Loc.T("tools.title")));
		AddRow(val3, (Control?)(object)new ToolPickerView(afterBuild: false, Run));
		TableLayout val5 = new TableLayout
		{
			Padding = new Padding(2),
			Spacing = new Size(6, 6)
		};
		string[] groups = PanelActions.Groups;
		foreach (string group in groups)
		{
			List<PanelAction> list = PanelActions.More.Where((PanelAction a) => a.Group == group).ToList();
			if (list.Count == 0)
			{
				continue;
			}
			AddRow(val5, (Control?)(object)Heading(Loc.T("panel.group." + group)));
			List<Button> list2 = list.Select(Make).ToList();
			for (int j = 0; j < list2.Count; j += 2)
			{
				List<Button> list3 = list2.Skip(j).Take(2).ToList();
				TableRow val6 = new TableRow();
				foreach (Button item4 in list3)
				{
					val6.Cells.Add(new TableCell((Control)(object)item4, true));
				}
				if (list3.Count == 1)
				{
					val6.Cells.Add(new TableCell((Control)null, true));
				}
				AddRow(val5, (Control?)new TableLayout
				{
					Spacing = new Size(6, 6),
					Rows = { val6 }
				});
			}
		}
		AddRow(val3, (Control?)(object)Divider());
		AddRow(val3, (Control?)new Expander
		{
			Header = (Control)(object)Heading(Loc.T("panel.more")),
			Content = (Control)(object)val5,
			Expanded = false
		});
		AddRow(val3, (Control?)(object)Divider());
		AddRow(val3, (Control?)(object)Heading(Loc.T("panel.settings")));
		_settingsHost = new Panel();
		AddRow(val3, (Control?)(object)_settingsHost);
		Button val7 = new Button
		{
			Text = Loc.T("panel.apply"),
			ToolTip = Loc.T("panel.apply.tip"),
			Font = Body()
		};
		val7.Click += delegate
		{
			ApplySettings();
		};
		AddRow(val3, (Control?)(object)val7);
		AddRow(val3, null);
		BuildSettings();
		((Panel)this).Content = (Control)new Scrollable
		{
			Border = (BorderType)2,
			Content = (Control)(object)val3,
			ExpandContentWidth = true,
			ExpandContentHeight = false
		};
	}

	private static void AddRow(TableLayout t, Control? c)
	{
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_002a: Expected O, but got Unknown
		//IL_002a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Expected O, but got Unknown
		//IL_0009: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Expected O, but got Unknown
		if (c == null)
		{
			t.Rows.Add(new TableRow());
			return;
		}
		t.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell(c, true)
		}));
	}

	private Button Make(PanelAction a)
	{
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Expected O, but got Unknown
		//IL_005e: Unknown result type (might be due to invalid IL or missing references)
		//IL_006e: Unknown result type (might be due to invalid IL or missing references)
		PanelAction a2 = a;
		Button val = new Button
		{
			Text = a2.Label,
			ToolTip = a2.Tip,
			Font = Body(a2.Primary)
		};
		if (a2.Primary)
		{
			((Control)val).BackgroundColor = Color.FromArgb(Accessibility.Palette.PrimaryButton);
			((TextControl)val).TextColor = Color.FromArgb(Accessibility.Palette.PrimaryText);
		}
		val.Click += delegate
		{
			Run(a2);
		};
		return val;
	}

	private static void Run(PanelAction a)
	{
		try
		{
			if (!RhinoApp.RunScript(a.Script, true))
			{
				RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainPanelView.1", a.Command));
			}
		}
		catch (Exception ex)
		{
			TerraPlugin.Log("panel button " + a.Command + " failed: " + ex.Message);
		}
	}

	private void BuildSettings()
	{
		_defaults = TerraPlugin.Instance.LoadDefaults();
		_settings = new SettingsPanel(_defaults, (IReadOnlyCollection<string>?)(object)PanelActions.QuickSettings);
		if (Accessibility.FontScale != 1.0)
		{
			Scale((Control)(object)_settings);
		}
		_settingsHost.Content = (Control)(object)_settings;
	}

	private void ApplySettings()
	{
		if (_settings != null && _settings.Apply(out var changed) && changed)
		{
			TerraPlugin.Instance.SaveDefaults(_defaults);
			RhinoApp.WriteLine(Loc.T("panel.applied"));
		}
	}

	private static void Scale(Control root)
	{
		Visit(root);
		static void Visit(Control c)
		{
			Label val = (Label)(object)((c is Label) ? c : null);
			if (val == null)
			{
				CheckBox val2 = (CheckBox)(object)((c is CheckBox) ? c : null);
				if (val2 == null)
				{
					TextBox val3 = (TextBox)(object)((c is TextBox) ? c : null);
					if (val3 == null)
					{
						DropDown val4 = (DropDown)(object)((c is DropDown) ? c : null);
						if (val4 != null)
						{
							((CommonControl)val4).Font = Body();
						}
					}
					else
					{
						((CommonControl)val3).Font = Body();
					}
				}
				else
				{
					((CommonControl)val2).Font = Body();
				}
			}
			else
			{
				((CommonControl)val).Font = Body();
			}
			Container val5 = (Container)(object)((c is Container) ? c : null);
			if (val5 != null)
			{
				foreach (Control child in val5.Children)
				{
					Visit(child);
				}
			}
		}
	}
}
