using System;
using System.Collections.Generic;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;
using Terra.Materials;

namespace Terra.UI;

public enum MaterialDialogAction
{
	/// <summary>Exit: leave the window and the command.</summary>
	Close,
	/// <summary>Back: leave the window and return to the options of the command (the line where surfaces are picked).</summary>
	Back,
	Apply,
	Pick,
	Undo,
	Export,
	ApplySky
}

public sealed class MaterialDialogResult
{
	public MaterialDialogAction Action { get; set; }

	public MaterialOptions Options { get; set; }

	public bool OnSkyTab { get; set; }
}

/// <summary>
/// The material and sky window: search and pick a material, see it lit, adjust size, rotation, shine, relief and tint with sliders,
/// then apply. Scrolls when the screen is small; every text comes from the string catalog (English and French).
/// </summary>
public sealed class MaterialDialog : Dialog<MaterialDialogResult>
{
	private readonly MaterialOptions _o;

	private readonly bool _french;

	private readonly int _selected;

	private readonly TextBox _search = new TextBox();

	private readonly DropDown _category = new DropDown();

	private readonly ListBox _list = new ListBox();

	private readonly ImageView _preview = new ImageView();

	private readonly Label _info = new Label { Wrap = WrapMode.Word };

	private readonly Slider _scale = new Slider { MinValue = 0, MaxValue = 100 };

	private readonly Label _scaleText = new Label();

	private readonly Slider _rotation = new Slider { MinValue = -180, MaxValue = 180 };

	private readonly Label _rotationText = new Label();

	private readonly Slider _rough = new Slider { MinValue = -50, MaxValue = 50 };

	private readonly Slider _relief = new Slider { MinValue = 0, MaxValue = 300 };

	private readonly Label _reliefText = new Label();

	private readonly DropDown _tint = new DropDown();

	private readonly Slider _tintStrength = new Slider { MinValue = 0, MaxValue = 100 };

	private readonly DropDown _size = new DropDown();

	private readonly CheckBox _vary = new CheckBox();

	private readonly CheckBox _auto = new CheckBox();

	private readonly CheckBox _split = new CheckBox();

	private readonly NumericStepper _seed = new NumericStepper { MinValue = 0, MaxValue = 2147483647, DecimalPlaces = 0 };

	private readonly Label _selectedText = new Label();

	private readonly ListBox _skyList = new ListBox();

	private readonly ImageView _skyPreview = new ImageView();

	private readonly Label _skyInfo = new Label { Wrap = WrapMode.Word };

	private readonly DropDown _skyWidth = new DropDown();

	private readonly Slider _skyExposure = new Slider { MinValue = 0, MaxValue = 100 };

	private readonly CheckBox _skyLight = new CheckBox();

	private TabControl _tabs;

	private readonly Panel _buttonHost = new Panel();

	private StackLayout _materialButtons;

	private StackLayout _skyButtons;

	private bool _loading;


	public MaterialDialog(MaterialOptions options, int selectedCount, bool startOnSky)
	{
		_french = Loc.French;
		_o = Clone(options ?? new MaterialOptions());
		_selected = selectedCount;
		Title = Loc.T("mat.dlg.title");
		Resizable = true;
		Padding = new Padding(8);
		int w;
		int h;
		int minW;
		int minH;
		Screen screen = Screen.PrimaryScreen;
		RectangleF area = screen != null ? screen.WorkingArea : new RectangleF(0, 0, 1366, 768);
		DialogModel.WindowSize(area.Width, area.Height, out w, out h, out minW, out minH);
		ClientSize = new Size(w, h);
		MinimumSize = new Size(minW, minH);
		_tabs = new TabControl();
		_tabs.Pages.Add(new TabPage { Text = Loc.T("mat.dlg.tab.material"), Content = new Scrollable { Border = BorderType.None, ExpandContentWidth = true, ExpandContentHeight = false, Content = BuildMaterialTab() } });
		_tabs.Pages.Add(new TabPage { Text = Loc.T("mat.dlg.tab.sky"), Content = new Scrollable { Border = BorderType.None, ExpandContentWidth = true, ExpandContentHeight = false, Content = BuildSkyTab() } });
		// the buttons sit outside the scrolling tabs, so Apply and Close stay in view on a small screen at large text
		_tabs.SelectedIndexChanged += delegate { ShowButtonsFor(_tabs.SelectedIndex); };
		Content = new TableLayout
		{
			Spacing = new Size(6, 6),
			Rows =
			{
				new TableRow(_tabs) { ScaleHeight = true },
				new TableRow(_buttonHost)
			}
		};
		_tabs.SelectedIndex = startOnSky ? 1 : 0;
		ShowButtonsFor(_tabs.SelectedIndex);
		Load(_o);
	}

	private void ShowButtonsFor(int tab)
	{
		_buttonHost.Content = tab == 1 ? _skyButtons : _materialButtons;
		if (_closeButtons != null && _closeButtons.Count == 2)
		{
			AbortButton = _closeButtons[tab == 1 ? 1 : 0];
		}
	}

	private static MaterialOptions Clone(MaterialOptions o)
	{
		return new MaterialOptions
		{
			Material = o.Material, PatternScale = o.PatternScale, Rotation = o.Rotation, Tint = o.Tint, TintStrength = o.TintStrength, RoughnessShift = o.RoughnessShift, Relief = o.Relief, TextureSize = o.TextureSize, VaryPerObject = o.VaryPerObject, AutoPick = o.AutoPick, SplitPickedFaces = o.SplitPickedFaces, Seed = o.Seed, Sky = o.Sky, SkyWidth = o.SkyWidth, SkyExposure = o.SkyExposure, SkyLighting = o.SkyLighting
		};
	}

	private Button Btn(string key, MaterialDialogAction action, bool isDefault = false)
	{
		Button b = new Button { Text = Loc.T(key) };
		b.Click += delegate
		{
			Finish(action);
		};
		if (isDefault)
		{
			DefaultButton = b;
		}
		if (action == MaterialDialogAction.Back)
		{
			// Esc goes back: the Back button of the page that is showing is the abort button (see ShowButtonsFor)
			(_closeButtons ??= new List<Button>()).Add(b);
		}
		return b;
	}

	private List<Button> _closeButtons;

	private void Finish(MaterialDialogAction action)
	{
		Read();
		Close(new MaterialDialogResult { Action = action, Options = _o, OnSkyTab = _tabs.SelectedIndex == 1 });
	}

	private Control Row(string labelKey, Control c, string tipKey = null)
	{
		Label l = new Label { Text = Loc.T(labelKey), Wrap = WrapMode.Word, Width = 190 };
		if (tipKey != null)
		{
			l.ToolTip = Loc.T(tipKey);
			c.ToolTip = Loc.T(tipKey);
		}
		return new TableLayout { Spacing = new Size(8, 2), Rows = { new TableRow(new TableCell(l, false), new TableCell(c, true)) } };
	}

	private Control SliderRow(string labelKey, Slider s, Label value, string tipKey)
	{
		s.ToolTip = Loc.T(tipKey);
		return Row(labelKey, new TableLayout { Spacing = new Size(6, 0), Rows = { new TableRow(new TableCell(s, true), new TableCell(value, false)) } }, tipKey);
	}

	private Control BuildMaterialTab()
	{
		_search.PlaceholderText = Loc.T("mat.dlg.search");
		_search.ToolTip = Loc.T("mat.dlg.search.tip");
		_search.TextChanged += delegate
		{
			FillList();
		};
		_category.Items.Add(new ListItem { Text = Loc.T("mat.dlg.category.all"), Key = "" });
		foreach (MaterialCategory c in MaterialPicker.Categories)
		{
			_category.Items.Add(new ListItem { Text = MaterialPicker.CategoryName(c, _french), Key = c.ToString() });
		}
		_category.SelectedIndex = 0;
		_category.SelectedIndexChanged += delegate
		{
			FillList();
		};
		_list.Height = 260;
		_list.SelectedIndexChanged += delegate
		{
			if (_loading)
			{
				return;
			}
			ListItem it = _list.SelectedValue as ListItem;
			if (it != null)
			{
				_o.Material = it.Key;
				_auto.Checked = false;
				RefreshPreview();
			}
		};
		_preview.Size = new Size(256, 256);
		foreach (DialogModel.TintChoice t in DialogModel.Tints)
		{
			_tint.Items.Add(new ListItem { Text = t.Name(_french), Key = t.Id });
		}
		_tint.Items.Add(new ListItem { Text = Loc.T("mat.dlg.tint.custom"), Key = "custom" });
		foreach (int px in DialogModel.TextureSizes)
		{
			_size.Items.Add(new ListItem { Text = px + " px", Key = px.ToString(System.Globalization.CultureInfo.InvariantCulture) });
		}
		_vary.Text = Loc.T("mat.dlg.vary");
		_auto.Text = Loc.T("mat.dlg.auto");
		_split.Text = Loc.T("mat.dlg.split");
		_vary.ToolTip = Loc.T("mat.dlg.vary.tip");
		_auto.ToolTip = Loc.T("mat.dlg.auto.tip");
		_split.ToolTip = Loc.T("mat.dlg.split.tip");
		EventHandler<EventArgs> changed = delegate
		{
			if (!_loading)
			{
				Read();
				RefreshPreview();
			}
		};
		_scale.ValueChanged += changed;
		_rotation.ValueChanged += changed;
		_rough.ValueChanged += changed;
		_relief.ValueChanged += changed;
		_tintStrength.ValueChanged += changed;
		_tint.SelectedIndexChanged += changed;
		_size.SelectedIndexChanged += changed;
		_auto.CheckedChanged += delegate
		{
			if (!_loading)
			{
				Read();
				RefreshPreview();
			}
		};
		_selectedText.Wrap = WrapMode.Word;
		TableLayout left = new TableLayout
		{
			Spacing = new Size(6, 6),
			Rows =
			{
				new TableRow(_search),
				new TableRow(_category),
				new TableRow(new TableCell(_list, true)) { ScaleHeight = true }
			}
		};
		TableLayout right = new TableLayout
		{
			Spacing = new Size(6, 6),
			Rows =
			{
				new TableRow(new Label { Text = Loc.T("mat.dlg.preview"), Font = SystemFonts.Bold() }),
				new TableRow(_preview),
				new TableRow(_info)
			}
		};
		TableLayout settings = new TableLayout
		{
			Spacing = new Size(6, 6),
			Rows =
			{
				new TableRow(SliderRow("mat.dlg.scale", _scale, _scaleText, "mat.dlg.scale.tip")),
				new TableRow(SliderRow("mat.dlg.rotation", _rotation, _rotationText, "mat.dlg.rotation.tip")),
				new TableRow(Row("mat.dlg.rough", _rough, "mat.dlg.rough.tip")),
				new TableRow(SliderRow("mat.dlg.relief", _relief, _reliefText, "mat.dlg.relief.tip")),
				new TableRow(Row("mat.dlg.tint", _tint, "mat.dlg.tint.tip")),
				new TableRow(Row("mat.dlg.tint.strength", _tintStrength, "mat.dlg.tint.strength.tip")),
				new TableRow(Row("mat.dlg.size", _size, "mat.dlg.size.tip"))
			}
		};
		_seed.ToolTip = Loc.T("mat.dlg.seed.tip");
		Expander more = new Expander
		{
			Header = new Label { Text = Loc.T("mat.dlg.more"), Font = SystemFonts.Bold() },
			Expanded = false,
			Content = new TableLayout { Spacing = new Size(6, 6), Rows = { new TableRow(_vary), new TableRow(_auto), new TableRow(_split), new TableRow(Row("mat.dlg.seed", _seed, "mat.dlg.seed.tip")) } }
		};
		StackLayout buttons = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6 };
		_materialButtons = buttons; // shown below the scrolling tabs, never inside them
		buttons.Items.Add(Btn("mat.dlg.apply", MaterialDialogAction.Apply, true));
		buttons.Items.Add(Btn("mat.dlg.pick", MaterialDialogAction.Pick));
		buttons.Items.Add(Btn("mat.dlg.undo", MaterialDialogAction.Undo));
		buttons.Items.Add(Btn("mat.dlg.export", MaterialDialogAction.Export));
		buttons.Items.Add(Btn("mat.dlg.back", MaterialDialogAction.Back));
		buttons.Items.Add(Btn("mat.dlg.close", MaterialDialogAction.Close));
		return new TableLayout
		{
			Padding = new Padding(8),
			Spacing = new Size(8, 8),
			Rows =
			{
				new TableRow(_selectedText),
				new TableRow(new TableLayout { Spacing = new Size(12, 6), Rows = { new TableRow(new TableCell(left, true), new TableCell(right, false)) } }),
				new TableRow(settings),
				new TableRow(more),
				new TableRow()
			}
		};
	}

	private Control BuildSkyTab()
	{
		_skyList.Height = 240;
		foreach (SkySpec s in SkyLibrary.All)
		{
			_skyList.Items.Add(new ListItem { Text = s.Name(_french), Key = s.Id });
		}
		_skyList.SelectedIndexChanged += delegate
		{
			if (_loading)
			{
				return;
			}
			ListItem it = _skyList.SelectedValue as ListItem;
			if (it != null)
			{
				_o.Sky = it.Key;
				RefreshSky();
			}
		};
		_skyPreview.Size = new Size(512, 256);
		foreach (int px in DialogModel.SkyWidths)
		{
			_skyWidth.Items.Add(new ListItem { Text = px + " px", Key = px.ToString(System.Globalization.CultureInfo.InvariantCulture) });
		}
		_skyLight.Text = Loc.T("mat.dlg.sky.light");
		_skyLight.ToolTip = Loc.T("mat.dlg.sky.light.tip");
		_skyExposure.ValueChanged += delegate
		{
			if (!_loading)
			{
				Read();
				RefreshSky();
			}
		};
		StackLayout buttons = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6 };
		_skyButtons = buttons;
		buttons.Items.Add(Btn("mat.dlg.sky.apply", MaterialDialogAction.ApplySky, false));
		buttons.Items.Add(Btn("mat.dlg.back", MaterialDialogAction.Back));
		buttons.Items.Add(Btn("mat.dlg.close", MaterialDialogAction.Close));
		return new TableLayout
		{
			Padding = new Padding(8),
			Spacing = new Size(8, 8),
			Rows =
			{
				new TableRow(new Label { Text = Loc.T("mat.dlg.sky.hint"), Wrap = WrapMode.Word }),
				new TableRow(new TableLayout { Spacing = new Size(12, 6), Rows = { new TableRow(new TableCell(_skyList, false), new TableCell(new TableLayout { Spacing = new Size(6, 6), Rows = { new TableRow(_skyPreview), new TableRow(_skyInfo) } }, true)) } }),
				new TableRow(Row("mat.dlg.sky.size", _skyWidth, "mat.dlg.sky.size.tip")),
				new TableRow(Row("mat.dlg.sky.exposure", _skyExposure, "mat.dlg.sky.exposure.tip")),
				new TableRow(_skyLight),
				new TableRow()
			}
		};
	}

	private void FillList()
	{
		_loading = true;
		try
		{
			ListItem cat = _category.SelectedValue as ListItem;
			MaterialCategory? c = null;
			MaterialCategory parsed;
			if (cat != null && cat.Key.Length > 0 && Enum.TryParse(cat.Key, out parsed))
			{
				c = parsed;
			}
			IReadOnlyList<PbrMaterial> items = MaterialPicker.Visible(c, _search.Text, _french);
			_list.Items.Clear();
			foreach (PbrMaterial m in items)
			{
				_list.Items.Add(new ListItem { Text = m.Name(_french), Key = m.Id });
			}
			int idx = items.ToList().FindIndex(m => m.Id == _o.Material);
			if (idx >= 0)
			{
				_list.SelectedIndex = idx;
			}
			else if (items.Count > 0 && (_search.Text ?? "").Trim().Length > 0)
			{
				_list.SelectedIndex = 0;
				_o.Material = items[0].Id;
			}
		}
		finally
		{
			_loading = false;
		}
		RefreshPreview();
	}

	private new void Load(MaterialOptions o)
	{
		_loading = true;
		try
		{
			_scale.Value = DialogModel.SliderFromScale(o.PatternScale);
			_rotation.Value = (int)Math.Round(Math.Max(-180.0, Math.Min(180.0, o.Rotation)));
			_rough.Value = DialogModel.SliderFromRoughness(o.RoughnessShift);
			_relief.Value = DialogModel.SliderFromRelief(o.Relief);
			int ti = DialogModel.TintIndex(o.Tint);
			_tint.SelectedIndex = ti >= 0 ? ti : DialogModel.Tints.Count;
			_tintStrength.Value = (int)Math.Round(Math.Max(0.0, Math.Min(1.0, o.TintStrength)) * 100.0);
			int px = MaterialStyle.PixelsOf(o.TextureSize);
			_size.SelectedIndex = Math.Max(0, Array.IndexOf(DialogModel.TextureSizes, px));
			_vary.Checked = o.VaryPerObject;
			_auto.Checked = o.AutoPick;
			_split.Checked = o.SplitPickedFaces;
			_seed.Value = o.Seed;
			_skyWidth.SelectedIndex = Math.Max(0, Array.IndexOf(DialogModel.SkyWidths, o.SkyWidth));
			_skyExposure.Value = DialogModel.SliderFromExposure(o.SkyExposure);
			_skyLight.Checked = o.SkyLighting;
			int si = SkyLibrary.All.ToList().FindIndex(s => s.Id == o.Sky);
			_skyList.SelectedIndex = si >= 0 ? si : 0;
			_selectedText.Text = _selected > 0 ? Loc.F("mat.dlg.selected.n", _selected) : Loc.T("mat.dlg.selected.none");
		}
		finally
		{
			_loading = false;
		}
		FillList();
		RefreshSky();
	}

	private void Read()
	{
		if (_loading)
		{
			return;
		}
		_o.PatternScale = DialogModel.ScaleFromSlider(_scale.Value);
		_o.Rotation = _rotation.Value;
		_o.RoughnessShift = DialogModel.RoughnessFromSlider(_rough.Value);
		_o.Relief = DialogModel.ReliefFromSlider(_relief.Value);
		ListItem t = _tint.SelectedValue as ListItem;
		if (t != null && t.Key != "custom")
		{
			DialogModel.TintChoice choice = DialogModel.Tints.FirstOrDefault(x => x.Id == t.Key);
			_o.Tint = choice != null ? choice.Hex : "";
		}
		_o.TintStrength = _tintStrength.Value / 100.0;
		int pxi = DialogModel.TextureSizes[Math.Max(0, Math.Min(DialogModel.TextureSizes.Length - 1, _size.SelectedIndex))];
		_o.TextureSize = pxi <= 256 ? MaterialTextureSize.Px256 : (pxi <= 512 ? MaterialTextureSize.Px512 : (pxi <= 1024 ? MaterialTextureSize.Px1024 : MaterialTextureSize.Px2048));
		_o.VaryPerObject = _vary.Checked == true;
		_o.AutoPick = _auto.Checked == true;
		_o.SplitPickedFaces = _split.Checked == true;
		_o.Seed = (int)Math.Max(0, Math.Min(2147483647, _seed.Value));
		_o.SkyWidth = DialogModel.SkyWidths[Math.Max(0, Math.Min(DialogModel.SkyWidths.Length - 1, _skyWidth.SelectedIndex))];
		_o.SkyExposure = DialogModel.ExposureFromSlider(_skyExposure.Value);
		_o.SkyLighting = _skyLight.Checked == true;
	}

	private void RefreshPreview()
	{
		_scaleText.Text = Mx(DialogModel.ScaleFromSlider(_scale.Value) * 100.0) + " %";
		_rotationText.Text = _rotation.Value + "°";
		_reliefText.Text = _relief.Value + " %";
		PbrMaterial m = MaterialLibrary.Find(_o.Material) ?? MaterialLibrary.Get("brick-red");
		try
		{
			Read();
			MaterialStyle st = MaterialStyle.From(_o);
			st.Size = 256;
			BakedMaterial b = TextureBaker.Bake(m, st);
			_preview.Image = new Bitmap(SwatchRenderer.RenderPng(b, 256));
			_info.Text = m.Name(_french) + " — " + DialogModel.Describe(m, _french);
		}
		catch (Exception ex)
		{
			_info.Text = ex.Message;
		}
	}

	private static string Mx(double v)
	{
		return Math.Round(v).ToString(System.Globalization.CultureInfo.InvariantCulture);
	}

	private void RefreshSky()
	{
		SkySpec s = SkyLibrary.Find(_o.Sky) ?? SkyLibrary.All[0];
		try
		{
			SkySpec c = s.Clone();
			c.Exposure = DialogModel.ExposureFromSlider(_skyExposure.Value);
			SkyImage img = SkyBaker.Bake(c, 512);
			_skyPreview.Image = new Bitmap(img.PreviewPng(512, true));
			_skyInfo.Text = s.Name(_french) + " — " + Loc.F("mat.dlg.sky.info", Math.Round(s.SunElevationDeg), Math.Round(s.SunAzimuthDeg), Math.Round(s.CloudCover * 100.0));
		}
		catch (Exception ex)
		{
			_skyInfo.Text = ex.Message;
		}
	}
}
