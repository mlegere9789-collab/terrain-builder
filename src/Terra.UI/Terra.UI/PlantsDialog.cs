using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;
using Terra.Flora;
using Terra.Plants;

namespace Terra.UI;

/// <summary>What the person chose in the garden dialog.</summary>
public sealed class PlantsDialogResult
{
	public PlantsSettings Settings;

	/// <summary>Latitude entered or confirmed (NaN when still unknown).</summary>
	public double Latitude = double.NaN;

	public double Longitude = double.NaN;

	/// <summary>True when the person pressed Back (go to the previous step of the command); false for the last button.</summary>
	public bool Back;
}

public sealed class PlantsDialogContext
{
	/// <summary>True for TerrainGardenSchedule: only the calendar page is shown.</summary>
	public bool CalendarOnly;

	public string TitleKey = "plants.title.garden";

	public string FinishKey = "plants.button.place";

	public bool CanGoBack;

	public double Latitude = double.NaN;

	public double Longitude = double.NaN;

	public DateTime Today = DateTime.Today;

	/// <summary>Plants whose calendar is shown in calendar-only mode.</summary>
	public List<PlantSpecies> CalendarPlants = new List<PlantSpecies>();
}

/// <summary>One dialog in four steps (site, plants, layout, calendar) for planning a garden bed. Every setting is a dropdown, slider, check box, stepper or text box; the rarely used ones sit under "More settings" with a search box. Scrolls, fits a 1366 x 768 screen at 150 percent, and offers Back and Exit.</summary>
public sealed class PlantsDialog : Dialog<PlantsDialogResult>
{
	private readonly PlantsSettings _s;

	private readonly PlantsDialogContext _ctx;

	private readonly HashSet<string> _invalid = new HashSet<string>(StringComparer.Ordinal);

	private readonly Label _message = new Label { TextColor = Color.FromArgb(Accessibility.Palette.Block), Wrap = WrapMode.Word };

	private readonly Button _next = new Button();

	private readonly Button _back = new Button();

	private readonly Label _pageTitle = new Label { Font = SystemFonts.Bold(), Wrap = WrapMode.Word };

	private readonly Panel _host = new Panel();

	private NumericStepper _lat;

	private Label _siteSummary;

	private TextBox _moreSearch;

	private readonly StackLayout _moreRows = new StackLayout { Orientation = Orientation.Vertical, Spacing = 6 };

	private TextBox _plantSearch;

	private ListBox _plantList;

	private Label _plantInfo;

	private StackLayout _chosenRows;

	private Label _chosenNote;

	private Panel _calendarHost;

	private Label _calendarSummary;

	private List<PlantSpecies> _listed = new List<PlantSpecies>();

	private List<BedEntry> _chosen = new List<BedEntry>();

	private int _page;

	private bool _loading;

	private static readonly PlantsPage[] Pages = { PlantsPage.Site, PlantsPage.Plants, PlantsPage.Layout, PlantsPage.Calendar };

	public PlantsDialog(PlantsSettings settings, PlantsDialogContext ctx)
	{
		_s = settings;
		_ctx = ctx;
		Title = Localization.T(ctx.TitleKey);
		Resizable = true;
		Padding = new Padding(10);
		RectangleF wa = Screen.PrimaryScreen.WorkingArea;
		WindowPlacement.Rect r = PlantsDialogLayout.Compute(wa.Width, wa.Height, 1.0);
		MinimumSize = new Size(r.MinWidth, r.MinHeight);
		Size = new Size(r.Width, r.Height);
		try
		{
			_chosen = PlantPalette.Parse(_s.Get("Plants.List"));
		}
		catch (TerraException)
		{
			_chosen = new List<BedEntry>();
		}
		_page = ctx.CalendarOnly ? 3 : 0;
		Button exit = new Button { Text = Localization.T("plants.button.exit") };
		exit.Click += delegate { Close(null); };
		_back.Text = Localization.T("plants.button.back");
		_back.Click += delegate { GoBack(); };
		Button reset = new Button { Text = Localization.T("plants.button.reset") };
		reset.Click += delegate { ResetPage(); };
		_next.Click += delegate { GoNext(); };
		DefaultButton = _next;
		AbortButton = exit;
		StackLayout buttons = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 8 };
		buttons.Items.Add(new StackLayoutItem(exit));
		buttons.Items.Add(new StackLayoutItem(_back));
		buttons.Items.Add(new StackLayoutItem(reset));
		buttons.Items.Add(new StackLayoutItem(null, true));
		buttons.Items.Add(new StackLayoutItem(_next));
		Scrollable scroll = FormLayout.Scroll(_host);
		Content = new TableLayout
		{
			Spacing = new Size(0, 8),
			Rows =
			{
				new TableRow(_pageTitle),
				new TableRow(scroll) { ScaleHeight = true },
				new TableRow(_message),
				new TableRow(buttons)
			}
		};
		ShowPage(_page);
	}

	private new PlantsDialogResult Result(bool back)
	{
		PlantsDialogResult r = new PlantsDialogResult();
		r.Settings = _s;
		r.Back = back;
		r.Latitude = LatitudeNow();
		r.Longitude = _ctx.Longitude;
		if (_lat != null && !double.IsNaN(_lat.Value))
		{
			_s.Set("Site.Latitude", FM.Inv(_lat.Value));
		}
		return r;
	}

	private double LatitudeNow()
	{
		if (_lat != null)
		{
			return double.IsNaN(_lat.Value) ? double.NaN : _lat.Value;
		}
		double s = _s.Num("Site.Latitude");
		return FM.Finite(s) ? s : _ctx.Latitude;
	}

	private void GoBack()
	{
		if (_page > 0 && !_ctx.CalendarOnly)
		{
			ShowPage(_page - 1);
			return;
		}
		Close(Result(true));
	}

	private void GoNext()
	{
		if (!_ctx.CalendarOnly && _page < 3)
		{
			ShowPage(_page + 1);
			return;
		}
		Close(Result(false));
	}

	private void ResetPage()
	{
		PlantsSettings fresh = new PlantsSettings();
		foreach (PlantsOption o in PlantsSettings.Options.Where((PlantsOption x) => x.Page == Pages[_page]))
		{
			if (o.Path != "Site.Latitude")
			{
				_s.Set(o.Path, fresh.Get(o.Path));
			}
		}
		if (Pages[_page] == PlantsPage.Plants)
		{
			_chosen = new List<BedEntry>();
		}
		ShowPage(_page);
	}

	private static Control Row(string label, Control c)
	{
		TableLayout t = new TableLayout { Spacing = new Size(8, 4) };
		t.Rows.Add(new TableRow(new TableCell(new Label { Text = label, Wrap = WrapMode.Word }, false), new TableCell(c, true)));
		return t;
	}

	private void ShowPage(int page)
	{
		_page = page;
		_loading = true;
		_lat = null;
		_siteSummary = null;
		_plantList = null;
		_plantSearch = null;
		_plantInfo = null;
		_chosenRows = null;
		_calendarHost = null;
		_calendarSummary = null;
		PlantsPage pg = Pages[page];
		string[] names = { "plants.page.site", "plants.page.plants", "plants.page.layout", "plants.page.calendar" };
		_pageTitle.Text = Localization.T(_ctx.CalendarOnly ? "plants.page.calendar" : names[page]);
		StackLayout body = new StackLayout { Orientation = Orientation.Vertical, Spacing = 8, Padding = new Padding(4) };
		string[] intros = { "plants.intro.site", "plants.intro.plants", "plants.intro.layout", _ctx.CalendarOnly ? "plants.intro.calendar.only" : "plants.intro.calendar" };
		body.Items.Add(new StackLayoutItem(new Label { Text = Localization.T(intros[page]), Wrap = WrapMode.Word }));
		if (pg == PlantsPage.Site)
		{
			BuildSiteHeader(body);
		}
		foreach (PlantsRow row in PlantsForm.Rows(pg, Localization.French, true))
		{
			if (row.Option.Path == "Plants.List")
			{
				body.Items.Add(new StackLayoutItem(BuildPicker(row)));
			}
			else
			{
				body.Items.Add(new StackLayoutItem(BuildRow(row)));
			}
		}
		if (pg == PlantsPage.Calendar)
		{
			BuildCalendar(body);
		}
		if (pg == PlantsPage.Plants)
		{
			body.Items.Add(new StackLayoutItem(new Label { Text = Localization.T("plants.disclaimer"), Wrap = WrapMode.Word, TextColor = Colors.Gray }));
		}
		_moreSearch = new TextBox { PlaceholderText = Localization.T("plants.search") };
		_moreSearch.TextChanged += delegate { RebuildMore(); };
		StackLayout moreBody = new StackLayout { Orientation = Orientation.Vertical, Spacing = 6, Padding = new Padding(6) };
		moreBody.Items.Add(new StackLayoutItem(_moreSearch));
		moreBody.Items.Add(new StackLayoutItem(_moreRows));
		Expander more = new Expander { Header = new Label { Text = Localization.T("plants.more"), Font = SystemFonts.Bold() }, Content = moreBody, Expanded = false };
		if (PlantsForm.Rows(pg, Localization.French, false).Count > 0)
		{
			body.Items.Add(new StackLayoutItem(more));
		}
		_host.Content = body;
		_back.Enabled = _ctx.CalendarOnly ? _ctx.CanGoBack : (page > 0 || _ctx.CanGoBack);
		_next.Text = Localization.T((_ctx.CalendarOnly || page == 3) ? (_ctx.CalendarOnly ? "plants.button.save" : _ctx.FinishKey) : "plants.button.next");
		RebuildMore();
		LoadControls();
		_loading = false;
		Refresh();
	}

	private void BuildSiteHeader(StackLayout body)
	{
		if (!FM.Finite(_ctx.Latitude) && !FM.Finite(_s.Num("Site.Latitude")))
		{
			body.Items.Add(new StackLayoutItem(new Label { Text = Localization.T("plants.lat.unknown"), Wrap = WrapMode.Word }));
			_lat = new NumericStepper { MinValue = -90, MaxValue = 90, DecimalPlaces = 2, Increment = 0.5, Value = double.NaN };
			_lat.ValueChanged += delegate { Refresh(); };
			body.Items.Add(new StackLayoutItem(Row(Localization.T("plants.lat.label"), _lat)));
		}
		else
		{
			body.Items.Add(new StackLayoutItem(new Label { Text = PlantsText.F("plants.lat.known", FM.Finite(_s.Num("Site.Latitude")) ? _s.Num("Site.Latitude") : _ctx.Latitude) }));
		}
		_siteSummary = new Label { Wrap = WrapMode.Word, TextColor = Colors.Gray };
		body.Items.Add(new StackLayoutItem(_siteSummary));
	}

	private Control BuildRow(PlantsRow row)
	{
		PlantsOption o = row.Option;
		string path = o.Path;
		Control editor;
		switch (row.Control)
		{
			case PlantsControl.Check:
				{
					CheckBox c = new CheckBox { Text = row.Label };
					c.Tag = path;
					c.CheckedChanged += delegate { Set(path, c.Checked == true ? "true" : "false"); };
					return Tip(c, row);
				}
			case PlantsControl.Dropdown:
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
			case PlantsControl.Slider:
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
			case PlantsControl.Stepper:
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

	private static Control Tip(Control c, PlantsRow row)
	{
		StackLayout s = new StackLayout { Orientation = Orientation.Vertical, Spacing = 2 };
		s.Items.Add(new StackLayoutItem(c));
		s.Items.Add(new StackLayoutItem(new Label { Text = row.Tip, Wrap = WrapMode.Word, TextColor = Colors.Gray }));
		return s;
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
			if (_invalid.Count == 0)
			{
				_message.Text = "";
			}
		}
		catch (TerraException ex)
		{
			_invalid.Add(path);
			_message.Text = ex.Msg.ToString();
		}
		Refresh();
	}

	// ------------------------------------------------------------------ plants page

	private Control BuildPicker(PlantsRow row)
	{
		_plantSearch = new TextBox { PlaceholderText = Localization.T("plants.pick.search") };
		_plantList = new ListBox { Height = 170 };
		_plantInfo = new Label { Wrap = WrapMode.Word };
		_chosenRows = new StackLayout { Orientation = Orientation.Vertical, Spacing = 4 };
		_chosenNote = new Label { Wrap = WrapMode.Word, TextColor = Colors.Gray };
		_plantSearch.TextChanged += delegate { FillPlantList(); };
		_plantList.SelectedIndexChanged += delegate { ShowPlantInfo(); };
		Button add = new Button { Text = Localization.T("plants.button.add") };
		add.Click += delegate { AddSelected(); };
		Button suggest = new Button { Text = Localization.T("plants.button.suggest") };
		suggest.Click += delegate { SuggestPlants(); };
		Button clear = new Button { Text = Localization.T("plants.button.clear") };
		clear.Click += delegate
		{
			_chosen.Clear();
			WriteChosen();
			RebuildChosen();
		};
		StackLayout buttons = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6 };
		buttons.Items.Add(new StackLayoutItem(add));
		buttons.Items.Add(new StackLayoutItem(suggest));
		buttons.Items.Add(new StackLayoutItem(clear));
		StackLayout s = new StackLayout { Orientation = Orientation.Vertical, Spacing = 4 };
		s.Items.Add(new StackLayoutItem(new Label { Text = row.Label, Font = SystemFonts.Bold() }));
		s.Items.Add(new StackLayoutItem(_plantSearch));
		s.Items.Add(new StackLayoutItem(new Label { Text = Localization.T("plants.pick.available"), TextColor = Colors.Gray }));
		s.Items.Add(new StackLayoutItem(_plantList));
		s.Items.Add(new StackLayoutItem(_plantInfo));
		s.Items.Add(new StackLayoutItem(buttons));
		s.Items.Add(new StackLayoutItem(new Label { Text = Localization.T("plants.pick.chosen"), Font = SystemFonts.Bold() }));
		s.Items.Add(new StackLayoutItem(_chosenRows));
		s.Items.Add(new StackLayoutItem(_chosenNote));
		s.Items.Add(new StackLayoutItem(new Label { Text = row.Tip, Wrap = WrapMode.Word, TextColor = Colors.Gray }));
		return s;
	}

	private SiteBrief BriefNow()
	{
		PlantsSite.Resolved site = PlantsSite.Resolve(_s, LatitudeNow(), _ctx.Longitude);
		return site == null ? null : PlantsSite.ToBrief(_s, site);
	}

	private void FillPlantList()
	{
		if (_plantList == null)
		{
			return;
		}
		bool was = _loading;
		_loading = true;
		SiteBrief brief = BriefNow();
		List<KeyValuePair<PlantSpecies, string>> items = PlantsForm.PlantItems(_plantSearch.Text, PlantsSite.ToFilter(_s), brief, Localization.French, 300);
		_plantList.Items.Clear();
		_listed = items.Select((KeyValuePair<PlantSpecies, string> kv) => kv.Key).ToList();
		foreach (KeyValuePair<PlantSpecies, string> kv in items)
		{
			_plantList.Items.Add(new ListItem { Key = kv.Key.Id, Text = kv.Value });
		}
		_loading = was;
		_plantInfo.Text = items.Count == 0 ? Localization.T("plants.pick.none") : "";
	}

	private PlantSpecies Selected()
	{
		if (_plantList == null || _plantList.SelectedIndex < 0 || _plantList.SelectedIndex >= _listed.Count)
		{
			return null;
		}
		return _listed[_plantList.SelectedIndex];
	}

	private void ShowPlantInfo()
	{
		if (_loading || _plantInfo == null)
		{
			return;
		}
		PlantSpecies sp = Selected();
		if (sp == null)
		{
			return;
		}
		List<string> lines = new List<string>();
		lines.Add(sp.Name(Localization.French) + " - " + sp.Latin + (Localization.French && sp.NameFr.Length == 0 ? " " + Localization.T("plants.info.nofrench") : ""));
		lines.Add(PlantsText.PlantInfo(sp));
		SiteBrief brief = BriefNow();
		if (brief != null)
		{
			PlantFit fit = PlantAdvisor.Rate(sp, brief);
			lines.Add(PlantsText.F("plants.info.fit", PlantsText.ClassName(fit.Class), fit.Score));
			lines.AddRange(PlantsText.FitLines(fit));
		}
		if (sp.Native.Count > 0)
		{
			lines.Add(PlantsText.F("plants.info.native", string.Join(", ", sp.Native.Select((string c) => PlantRegions.Name(c, Localization.French)))));
		}
		if (sp.Invasive.Count > 0)
		{
			lines.Add(PlantsText.F("plants.info.invasive", string.Join(", ", sp.Invasive.Select((string c) => PlantRegions.Name(c, Localization.French)))));
		}
		lines.Add(PlantsText.F("plants.info.value", sp.Pollinator, sp.Habitat));
		if (brief != null && sp.Bloom.Count > 0)
		{
			lines.Add(PlantsText.F("plants.info.bloom", string.Join(", ", PlantSeasons.BloomMonths(sp, brief.Climate).Select((int m) => PlantsText.MonthName(m)))));
		}
		if (sp.HasTag("toxic"))
		{
			lines.Add(Localization.T("plants.info.toxic"));
		}
		List<PlantSpecies> helpers = Companions.HelpersOf(sp).Take(6).ToList();
		if (helpers.Count > 0)
		{
			lines.Add(PlantsText.F("plants.info.companions", string.Join(", ", helpers.Select((PlantSpecies h) => h.Name(Localization.French)))));
		}
		lines.Add(PlantsText.F("plants.info.confidence", PlantsText.ConfidenceName(sp.Confidence)));
		_plantInfo.Text = string.Join("\n", lines);
	}

	private void AddSelected()
	{
		PlantSpecies sp = Selected();
		if (sp == null)
		{
			return;
		}
		if (_chosen.All((BedEntry e) => e.SpeciesId != sp.Id))
		{
			_chosen.Add(new BedEntry { SpeciesId = sp.Id, Weight = 1.0 });
			WriteChosen();
			RebuildChosen();
		}
	}

	private void SuggestPlants()
	{
		PlantsSite.Resolved site = PlantsSite.Resolve(_s, LatitudeNow(), _ctx.Longitude);
		if (site == null)
		{
			_message.Text = Localization.T("plants.cmd.noclimate");
			return;
		}
		SiteBrief brief = PlantsSite.ToBrief(_s, site);
		GardenAdvisor.Suggestion sg = GardenAdvisor.Suggest(brief, _s.Int("Plants.Count"), PlantsSite.ToFilter(_s));
		List<BedEntry> palette = GardenAdvisor.ToPalette(sg);
		if (palette.Count == 0)
		{
			_message.Text = Localization.T("plants.pick.nosuggest");
			return;
		}
		_chosen = palette;
		WriteChosen();
		RebuildChosen();
		_message.Text = PlantsText.F("plants.pick.suggested", palette.Count);
	}

	private void WriteChosen()
	{
		try
		{
			_s.Set("Plants.List", PlantPalette.ToText(_chosen));
		}
		catch (TerraException ex)
		{
			_message.Text = ex.Msg.ToString();
		}
	}

	private void RebuildChosen()
	{
		if (_chosenRows == null)
		{
			return;
		}
		_chosenRows.Items.Clear();
		_chosenNote.Text = _chosen.Count == 0 ? Localization.T("plants.pick.empty") : "";
		foreach (BedEntry e in _chosen.ToList())
		{
			BedEntry entry = e;
			PlantSpecies sp = PlantLibrary.Get(entry.SpeciesId);
			Label name = new Label { Text = sp.Name(Localization.French) + " (" + sp.Latin + ")", Wrap = WrapMode.Word };
			NumericStepper share = new NumericStepper { MinValue = 0, MaxValue = 1000, DecimalPlaces = 1, Increment = 0.5, Value = entry.Weight, ToolTip = Localization.T("plants.pick.share") };
			NumericStepper count = new NumericStepper { MinValue = 0, MaxValue = 100000, DecimalPlaces = 0, Increment = 1, Value = entry.Count, ToolTip = Localization.T("plants.pick.count") };
			Button remove = new Button { Text = Localization.T("plants.button.remove") };
			share.ValueChanged += delegate
			{
				entry.Weight = share.Value;
				WriteChosen();
			};
			count.ValueChanged += delegate
			{
				entry.Count = (int)Math.Round(count.Value);
				WriteChosen();
			};
			remove.Click += delegate
			{
				_chosen.Remove(entry);
				WriteChosen();
				RebuildChosen();
			};
			TableLayout line = new TableLayout { Spacing = new Size(6, 0) };
			line.Rows.Add(new TableRow(new TableCell(name, true), new TableCell(share, false), new TableCell(count, false), new TableCell(remove, false)));
			_chosenRows.Items.Add(new StackLayoutItem(line));
		}
		Refresh();
	}

	// ------------------------------------------------------------------ calendar page

	private void BuildCalendar(StackLayout body)
	{
		_calendarSummary = new Label { Wrap = WrapMode.Word };
		_calendarHost = new Panel();
		body.Items.Add(new StackLayoutItem(_calendarSummary));
		body.Items.Add(new StackLayoutItem(_calendarHost));
	}

	private void UpdateCalendar()
	{
		if (_calendarHost == null)
		{
			return;
		}
		try
		{
			PlantsSite.Resolved site = PlantsSite.Resolve(_s, LatitudeNow(), _ctx.Longitude);
			if (site == null)
			{
				_calendarSummary.Text = Localization.T("plants.cmd.noclimate");
				return;
			}
			List<PlantSpecies> plants = _ctx.CalendarOnly ? _ctx.CalendarPlants : PlantPalette.Parse(_s.Get("Plants.List")).Select((BedEntry e) => PlantLibrary.Get(e.SpeciesId)).ToList();
			ScheduleOptions so = new ScheduleOptions { Irrigated = _s.Bool("Site.Irrigated"), IncludeWatering = _s.Bool("Calendar.Watering"), Efficiency = _s.Num("Calendar.Efficiency") };
			List<ScheduleItem> items = GardenSchedule.Build(plants, site.Climate, so);
			_calendarSummary.Text = PlantsText.F("plants.calendar.tasks.total", items.Count, plants.Count);
			TableLayout t = new TableLayout { Spacing = new Size(10, 2) };
			t.Rows.Add(new TableRow(new TableCell(new Label { Text = Localization.T("plants.calendar.month"), Font = SystemFonts.Bold() }, false), new TableCell(new Label { Text = Localization.T("plants.calendar.tasks"), Font = SystemFonts.Bold() }, true)));
			foreach (string[] line in PlantsText.CalendarRows(items))
			{
				t.Rows.Add(new TableRow(new TableCell(new Label { Text = line[0] }, false), new TableCell(new Label { Text = line[1], Wrap = WrapMode.Word }, true)));
			}
			_calendarHost.Content = t;
		}
		catch (Exception)
		{
			// the preview is advisory: while a setting is being typed (and is invalid) it keeps the last table
		}
	}

	// ------------------------------------------------------------------ refresh, more settings, controls

	private void Refresh()
	{
		if (_loading)
		{
			return;
		}
		bool needLat = _lat != null && double.IsNaN(_lat.Value);
		_next.Enabled = _invalid.Count == 0 && !needLat && (_ctx.CalendarOnly || _page < 1 || _chosen.Count > 0);
		if (_siteSummary != null)
		{
			UpdateSiteSummary();
		}
		if (_calendarHost != null)
		{
			UpdateCalendar();
		}
		if (_plantList != null && _plantList.Items.Count == 0)
		{
			FillPlantList();
		}
	}

	private void UpdateSiteSummary()
	{
		try
		{
			PlantsSite.Resolved site = PlantsSite.Resolve(_s, LatitudeNow(), _ctx.Longitude);
			if (site == null)
			{
				_siteSummary.Text = "";
				return;
			}
			ISiteClimate c = site.Climate;
			FrostInfo f = Frost.Estimate(c);
			string frost = f.NoSeason ? Localization.T("plants.site.noseason") : (f.FrostFree ? Localization.T("plants.site.frostfree") : PlantsText.F("plants.site.frost", GardenSchedule.DateOf(2023, f.LastFrostDoy).ToString("MM-dd", CultureInfo.InvariantCulture), GardenSchedule.DateOf(2023, f.FirstFrostDoy).ToString("MM-dd", CultureInfo.InvariantCulture), f.SeasonDays));
			string text = PlantsText.F("plants.site.summary", c.Koppen, SiteClimates.ZoneOf(c), site.Region == null ? "-" : PlantRegions.Name(site.Region, Localization.French), Math.Round(SiteClimates.AnnualRain(c), 0), Math.Round(c.ExtremeMinC, 0)) + "\n" + frost;
			if (site.Assumed)
			{
				text += "\n" + Localization.T("plants.site.guess");
			}
			_siteSummary.Text = text;
		}
		catch (Exception)
		{
			// advisory only
		}
	}

	private void RebuildMore()
	{
		_moreRows.Items.Clear();
		PlantsPage pg = Pages[_page];
		List<PlantsRow> rows = PlantsForm.Rows(pg, Localization.French, false, _moreSearch.Text);
		if (rows.Count == 0)
		{
			_moreRows.Items.Add(new StackLayoutItem(new Label { Text = Localization.T("plants.search.none") }));
			return;
		}
		foreach (PlantsRow r in rows)
		{
			_moreRows.Items.Add(new StackLayoutItem(BuildRow(r)));
		}
		bool was = _loading;
		LoadControls();
		_loading = was;
	}

	/// <summary>Writes the current settings into every control (used after Reset and when a page opens).</summary>
	private void LoadControls()
	{
		bool was = _loading;
		_loading = true;
		try
		{
			if (_plantList != null)
			{
				FillPlantList();
				RebuildChosen();
			}
			foreach (Control c in AllControls(Content))
			{
				string path = c.Tag as string;
				if (path == null)
				{
					continue;
				}
				PlantsOption o = PlantsSettings.Find(path);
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
					PlantsRow fr = PlantsForm.Row(o, Localization.French);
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
			_loading = was;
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
