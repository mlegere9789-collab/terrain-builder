using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;
using Terra.Render;
using Terra.Sun;

namespace Terra.UI;

/// <summary>
/// The render dialog: place and time, what to make (picture, animation, 3D file, real-time look, level-of-detail view), then the quality with the estimated time and the other settings.
/// Back and Exit on every page, scrolling content, sized to the screen (fits 1366 x 768 at 150 percent). Every choice is a drop-down, slider, check box, number box or text box;
/// the rarely used ones sit under "More settings" with a search box. All decisions are made by <see cref="RenderWizardModel"/>.
/// </summary>
public sealed class RenderDialog : Dialog<bool>
{
	private readonly RenderWizardModel _model;
	private readonly Func<SunOptions, SiteInputs> _site;
	private readonly Func<long> _triangles;
	private readonly double _aspect;
	private readonly Button _back = new Button();
	private readonly Button _next = new Button();
	private readonly Button _exit = new Button();
	private readonly Label _title = new Label();
	private readonly Label _problem = new Label { Wrap = WrapMode.Word };
	private readonly Label _live = new Label { Wrap = WrapMode.Word };
	private readonly Label _estimate = new Label { Wrap = WrapMode.Word };
	private readonly Panel _body = new Panel();
	private readonly Dictionary<string, Control> _controls = new Dictionary<string, Control>();
	private TextBox _moreSearch;
	private Panel _moreRows;
	private bool _loading;
	private string _search = "";
	private long? _triangleGuess;

	public RenderAction Action => _model.Action;

	public RenderOptions Options => _model.Options;

	public SunOptions Sun => _model.Sun;

	public RenderDialog(RenderOptions options, SunOptions sun, Func<SunOptions, SiteInputs> site, Func<long> triangles, double viewAspect, RenderAction initial)
	{
		_model = new RenderWizardModel(options, sun) { Action = initial };
		_site = site;
		_triangles = triangles;
		_aspect = viewAspect > 0.1 ? viewAspect : 16.0 / 9.0;
		Title = Loc.T("render.ui.title");
		Resizable = true;
		Padding = new Padding(10);
		RectangleF area = Screen.PrimaryScreen.WorkingArea;
		WindowPlacement.Rect r = WindowPlacement.Compute(null, area.X, area.Y, area.Width, area.Height, 600, 420, 800, 640);
		MinimumSize = new Size(r.MinWidth, r.MinHeight);
		Size = new Size(r.Width, r.Height);
		Location = new Point(r.X, r.Y);
		_title.Font = SystemFonts.Bold(null, FontDecoration.None);
		_title.TextColor = Color.FromArgb(Accessibility.Palette.Navy);
		_problem.TextColor = Color.FromArgb(Accessibility.Palette.Block);
		_back.Text = Loc.T("render.ui.back");
		_exit.Text = Loc.T("render.ui.exit");
		_back.Click += delegate { Collect(); _model.Back(); Show(); };
		_exit.Click += delegate { Close(false); };
		_next.Click += delegate { OnNext(); };
		AbortButton = _exit;
		DefaultButton = _next;
		var buttons = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 8 };
		buttons.Items.Add(new StackLayoutItem(_back));
		buttons.Items.Add(new StackLayoutItem(_next));
		buttons.Items.Add(new StackLayoutItem(_exit));
		var layout = new TableLayout { Spacing = new Size(4, 6) };
		layout.Rows.Add(new TableRow(new TableCell(_title, true)));
		layout.Rows.Add(new TableRow(new TableCell(_body, true)) { ScaleHeight = true });
		layout.Rows.Add(new TableRow(new TableCell(_live, true)));
		layout.Rows.Add(new TableRow(new TableCell(_estimate, true)));
		layout.Rows.Add(new TableRow(new TableCell(_problem, true)));
		layout.Rows.Add(new TableRow(new TableCell(buttons, false)));
		Content = layout;
		Show();
	}

	private void OnNext()
	{
		Collect();
		bool ok = _model.TryNext(out bool finished);
		if (!ok)
		{
			_problem.Text = _model.Problem.ToString();
			return;
		}
		if (finished)
		{
			Close(true);
			return;
		}
		Show();
	}

	private void Show()
	{
		_loading = true;
		_problem.Text = "";
		_controls.Clear();
		_title.Text = Loc.F("render.ui.page", (int)_model.Page + 1, 3, Loc.T("render.ui.page." + (int)_model.Page));
		_back.Enabled = _model.CanBack;
		_next.Text = Loc.T(_model.NextKey);
		switch (_model.Page)
		{
			case RenderPage.PlaceAndTime:
				_body.Content = FormLayout.Scroll(PlacePage());
				break;
			case RenderPage.Action:
				_body.Content = FormLayout.Scroll(ActionPage());
				break;
			default:
				_body.Content = FormLayout.Scroll(DetailsPage());
				break;
		}
		_loading = false;
		Refresh();
	}

	private void Refresh()
	{
		if (_loading)
		{
			return;
		}
		try
		{
			_live.Text = _model.Page == RenderPage.Action ? "" : _model.LiveSummary(_site(_model.Sun), Loc.French);
			if (_model.Page == RenderPage.Details && _model.NeedsQuality)
			{
				if (!_triangleGuess.HasValue)
				{
					_triangleGuess = _triangles();
				}
				_model.SceneTriangles = _triangleGuess.Value;
				_model.EstimatePhrase(out string key, out string value, _aspect);
				_estimate.Text = Loc.F("render.ui.estimate", Loc.F(key, value), _model.SceneTriangles.ToString("N0", CultureInfo.CurrentCulture));
			}
			else
			{
				_estimate.Text = "";
			}
		}
		catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is FormatException)
		{
			_live.Text = ex.Message;
		}
	}

	private static string Tip(string path)
	{
		SettingEntry e = SettingsCatalog.Find(path);
		return e == null ? null : (Loc.French ? e.TipFr : e.TipEn);
	}

	private static string LabelOf(string path)
	{
		SettingEntry e = SettingsCatalog.Find(path);
		return e == null ? path : (Loc.French ? e.LabelFr : e.LabelEn);
	}

	private object Target(string name, out Type owner, out string path)
	{
		if (typeof(SunOptions).GetProperty(name) != null && Array.IndexOf(RenderWizardModel.PlaceAndTimeFields.ToArray(), name) >= 0)
		{
			owner = typeof(SunOptions);
			path = "Sun." + name;
			return _model.Sun;
		}
		owner = typeof(RenderOptions);
		path = "Render." + name;
		return _model.Options;
	}

	private Control Make(string name)
	{
		object target = Target(name, out Type owner, out string path);
		PropertyInfo p = owner.GetProperty(name);
		Type t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
		object value = p.GetValue(target);
		Control c;
		if (t == typeof(bool))
		{
			var cb = new CheckBox { Checked = (bool)value, Text = "" };
			cb.CheckedChanged += delegate { Changed(); };
			c = cb;
		}
		else if (t.IsEnum)
		{
			var dd = new DropDown();
			foreach (object v in Enum.GetValues(t))
			{
				dd.Items.Add(new ListItem { Text = Loc.T("render.enum." + t.Name + "." + v), Key = v.ToString() });
			}
			dd.SelectedKey = value.ToString();
			dd.SelectedIndexChanged += delegate { Changed(); };
			c = dd;
		}
		else if (t == typeof(string))
		{
			var tb = new TextBox { Text = (string)value ?? "" };
			tb.TextChanged += delegate { Changed(); };
			c = tb;
		}
		else if (name == "ImageWidth")
		{
			var dd = new DropDown();
			foreach (int w in RenderWizardModel.WidthChoices)
			{
				dd.Items.Add(new ListItem { Text = w.ToString(CultureInfo.InvariantCulture) + " px", Key = w.ToString(CultureInfo.InvariantCulture) });
			}
			string key = ((int)value).ToString(CultureInfo.InvariantCulture);
			if (dd.Items.All(i => i.Key != key))
			{
				dd.Items.Add(new ListItem { Text = key + " px", Key = key });
			}
			dd.SelectedKey = key;
			dd.SelectedIndexChanged += delegate { Changed(); };
			c = dd;
		}
		else
		{
			OptionRange range = OptionRanges.For(path);
			bool coordinate = name == "Latitude" || name == "Longitude";
			var ns = new NumericStepper
			{
				DecimalPlaces = t == typeof(int) ? 0 : (coordinate ? 5 : 3),
				Increment = t == typeof(int) ? 1 : (coordinate ? 0.01 : 0.5),
				MinValue = range != null ? Math.Min(range.Min, 0.0) : -1e9,
				MaxValue = range != null ? range.Max : 1e9,
				Value = Convert.ToDouble(value, CultureInfo.InvariantCulture),
			};
			ns.ValueChanged += delegate { Changed(); };
			c = ns;
		}
		_controls[name] = c;
		return c;
	}

	private void Changed()
	{
		if (_loading)
		{
			return;
		}
		Collect();
		Refresh();
	}

	private void Collect()
	{
		foreach (KeyValuePair<string, Control> kv in _controls)
		{
			object target = Target(kv.Key, out Type owner, out string path);
			PropertyInfo p = owner.GetProperty(kv.Key);
			Type t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
			object v = null;
			if (kv.Value is CheckBox cb)
			{
				v = cb.Checked == true;
			}
			else if (kv.Value is DropDown dd)
			{
				if (t.IsEnum && dd.SelectedKey != null)
				{
					v = Enum.Parse(t, dd.SelectedKey);
				}
				else if (t == typeof(int) && dd.SelectedKey != null)
				{
					v = int.Parse(dd.SelectedKey, CultureInfo.InvariantCulture);
				}
				else if (t == typeof(string))
				{
					v = dd.SelectedKey ?? "";
				}
			}
			else if (kv.Value is TextBox tb)
			{
				v = tb.Text.Trim();
			}
			else if (kv.Value is NumericStepper ns)
			{
				v = t == typeof(int) ? (object)(int)Math.Round(ns.Value) : ns.Value;
			}
			else if (kv.Value is DateTimePicker dp)
			{
				if (kv.Key == "Date" && dp.Value.HasValue)
				{
					v = dp.Value.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
				}
			}
			else if (kv.Value is Slider sl)
			{
				v = ((int)sl.Value / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + ((int)sl.Value % 60).ToString("00", CultureInfo.InvariantCulture);
			}
			if (v != null)
			{
				p.SetValue(target, v);
			}
		}
	}

	private Control PlacePage()
	{
		SunOptions o = _model.Sun;
		var rows = new List<(string label, Control control, string tip)>();
		Control place = Make("PlaceMode");
		((DropDown)place).SelectedIndexChanged += delegate { Collect(); Show(); };
		rows.Add((LabelOf("Sun.PlaceMode"), place, Tip("Sun.PlaceMode")));
		if (_model.PlaceFieldsVisible)
		{
			rows.Add((LabelOf("Sun.Latitude"), Make("Latitude"), Tip("Sun.Latitude")));
			rows.Add((LabelOf("Sun.Longitude"), Make("Longitude"), Tip("Sun.Longitude")));
			rows.Add((LabelOf("Sun.ElevationM"), Make("ElevationM"), Tip("Sun.ElevationM")));
		}
		var zone = new DropDown();
		zone.Items.Add(new ListItem { Text = Loc.T("render.ui.zone.auto"), Key = "" });
		SunSite resolved = SunSiteResolver.Resolve(_site(o));
		double lat = resolved.Ok ? resolved.Observer.Latitude : o.Latitude, lon = resolved.Ok ? resolved.Observer.Longitude : o.Longitude;
		foreach (string id in SunWizardModel.ZoneChoices(lat, lon))
		{
			zone.Items.Add(new ListItem { Text = id, Key = id });
		}
		zone.SelectedKey = o.TimeZone ?? "";
		zone.SelectedIndexChanged += delegate { if (!_loading) { o.TimeZone = zone.SelectedKey ?? ""; Refresh(); } };
		_controls["TimeZone"] = zone;
		rows.Add((LabelOf("Sun.TimeZone"), zone, Tip("Sun.TimeZone")));
		Control north = Make("NorthMode");
		((DropDown)north).SelectedIndexChanged += delegate { Collect(); Show(); };
		rows.Add((LabelOf("Sun.NorthMode"), north, Tip("Sun.NorthMode")));
		if (_model.NorthFieldVisible)
		{
			rows.Add((LabelOf("Sun.NorthAngleDeg"), Make("NorthAngleDeg"), Tip("Sun.NorthAngleDeg")));
		}
		DateTime day;
		if (!SunInput.TryParseDate(o.Date, _model.Today, out day))
		{
			day = _model.Today;
		}
		var date = new DateTimePicker { Mode = DateTimePickerMode.Date, Value = day };
		date.ValueChanged += delegate { Changed(); };
		_controls["Date"] = date;
		var today = new Button { Text = Loc.T("render.ui.today") };
		today.Click += delegate { date.Value = _model.Today; };
		var dateRow = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6 };
		dateRow.Items.Add(new StackLayoutItem(date));
		dateRow.Items.Add(new StackLayoutItem(today));
		rows.Add((LabelOf("Sun.Date"), dateRow, Tip("Sun.Date")));
		int minutes = LightSeries.TryParseClock(o.Time, out int m) ? m : 720;
		var time = new Slider { MinValue = 0, MaxValue = 1439, Value = minutes, TickFrequency = 60 };
		var timeLabel = new Label { Text = Clock(minutes), Width = 56 };
		time.ValueChanged += delegate { timeLabel.Text = Clock(time.Value); Changed(); };
		_controls["Time"] = time;
		var noon = new Button { Text = Loc.T("render.ui.noon") };
		noon.Click += delegate
		{
			Collect();
			try
			{
				SunSite s = SunSiteResolver.Resolve(_site(_model.Sun));
				SunInput.Parsed p = SunInput.Read(_model.Sun, _model.Today);
				if (s.Ok && p.Ok)
				{
					SunEvent e = SunEvents.ForDay(s.Observer, s.Zone, p.Date).SolarNoon;
					if (e != null)
					{
						time.Value = e.Local.Hour * 60 + e.Local.Minute;
					}
				}
			}
			catch (ArgumentException)
			{
				// the readout below already shows what is wrong
			}
		};
		var timeRow = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6 };
		timeRow.Items.Add(new StackLayoutItem(time, true));
		timeRow.Items.Add(new StackLayoutItem(timeLabel));
		timeRow.Items.Add(new StackLayoutItem(noon));
		rows.Add((LabelOf("Sun.Time"), timeRow, Tip("Sun.Time")));
		return FormLayout.Stack(FormLayout.Form(rows));
	}

	private static string Clock(double minutes)
	{
		int m = (int)minutes;
		return (m / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (m % 60).ToString("00", CultureInfo.InvariantCulture);
	}

	private Control ActionPage()
	{
		var list = new RadioButtonList { Orientation = Orientation.Vertical, Spacing = new Size(6, 10) };
		foreach (RenderAction a in Enum.GetValues(typeof(RenderAction)))
		{
			list.Items.Add(new ListItem { Text = Loc.T("render.ui.action." + a.ToString().ToLowerInvariant()), Key = a.ToString() });
		}
		list.SelectedKey = _model.Action.ToString();
		list.SelectedKeyChanged += delegate
		{
			if (!_loading && list.SelectedKey != null)
			{
				_model.Action = (RenderAction)Enum.Parse(typeof(RenderAction), list.SelectedKey);
			}
		};
		var hint = new Label { Text = Loc.T("render.ui.action.hint"), Wrap = WrapMode.Word };
		return FormLayout.Stack(hint, list);
	}

	private Control FieldRow(string name, out (string label, Control control, string tip) row)
	{
		Control c = Make(name);
		string path = "Render." + name;
		if (name == "Quality")
		{
			((DropDown)c).SelectedIndexChanged += delegate { Refresh(); };
		}
		if (name == "OutputFolder")
		{
			var tb = (TextBox)c;
			var browse = new Button { Text = Loc.T("render.ui.browse") };
			browse.Click += delegate
			{
				var d = new SelectFolderDialog();
				if (d.ShowDialog(this) == DialogResult.Ok)
				{
					tb.Text = d.Directory;
				}
			};
			var line = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6 };
			line.Items.Add(new StackLayoutItem(tb, true));
			line.Items.Add(new StackLayoutItem(browse));
			row = (LabelOf(path), line, Tip(path));
			return line;
		}
		row = (LabelOf(path), c, Tip(path));
		return c;
	}

	private bool Matches(string name, string query)
	{
		if (query.Length == 0)
		{
			return true;
		}
		SettingEntry e = SettingsCatalog.Find("Render." + name);
		if (e == null)
		{
			return false;
		}
		string q = query.ToLowerInvariant();
		string hay = (Loc.French ? e.LabelFr + " " + e.TipFr + " " + string.Join(" ", e.KeywordsFr) : e.LabelEn + " " + e.TipEn + " " + string.Join(" ", e.KeywordsEn)).ToLowerInvariant();
		return q.Split(' ').Where(w => w.Length > 0).All(w => hay.Contains(w));
	}

	private Control DetailsPage()
	{
		var rows = new List<(string label, Control control, string tip)>();
		foreach (string f in RenderWizardModel.CommonFields(_model.Action))
		{
			FieldRow(f, out var row);
			rows.Add(row);
		}
		var common = FormLayout.Form(rows);
		var more = new StackLayout { Orientation = Orientation.Vertical, Spacing = 6 };
		_moreSearch = new TextBox { PlaceholderText = Loc.T("render.ui.search"), Text = _search };
		_moreSearch.TextChanged += delegate { _search = _moreSearch.Text ?? ""; RebuildMore(); };
		more.Items.Add(new StackLayoutItem(_moreSearch));
		_moreRows = new Panel();
		more.Items.Add(new StackLayoutItem(_moreRows));
		RebuildMore();
		var expander = new Expander { Header = new Label { Text = Loc.T("render.ui.more"), Font = SystemFonts.Bold(null, FontDecoration.None) }, Content = more, Expanded = _search.Length > 0 };
		return FormLayout.Stack(common, expander);
	}

	private void RebuildMore()
	{
		if (_moreRows == null)
		{
			return;
		}
		foreach (string k in _controls.Keys.Where(k => !RenderWizardModel.CommonFields(_model.Action).Contains(k) && !RenderWizardModel.PlaceAndTimeFields.Contains(k)).ToList())
		{
			Collect();
			_controls.Remove(k);
		}
		var rows = new List<(string label, Control control, string tip)>();
		foreach (string f in RenderWizardModel.AdvancedFields(_model.Action))
		{
			if (Matches(f, _search))
			{
				FieldRow(f, out var row);
				rows.Add(row);
			}
		}
		_moreRows.Content = rows.Count > 0 ? (Control)FormLayout.Form(rows) : new Label { Text = Loc.T("render.ui.search.none") };
	}
}
