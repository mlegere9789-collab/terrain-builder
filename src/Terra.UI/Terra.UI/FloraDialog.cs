using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;
using Terra.Flora;

namespace Terra.UI;

/// <summary>What the person chose in the tree, lawn or edit dialog.</summary>
public sealed class FloraDialogResult
{
	public FloraSettings Settings;

	/// <summary>Latitude entered or confirmed (NaN when still unknown).</summary>
	public double Latitude = double.NaN;

	/// <summary>True when the person pressed Back (go to the previous step); false for Next/Apply.</summary>
	public bool Back;
}

public sealed class FloraDialogContext
{
	public FloraMode Mode;

	/// <summary>Title key (flora.tree.title, flora.lawn.title, flora.edit.title).</summary>
	public string TitleKey = "flora.tree.title";

	public string IntroKey = "flora.tree.intro";

	public string NextKey = "flora.button.next";

	public bool CanGoBack;

	/// <summary>Latitude known from the model, NaN when the dialog has to ask.</summary>
	public double Latitude = double.NaN;

	/// <summary>Longitude known from the model, NaN when not known: with the latitude it gives the climate class of the place from the world map; without it the zone has to be chosen (fix round Q).</summary>
	public double Longitude = double.NaN;

	public DateTime Today = DateTime.Today;

	/// <summary>Lawn area in square metres for the yearly water volume (0 when not known yet).</summary>
	public double AreaM2;

	/// <summary>Paths of settings that are not changed by this dialog (edit with several selected objects).</summary>
	public HashSet<string> Hidden = new HashSet<string>(StringComparer.Ordinal);
}

/// <summary>One dialog for planting trees, making lawns and editing them. Every setting is a dropdown, slider, check box, stepper or text box; the rarely used ones sit under "More settings" with a search box. Scrolls, fits a 1366 x 768 screen at 150 percent, and offers Back and Exit.</summary>
public sealed class FloraDialog : Dialog<FloraDialogResult>
{
	private readonly FloraSettings _s;

	private readonly FloraDialogContext _ctx;

	private readonly HashSet<string> _invalid = new HashSet<string>(StringComparer.Ordinal);

	private readonly Label _message = new Label { TextColor = Color.FromArgb(Accessibility.Palette.Block), Wrap = WrapMode.Word };

	private readonly Button _next = new Button();

	private NumericStepper _lat;

	private readonly StackLayout _moreRows = new StackLayout { Orientation = Orientation.Vertical, Spacing = 6 };

	private TextBox _moreSearch;

	private ListBox _speciesList;

	private TextBox _speciesSearch;

	private Label _speciesInfo;

	private Label _speciesSuit;

	private Label _heightHint;

	private Panel _planHost;

	private Label _planSummary;

	private StackLayout _mixRows;

	private Label _mixTotal;

	private readonly List<MixRow> _mix = new List<MixRow>();

	private bool _loading;

	private sealed class MixRow
	{
		public DropDown Grass;

		public NumericStepper Share;
	}

	public FloraDialog(FloraSettings settings, FloraDialogContext ctx)
	{
		_s = settings;
		_ctx = ctx;
		bool french = Localization.French;
		Title = Localization.T(ctx.TitleKey);
		Resizable = true;
		Padding = new Padding(10);
		RectangleF wa = Screen.PrimaryScreen.WorkingArea;
		WindowPlacement.Rect r = FloraDialogLayout.Compute(wa.Width, wa.Height, 1.0);
		MinimumSize = new Size(r.MinWidth, r.MinHeight);
		Size = new Size(r.Width, r.Height);
		Label intro = new Label { Text = Localization.T(ctx.IntroKey), Wrap = WrapMode.Word };
		StackLayout body = new StackLayout { Orientation = Orientation.Vertical, Spacing = 8, Padding = new Padding(4) };
		body.Items.Add(new StackLayoutItem(intro));
		if (!FM.Finite(ctx.Latitude))
		{
			body.Items.Add(new StackLayoutItem(new Label { Text = Localization.T("flora.lat.unknown"), Wrap = WrapMode.Word }));
			_lat = new NumericStepper { MinValue = -90, MaxValue = 90, DecimalPlaces = 2, Increment = 0.5, Value = double.NaN };
			_lat.ValueChanged += delegate { Refresh(); };
			body.Items.Add(new StackLayoutItem(Row(Localization.T("flora.lat.label"), _lat)));
		}
		else
		{
			body.Items.Add(new StackLayoutItem(new Label { Text = FloraText.F("flora.lat.known", ctx.Latitude) }));
		}
		foreach (FormRow row in FloraForm.Rows(ctx.Mode, french, true))
		{
			if (!ctx.Hidden.Contains(row.Option.Path))
			{
				body.Items.Add(new StackLayoutItem(BuildRow(row)));
			}
		}
		if (ctx.Mode == FloraMode.Lawn)
		{
			_planSummary = new Label { Wrap = WrapMode.Word };
			_planHost = new Panel();
			body.Items.Add(new StackLayoutItem(new Label { Text = Localization.T("flora.plan.title"), Font = SystemFonts.Bold() }));
			body.Items.Add(new StackLayoutItem(_planSummary));
			body.Items.Add(new StackLayoutItem(_planHost));
			body.Items.Add(new StackLayoutItem(new Label { Text = Localization.T("flora.plan.note"), Wrap = WrapMode.Word, TextColor = Colors.Gray }));
		}
		_moreSearch = new TextBox { PlaceholderText = Localization.T("flora.search") };
		_moreSearch.TextChanged += delegate { RebuildMore(); };
		StackLayout moreBody = new StackLayout { Orientation = Orientation.Vertical, Spacing = 6, Padding = new Padding(6) };
		moreBody.Items.Add(new StackLayoutItem(_moreSearch));
		moreBody.Items.Add(new StackLayoutItem(_moreRows));
		Expander more = new Expander { Header = new Label { Text = Localization.T("flora.more"), Font = SystemFonts.Bold() }, Content = moreBody, Expanded = false };
		body.Items.Add(new StackLayoutItem(more));
		body.Items.Add(new StackLayoutItem(_message));
		Scrollable scroll = FormLayout.Scroll(body);
		Button exit = new Button { Text = Localization.T("flora.button.exit") };
		exit.Click += delegate { Close(null); };
		Button back = new Button { Text = Localization.T("flora.button.back"), Enabled = ctx.CanGoBack };
		back.Click += delegate
		{
			FloraDialogResult res = Result();
			res.Back = true;
			Close(res);
		};
		Button reset = new Button { Text = Localization.T("flora.button.reset") };
		reset.Click += delegate
		{
			FloraSettings fresh = new FloraSettings();
			foreach (FloraOption o in FloraSettings.Options)
			{
				if (o.Path != "Tree.Latitude" && !ctx.Hidden.Contains(o.Path) && (ctx.Mode == FloraMode.Tree) == o.Path.StartsWith("Tree.", StringComparison.Ordinal))
				{
					_s.Set(o.Path, fresh.Get(o.Path));
				}
			}
			LoadControls();
		};
		_next.Text = Localization.T(ctx.NextKey);
		_next.Click += delegate { Close(Result()); };
		DefaultButton = _next;
		AbortButton = exit;
		StackLayout buttons = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 8 };
		buttons.Items.Add(new StackLayoutItem(exit));
		buttons.Items.Add(new StackLayoutItem(back));
		buttons.Items.Add(new StackLayoutItem(reset));
		buttons.Items.Add(new StackLayoutItem(null, true));
		buttons.Items.Add(new StackLayoutItem(_next));
		Content = new TableLayout
		{
			Spacing = new Size(0, 8),
			Rows = { new TableRow(scroll) { ScaleHeight = true }, new TableRow(buttons) }
		};
		RebuildMore();
		LoadControls();
		Refresh();
	}

	private new FloraDialogResult Result()
	{
		FloraDialogResult r = new FloraDialogResult();
		r.Settings = _s;
		r.Latitude = _lat != null ? (double.IsNaN(_lat.Value) ? double.NaN : _lat.Value) : _ctx.Latitude;
		if (_lat != null && !double.IsNaN(_lat.Value))
		{
			_s.Set("Tree.Latitude", FM.Inv(_lat.Value));
		}
		return r;
	}

	private static Control Row(string label, Control c)
	{
		TableLayout t = new TableLayout { Spacing = new Size(8, 4) };
		t.Rows.Add(new TableRow(new TableCell(new Label { Text = label, Wrap = WrapMode.Word }, false), new TableCell(c, true)));
		return t;
	}

	private void Set(string path, string value)
	{
		if (_loading)
		{
			return;
		}
		try
		{
			_s.Set(path, value);
			_invalid.Remove(path);
		}
		catch (TerraException ex)
		{
			_invalid.Add(path);
			_message.Text = ex.Msg.ToString();
		}
		Refresh();
	}

	/// <summary>Updates the Next button, the message line and the lawn plan after any change.</summary>
	private void Refresh()
	{
		if (_invalid.Count == 0)
		{
			_message.Text = "";
		}
		bool needLat = _lat != null && double.IsNaN(_lat.Value);
		_next.Enabled = _invalid.Count == 0 && !needLat && (_ctx.Mode != FloraMode.Lawn || MixTotalOk());
		if (_speciesList != null)
		{
			UpdateSpeciesInfo();
		}
		if (_ctx.Mode == FloraMode.Lawn && _planHost != null)
		{
			UpdatePlan();
		}
	}

	private double LatitudeNow()
	{
		if (_lat != null)
		{
			return double.IsNaN(_lat.Value) ? double.NaN : _lat.Value;
		}
		return _ctx.Latitude;
	}

	/// <summary>The longitude of the model's place; the dialog only asks for a latitude (a typed latitude has no longitude, so the zone then comes from the climate-zone choice or stays unknown).</summary>
	private double LongitudeNow()
	{
		return (_lat != null && !double.IsNaN(_lat.Value)) ? double.NaN : _ctx.Longitude;
	}

	private string ZoneNow()
	{
		return FloraSite.Zone(_s.Get("Lawn.ClimateZone"), LatitudeNow(), LongitudeNow());
	}

	private Control BuildRow(FormRow row)
	{
		FloraOption o = row.Option;
		string path = o.Path;
		Control editor;
		switch (row.Control)
		{
			case ControlKind.SpeciesPicker:
				return BuildSpecies(row);
			case ControlKind.MixEditor:
				return BuildMix(row);
			case ControlKind.Check:
				{
					CheckBox c = new CheckBox { Text = row.Label };
					c.Tag = path;
					c.CheckedChanged += delegate { Set(path, c.Checked == true ? "true" : "false"); };
					return Tip(c, row);
				}
			case ControlKind.Dropdown:
				{
					DropDown d = new DropDown();
					foreach (KeyValuePair<string, string> kv in row.Items)
					{
						d.Items.Add(new ListItem { Key = kv.Key, Text = kv.Value });
					}
					d.Tag = path;
					d.SelectedKeyChanged += delegate { if (d.SelectedKey != null) { Set(path, d.SelectedKey); } };
					editor = d;
					break;
				}
			case ControlKind.Slider:
				{
					int steps = (int)Math.Round((row.Max - row.Min) / row.Step);
					Slider sl = new Slider { MinValue = 0, MaxValue = steps };
					NumericStepper ns = new NumericStepper { MinValue = row.Min, MaxValue = row.Max, DecimalPlaces = row.Decimals, Increment = row.Step };
					bool sync = false;
					sl.ValueChanged += delegate
					{
						if (sync)
						{
							return;
						}
						sync = true;
						ns.Value = row.Min + sl.Value * row.Step;
						sync = false;
						Set(path, FM.Inv(ns.Value));
					};
					ns.ValueChanged += delegate
					{
						if (sync)
						{
							return;
						}
						sync = true;
						sl.Value = (int)Math.Round((ns.Value - row.Min) / row.Step);
						sync = false;
						Set(path, FM.Inv(ns.Value));
					};
					sl.Tag = path;
					ns.Tag = path;
					TableLayout t = new TableLayout { Spacing = new Size(8, 0) };
					t.Rows.Add(new TableRow(new TableCell(sl, true), new TableCell(ns, false)));
					editor = t;
					break;
				}
			case ControlKind.Stepper:
				{
					NumericStepper ns = new NumericStepper { MinValue = row.Min, MaxValue = row.Max, DecimalPlaces = row.Decimals, Increment = row.Step };
					ns.Tag = path;
					ns.ValueChanged += delegate { Set(path, FM.Inv(ns.Value)); };
					editor = ns;
					break;
				}
			default:
				{
					TextBox tb = new TextBox();
					tb.Tag = path;
					tb.TextChanged += delegate { Set(path, tb.Text); };
					editor = tb;
					break;
				}
		}
		StackLayout s = new StackLayout { Orientation = Orientation.Vertical, Spacing = 2 };
		s.Items.Add(new StackLayoutItem(new Label { Text = row.Label, Font = SystemFonts.Bold() }));
		s.Items.Add(new StackLayoutItem(editor));
		s.Items.Add(new StackLayoutItem(new Label { Text = row.Tip, Wrap = WrapMode.Word, TextColor = Colors.Gray }));
		return s;
	}

	private static Control Tip(Control c, FormRow row)
	{
		StackLayout s = new StackLayout { Orientation = Orientation.Vertical, Spacing = 2 };
		s.Items.Add(new StackLayoutItem(c));
		s.Items.Add(new StackLayoutItem(new Label { Text = row.Tip, Wrap = WrapMode.Word, TextColor = Colors.Gray }));
		return s;
	}

	// ------------------------------------------------------------------ species

	private Control BuildSpecies(FormRow row)
	{
		_speciesSearch = new TextBox { PlaceholderText = Localization.T("flora.species.search") };
		_speciesList = new ListBox { Height = 160 };
		_speciesInfo = new Label { Wrap = WrapMode.Word };
		_speciesSuit = new Label { Wrap = WrapMode.Word };
		_heightHint = new Label { Wrap = WrapMode.Word, TextColor = Colors.Gray };
		FillSpecies(_s.Get("Tree.Species"));
		_speciesSearch.TextChanged += delegate { FillSpecies(_s.Get("Tree.Species")); };
		_speciesList.SelectedIndexChanged += delegate
		{
			if (_loading || _speciesList.SelectedIndex < 0)
			{
				return;
			}
			ListItem it = (ListItem)_speciesList.Items[_speciesList.SelectedIndex];
			Set("Tree.Species", it.Key);
		};
		StackLayout s = new StackLayout { Orientation = Orientation.Vertical, Spacing = 4 };
		s.Items.Add(new StackLayoutItem(new Label { Text = row.Label, Font = SystemFonts.Bold() }));
		s.Items.Add(new StackLayoutItem(_speciesSearch));
		s.Items.Add(new StackLayoutItem(_speciesList));
		s.Items.Add(new StackLayoutItem(_speciesInfo));
		s.Items.Add(new StackLayoutItem(_speciesSuit));
		s.Items.Add(new StackLayoutItem(_heightHint));
		s.Items.Add(new StackLayoutItem(new Label { Text = row.Tip, Wrap = WrapMode.Word, TextColor = Colors.Gray }));
		return s;
	}

	private void FillSpecies(string selectedId)
	{
		bool was = _loading;
		_loading = true;
		string zone = FloraSite.Zone("", LatitudeNow(), LongitudeNow());
		List<KeyValuePair<TreeSpecies, string>> items = FloraForm.SpeciesItems(_speciesSearch.Text, zone, Localization.French);
		_speciesList.Items.Clear();
		int sel = -1;
		for (int i = 0; i < items.Count; i++)
		{
			_speciesList.Items.Add(new ListItem { Key = items[i].Key.Id, Text = items[i].Value });
			if (items[i].Key.Id == selectedId)
			{
				sel = i;
			}
		}
		_speciesList.SelectedIndex = sel;
		_loading = was;
		if (items.Count == 0)
		{
			_speciesInfo.Text = Localization.T("flora.species.none");
		}
		else
		{
			UpdateSpeciesInfo();
		}
	}

	private void UpdateSpeciesInfo()
	{
		TreeSpecies sp = SpeciesLibrary.Find(_s.Get("Tree.Species"));
		if (sp == null || _speciesInfo == null)
		{
			return;
		}
		_speciesInfo.Text = FloraText.SpeciesInfo(sp);
		_speciesSuit.Text = FloraText.Suitability(sp, FloraSite.Zone("", LatitudeNow(), LongitudeNow()));
		_heightHint.Text = FloraText.F("flora.height.range", sp.HeightMin, sp.HeightMax) + "; " + FloraText.F("flora.height.age", Math.Round(TreeGrowth.AgeForHeight(sp, _s.Num("Tree.Height")) is double a && !double.IsInfinity(a) ? a : sp.MatureAge * 2.0));
	}

	// ------------------------------------------------------------------ grass mixture

	private Control BuildMix(FormRow row)
	{
		_mixRows = new StackLayout { Orientation = Orientation.Vertical, Spacing = 4 };
		_mixTotal = new Label { Wrap = WrapMode.Word };
		Button add = new Button { Text = Localization.T("flora.button.add") };
		add.Click += delegate { AddMixRow(null, 0); MixChanged(); };
		Button norm = new Button { Text = Localization.T("flora.button.normalise") };
		norm.Click += delegate
		{
			LawnMix m = CurrentMix().Normalised();
			SetMix(m);
			MixChanged();
		};
		Button suggest = new Button { Text = Localization.T("flora.button.suggest") };
		suggest.Click += delegate
		{
			SetMix(LawnMix.DefaultFor(ZoneNow()));
			MixChanged();
		};
		StackLayout buttons = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6 };
		buttons.Items.Add(new StackLayoutItem(add));
		buttons.Items.Add(new StackLayoutItem(norm));
		buttons.Items.Add(new StackLayoutItem(suggest));
		StackLayout s = new StackLayout { Orientation = Orientation.Vertical, Spacing = 4 };
		s.Items.Add(new StackLayoutItem(new Label { Text = Localization.T("flora.mix.title"), Font = SystemFonts.Bold() }));
		s.Items.Add(new StackLayoutItem(_mixRows));
		s.Items.Add(new StackLayoutItem(buttons));
		s.Items.Add(new StackLayoutItem(_mixTotal));
		s.Items.Add(new StackLayoutItem(new Label { Text = row.Tip, Wrap = WrapMode.Word, TextColor = Colors.Gray }));
		return s;
	}

	private LawnMix CurrentMix()
	{
		LawnMix m = new LawnMix();
		foreach (MixRow r in _mix)
		{
			if (r.Grass.SelectedKey != null)
			{
				m.Add(r.Grass.SelectedKey, r.Share.Value);
			}
		}
		return m;
	}

	private bool MixTotalOk()
	{
		if (_mix.Count == 0)
		{
			return true;
		}
		return CurrentMix().Validate() == null;
	}

	private void AddMixRow(string grassId, double percent)
	{
		MixRow r = new MixRow();
		r.Grass = new DropDown();
		foreach (GrassSpecies g in GrassLibrary.ForZone(ZoneNow()).Concat(GrassLibrary.All).Distinct())
		{
			r.Grass.Items.Add(new ListItem { Key = g.Id, Text = g.Name(Localization.French) });
		}
		r.Grass.SelectedKey = grassId ?? GrassLibrary.ForZone(ZoneNow()).Concat(GrassLibrary.All).First().Id;
		r.Share = new NumericStepper { MinValue = 0, MaxValue = 100, DecimalPlaces = 1, Increment = 5, Value = percent };
		r.Grass.SelectedKeyChanged += delegate { MixChanged(); };
		r.Share.ValueChanged += delegate { MixChanged(); };
		Button rm = new Button { Text = Localization.T("flora.button.remove") };
		MixRow captured = r;
		TableLayout line = new TableLayout { Spacing = new Size(6, 0) };
		line.Rows.Add(new TableRow(new TableCell(r.Grass, true), new TableCell(r.Share, false), new TableCell(rm, false)));
		rm.Click += delegate
		{
			_mix.Remove(captured);
			_mixRows.Items.Remove(_mixRows.Items.First((StackLayoutItem i) => i.Control == line));
			MixChanged();
		};
		_mix.Add(r);
		_mixRows.Items.Add(new StackLayoutItem(line));
	}

	private void SetMix(LawnMix m)
	{
		bool was = _loading;
		_loading = true;
		_mix.Clear();
		_mixRows.Items.Clear();
		foreach (LawnMix.Part p in m.Parts)
		{
			AddMixRow(p.GrassId, p.Percent);
		}
		_loading = was;
	}

	private void MixChanged()
	{
		if (_loading)
		{
			return;
		}
		LawnMix m = CurrentMix();
		string why = m.Validate();
		double total = m.Parts.Sum((LawnMix.Part p) => p.Percent);
		_mixTotal.Text = FloraText.F("flora.mix.total", Math.Round(total, 2)) + "  " + (why == null ? Localization.T("flora.mix.ok") : Localization.T("flora.mix.bad"));
		if (why == null)
		{
			Set("Lawn.Mix", m.ToText());
		}
		else
		{
			_invalid.Add("Lawn.Mix");
			Refresh();
		}
	}

	// ------------------------------------------------------------------ plan

	private void UpdatePlan()
	{
		try
		{
			double lat = LatitudeNow();
			string zone = ZoneNow();
			if (double.IsNaN(lat))
			{
				// no place is assumed: the plan waits for the latitude
				_planSummary.Text = Localization.T("flora.plan.needlat");
				_planHost.Content = null;
				return;
			}
			if (zone.Length == 0)
			{
				// the climate is read from the world map by the place; with no longitude and no chosen zone it is unknown, and it is never guessed from the latitude
				_planSummary.Text = Localization.T("flora.zone.unknown");
				_planHost.Content = null;
				return;
			}
			LawnSpec spec = _s.ToLawnSpec(lat, _ctx.Today, LongitudeNow());
			MonthlyClimate climate = ClimatePresets.ForZone(zone, lat);
			LawnPlan plan = LawnCare.Plan(spec.Mix, climate, spec.Care);
			double area = _ctx.AreaM2;
			string water = FloraText.F("flora.plan.water", Math.Round(plan.AnnualIrrigationGrossMm, 0), Math.Round(plan.AnnualWaterM3(Math.Max(area, 1.0)), 1));
			string seed = area > 0 ? "  " + FloraText.F("flora.plan.seed", FloraText.SeedText(new LawnResultSeed(spec.Mix.SeedKg(area)))) : "";
			_planSummary.Text = FloraText.F("flora.zone.label", zone) + (FloraSite.ZoneWasGuessed(_s.Get("Lawn.ClimateZone")) ? " (" + Localization.F("flora.zone.guess", zone) + ")" : "") + "\n" + water + "\n" + FloraText.F("flora.plan.mowings", Math.Round(plan.AnnualMowings, 0)) + "\n" + FloraText.F("flora.plan.green", Math.Round(LawnCare.GreennessOn(plan, spec.Date) * 100.0, 0)) + seed;
			TableLayout t = new TableLayout { Spacing = new Size(10, 2) };
			TableRow head = new TableRow();
			foreach (string h in FloraText.PlanHeader())
			{
				head.Cells.Add(new TableCell(new Label { Text = h, Font = SystemFonts.Bold() }, true));
			}
			t.Rows.Add(head);
			foreach (string[] line in FloraText.PlanRows(plan))
			{
				TableRow tr = new TableRow();
				foreach (string cell in line)
				{
					tr.Cells.Add(new TableCell(new Label { Text = cell }, true));
				}
				t.Rows.Add(tr);
			}
			_planHost.Content = t;
		}
		catch (Exception)
		{
			// the plan is advisory: while a setting is being typed (and is invalid) it simply keeps the last table
		}
	}

	// ------------------------------------------------------------------ more settings

	private void RebuildMore()
	{
		_moreRows.Items.Clear();
		List<FormRow> rows = FloraForm.Rows(_ctx.Mode, Localization.French, false, _moreSearch.Text).Where((FormRow r) => !_ctx.Hidden.Contains(r.Option.Path)).ToList();
		if (rows.Count == 0)
		{
			_moreRows.Items.Add(new StackLayoutItem(new Label { Text = Localization.T("flora.search.none") }));
			return;
		}
		foreach (FormRow r in rows)
		{
			_moreRows.Items.Add(new StackLayoutItem(BuildRow(r)));
		}
		LoadControls();
	}

	/// <summary>Writes the current settings into every control (used after Reset and after the list of more settings changes).</summary>
	private void LoadControls()
	{
		_loading = true;
		try
		{
			if (_speciesList != null)
			{
				FillSpecies(_s.Get("Tree.Species"));
			}
			if (_ctx.Mode == FloraMode.Lawn && _mixRows != null)
			{
				string mix = _s.Get("Lawn.Mix");
				SetMix(mix.Length == 0 ? LawnMix.DefaultFor(ZoneNow()) : LawnMix.FromText(mix));
				if (mix.Length == 0)
				{
					_s.Set("Lawn.Mix", CurrentMix().ToText());
				}
				string why = CurrentMix().Validate();
				_mixTotal.Text = FloraText.F("flora.mix.total", Math.Round(CurrentMix().Parts.Sum((LawnMix.Part p) => p.Percent), 2)) + "  " + (why == null ? Localization.T("flora.mix.ok") : Localization.T("flora.mix.bad"));
			}
			foreach (Control c in AllControls(Content))
			{
				string path = c.Tag as string;
				if (path == null)
				{
					continue;
				}
				FloraOption o = FloraSettings.Find(path);
				if (o == null)
				{
					continue;
				}
				string v = _s.Get(path);
				CheckBox cb = c as CheckBox;
				DropDown dd = c as DropDown;
				NumericStepper ns = c as NumericStepper;
				Slider sl = c as Slider;
				TextBox tb = c as TextBox;
				if (cb != null)
				{
					cb.Checked = v == "true";
				}
				else if (dd != null)
				{
					dd.SelectedKey = v;
				}
				else if (ns != null && v.Length > 0)
				{
					ns.Value = FM.ParseInv(v);
				}
				else if (sl != null && v.Length > 0)
				{
					FormRow fr = FloraForm.Row(o, Localization.French);
					sl.Value = (int)Math.Round((FM.ParseInv(v) - fr.Min) / fr.Step);
				}
				else if (tb != null)
				{
					tb.Text = v;
				}
			}
		}
		finally
		{
			_loading = false;
		}
		Refresh();
	}

	private static IEnumerable<Control> AllControls(Control root)
	{
		if (root == null)
		{
			yield break;
		}
		yield return root;
		foreach (Control c in root.VisualControls)
		{
			foreach (Control d in AllControls(c))
			{
				yield return d;
			}
		}
	}
}
