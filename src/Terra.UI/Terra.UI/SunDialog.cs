using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;
using Terra.Sun;

namespace Terra.UI;

/// <summary>The sun dialog: three pages (place and time, what to do, details), Back / Next / Exit, scrolling content, sized to the screen. All decisions are made by SunWizardModel; this class only shows them.</summary>
public sealed class SunDialog : Dialog<bool>
{
	private readonly SunWizardModel _model;
	private readonly Func<SunOptions, SiteInputs> _site;
	private readonly Button _back = new Button();
	private readonly Button _next = new Button();
	private readonly Button _exit = new Button();
	private readonly Label _title = new Label();
	private readonly Label _problem = new Label { Wrap = WrapMode.Word };
	private readonly Label _live = new Label { Wrap = WrapMode.Word };
	private readonly Panel _body = new Panel();
	private readonly Dictionary<string, Control> _controls = new Dictionary<string, Control>();
	private bool _loading;
	private readonly bool _canRestore;

	/// <summary>The action chosen when the dialog closed with true.</summary>
	public SunAction Action => _model.Action;

	/// <summary>The settings edited in the dialog (the same object that was passed in).</summary>
	public SunOptions Options => _model.Options;

	public SunDialog(SunOptions options, Func<SunOptions, SiteInputs> site, SunAction initial = SunAction.SetSun, bool canRestore = false)
	{
		_canRestore = canRestore;
		_model = new SunWizardModel(options) { Action = initial };
		_site = site;
		Title = Loc.T("sun.ui.title");
		Resizable = true;
		Padding = new Padding(10);
		RectangleF area = Screen.PrimaryScreen.WorkingArea;
		WindowPlacement.Rect r = WindowPlacement.Compute(null, area.X, area.Y, area.Width, area.Height, 560, 400, 760, 600);
		MinimumSize = new Size(r.MinWidth, r.MinHeight);
		Size = new Size(r.Width, r.Height);
		Location = new Point(r.X, r.Y);
		_title.Font = SystemFonts.Bold(null, FontDecoration.None);
		_title.TextColor = Color.FromArgb(Accessibility.Palette.Navy);
		_problem.TextColor = Color.FromArgb(Accessibility.Palette.Block);
		_back.Text = Loc.T("sun.ui.back");
		_exit.Text = Loc.T("sun.ui.exit");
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
		_title.Text = Loc.F("sun.ui.page", (int)_model.Page + 1, 3, Loc.T("sun.ui.page." + (int)_model.Page));
		_back.Enabled = _model.CanBack;
		_next.Text = Loc.T(_model.NextKey);
		switch (_model.Page)
		{
			case SunPage.PlaceAndTime:
				_body.Content = FormLayout.Scroll(PlacePage());
				break;
			case SunPage.Action:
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
			_live.Text = _model.Page == SunPage.Action ? "" : _model.LiveSummary(_site(_model.Options), Loc.French);
		}
		catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is FormatException)
		{
			_live.Text = ex.Message;
		}
	}

	private string Tip(string name)
	{
		SettingEntry e = SettingsCatalog.Find("Sun." + name);
		return e == null ? null : (Loc.French ? e.TipFr : e.TipEn);
	}

	private string Label(string name)
	{
		return Loc.T("sun.opt." + name);
	}

	private Control Make(string name)
	{
		PropertyInfo p = typeof(SunOptions).GetProperty(name);
		Type t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
		object value = p.GetValue(_model.Options);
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
				dd.Items.Add(new ListItem { Text = Loc.T("sun.enum." + t.Name + "." + v), Key = v.ToString() });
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
		else
		{
			OptionRange range = OptionRanges.For("Sun." + name);
			var ns = new NumericStepper
			{
				DecimalPlaces = t == typeof(int) ? 0 : (name == "Latitude" || name == "Longitude" ? 5 : 3),
				Increment = t == typeof(int) ? 1 : (name == "Latitude" || name == "Longitude" ? 0.01 : 0.5),
				MinValue = range != null ? range.Min : -1e9,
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
			PropertyInfo p = typeof(SunOptions).GetProperty(kv.Key);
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
				else if (t == typeof(string))
				{
					v = dd.SelectedKey == "" ? "" : dd.SelectedKey;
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
				p.SetValue(_model.Options, v);
			}
		}
	}

	private Control PlacePage()
	{
		SunOptions o = _model.Options;
		var rows = new List<(string label, Control control, string tip)>();
		Control place = Make("PlaceMode");
		((DropDown)place).SelectedIndexChanged += delegate { Collect(); Show(); };
		rows.Add((Label("PlaceMode"), place, Tip("PlaceMode")));
		if (_model.PlaceFieldsVisible)
		{
			rows.Add((Label("Latitude"), Make("Latitude"), Tip("Latitude")));
			rows.Add((Label("Longitude"), Make("Longitude"), Tip("Longitude")));
			rows.Add((Label("ElevationM"), Make("ElevationM"), Tip("ElevationM")));
		}
		// time zone: nearest places first, then all; the first entry means "choose for me"
		var zone = new DropDown();
		zone.Items.Add(new ListItem { Text = Loc.T("sun.ui.zone.auto"), Key = "" });
		SiteInputs si = _site(o);
		SunSite resolved = SunSiteResolver.Resolve(si);
		double lat = resolved.Ok ? resolved.Observer.Latitude : o.Latitude, lon = resolved.Ok ? resolved.Observer.Longitude : o.Longitude;
		foreach (string id in SunWizardModel.ZoneChoices(lat, lon))
		{
			zone.Items.Add(new ListItem { Text = id, Key = id });
		}
		zone.SelectedKey = o.TimeZone ?? "";
		zone.SelectedIndexChanged += delegate { if (!_loading) { o.TimeZone = zone.SelectedKey ?? ""; Refresh(); } };
		_controls["TimeZone"] = zone;
		rows.Add((Label("TimeZone"), zone, Tip("TimeZone")));
		Control north = Make("NorthMode");
		((DropDown)north).SelectedIndexChanged += delegate { Collect(); Show(); };
		rows.Add((Label("NorthMode"), north, Tip("NorthMode")));
		if (_model.NorthFieldVisible)
		{
			rows.Add((Label("NorthAngleDeg"), Make("NorthAngleDeg"), Tip("NorthAngleDeg")));
		}
		// date
		DateTime day;
		if (!SunInput.TryParseDate(o.Date, _model.Today, out day))
		{
			day = _model.Today;
		}
		var date = new DateTimePicker { Mode = DateTimePickerMode.Date, Value = day };
		date.ValueChanged += delegate { Changed(); };
		_controls["Date"] = date;
		var today = new Button { Text = Loc.T("sun.ui.today") };
		today.Click += delegate { date.Value = _model.Today; };
		var dateRow = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6 };
		dateRow.Items.Add(new StackLayoutItem(date));
		dateRow.Items.Add(new StackLayoutItem(today));
		rows.Add((Label("Date"), dateRow, Tip("Date")));
		// time of day
		int minutes = LightSeries.TryParseClock(o.Time, out int m) ? m : 720;
		var time = new Slider { MinValue = 0, MaxValue = 1439, Value = minutes, TickFrequency = 60 };
		var timeLabel = new Label { Text = Clock(minutes), Width = 56 };
		time.ValueChanged += delegate { timeLabel.Text = Clock(time.Value); Changed(); };
		_controls["Time"] = time;
		var noon = new Button { Text = Loc.T("sun.ui.noon") };
		noon.Click += delegate
		{
			Collect();
			try
			{
				SunSite s = SunSiteResolver.Resolve(_site(_model.Options));
				SunInput.Parsed p = SunInput.Read(_model.Options, _model.Today);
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
		rows.Add((Label("Time"), timeRow, Tip("Time")));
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
		foreach (SunAction a in Enum.GetValues(typeof(SunAction)))
		{
			if (a == SunAction.Restore && !_canRestore)
			{
				continue;
			}
			list.Items.Add(new ListItem { Text = Loc.T("sun.ui.action." + a.ToString().ToLowerInvariant()), Key = a.ToString() });
		}
		list.SelectedKey = _model.Action.ToString();
		list.SelectedKeyChanged += delegate
		{
			if (!_loading && list.SelectedKey != null)
			{
				_model.Action = (SunAction)Enum.Parse(typeof(SunAction), list.SelectedKey);
			}
		};
		var hint = new Label { Text = Loc.T("sun.ui.action.hint"), Wrap = WrapMode.Word };
		return FormLayout.Stack(hint, list);
	}

	private Control DetailsPage()
	{
		var rows = new List<(string label, Control control, string tip)>();
		IReadOnlyList<string> fields = SunWizardModel.DetailFields(_model.Action);
		if (_model.Action == SunAction.Series)
		{
			fields = SunWizardModel.SeriesFieldsFor(_model.Options.SeriesKind);
		}
		foreach (string f in fields)
		{
			Control c = Make(f);
			if (f == "SeriesKind")
			{
				((DropDown)c).SelectedIndexChanged += delegate { Collect(); Show(); };
			}
			rows.Add((Label(f), c, Tip(f)));
		}
		return FormLayout.Stack(FormLayout.Form(rows));
	}
}
