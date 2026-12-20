using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;
using Terra.Env;

namespace Terra.UI;

/// <summary>The site data and report window: three pages (where, data and privacy, the report), Back / Next / Exit, scrolling content, sized to the screen. Every decision is made by EnvDialogModel; this class only shows it.</summary>
public sealed class EnvDialog : Dialog<bool>
{
	private readonly EnvDialogModel _model;
	private readonly Job _job;
	private readonly Func<EnvOptions, EnvSiteInputs> _site;
	private readonly Button _back = new Button();
	private readonly Button _next = new Button();
	private readonly Button _exit = new Button();
	private readonly Label _title = new Label();
	private readonly Label _problem = new Label { Wrap = WrapMode.Word };
	private readonly Label _live = new Label { Wrap = WrapMode.Word };
	private readonly Panel _body = new Panel();
	private readonly Dictionary<string, Control> _controls = new Dictionary<string, Control>();
	private SettingsPanel _advanced;
	private bool _loading;
	private readonly bool _canOpenBuildReport;

	/// <summary>What was chosen when the dialog closed with true.</summary>
	public EnvAction Action => _model.Action;

	/// <summary>The settings edited in the dialog (the same object that was passed in).</summary>
	public EnvOptions Options => _model.Options;

	public EnvDialog(Job job, Func<EnvOptions, EnvSiteInputs> site, bool canOpenBuildReport)
	{
		_job = job;
		_site = site;
		_canOpenBuildReport = canOpenBuildReport;
		_model = new EnvDialogModel(job.Env);
		_model.Site = site(job.Env);
		Title = Loc.T("env.ui.title");
		Resizable = true;
		Padding = new Padding(10);
		RectangleF area = Screen.PrimaryScreen.WorkingArea;
		WindowPlacement.Rect r = WindowPlacement.Compute(null, area.X, area.Y, area.Width, area.Height, 560, 400, 780, 640);
		MinimumSize = new Size(r.MinWidth, r.MinHeight);
		Size = new Size(r.Width, r.Height);
		Location = new Point(r.X, r.Y);
		_title.Font = SystemFonts.Bold(null, FontDecoration.None);
		_title.TextColor = Color.FromArgb(Accessibility.Palette.Navy);
		_problem.TextColor = Color.FromArgb(Accessibility.Palette.Block);
		_back.Text = Loc.T("env.ui.back");
		_exit.Text = Loc.T("env.ui.exit");
		_back.Click += delegate { Collect(); _model.Back(); Show(); };
		_exit.Click += delegate { OnExit(); };
		_next.Click += delegate { OnNext(); };
		AbortButton = _exit;
		DefaultButton = _next;
		StackLayout buttons = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 8 };
		buttons.Items.Add(new StackLayoutItem(_back));
		buttons.Items.Add(new StackLayoutItem(_next));
		buttons.Items.Add(new StackLayoutItem(_exit));
		TableLayout layout = new TableLayout { Spacing = new Size(4, 6) };
		layout.Rows.Add(new TableRow(new TableCell(_title, true)));
		layout.Rows.Add(new TableRow(new TableCell(_body, true)) { ScaleHeight = true });
		layout.Rows.Add(new TableRow(new TableCell(_live, true)));
		layout.Rows.Add(new TableRow(new TableCell(_problem, true)));
		layout.Rows.Add(new TableRow(new TableCell(buttons, false)));
		Content = layout;
		Show();
	}

	private void OnExit()
	{
		Collect();
		if (_model.Exit())
		{
			DialogResult res = MessageBox.Show(this, Loc.T("env.ui.exit.text"), Loc.T("env.ui.exit.title"), MessageBoxButtons.YesNo, MessageBoxType.Question, MessageBoxDefaultButton.No);
			if (res != DialogResult.Yes)
			{
				return;
			}
		}
		Close(false);
	}

	private void OnNext()
	{
		Collect();
		if (_model.Page == EnvPage.Report)
		{
			_advanced?.Apply();
		}
		bool ok = _model.TryNext(out bool finished);
		if (!ok)
		{
			_problem.Text = _model.Problem != null ? EnvMessages.Format(_model.Problem, Loc.French) : Loc.T(_model.ProblemKey);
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
		_title.Text = Loc.F("env.ui.page", (int)_model.Page + 1, 3, Loc.T("env.ui.page." + (int)_model.Page));
		_back.Enabled = _model.CanBack;
		_next.Text = Loc.T(_model.NextKey);
		switch (_model.Page)
		{
			case EnvPage.Place:
				_body.Content = FormLayout.Scroll(PlacePage());
				break;
			case EnvPage.Data:
				_body.Content = FormLayout.Scroll(DataPage());
				break;
			default:
				_body.Content = FormLayout.Scroll(ReportPage());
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
			_model.Site = _site(_model.Options);
			_live.Text = _model.Page == EnvPage.Place ? _model.LiveSummary(Loc.French, DateTime.UtcNow) : (_model.Page == EnvPage.Report ? _model.PlanLine(Loc.French) : "");
		}
		catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is FormatException)
		{
			_live.Text = ex.Message;
		}
	}

	private string Tip(string name)
	{
		SettingEntry e = SettingsCatalog.Find("Env." + name);
		return e == null ? null : (Loc.French ? e.TipFr : e.TipEn);
	}

	private string Label(string name)
	{
		return Loc.T("env.opt." + name);
	}

	private Control Make(string name)
	{
		PropertyInfo p = typeof(EnvOptions).GetProperty(name);
		Type t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
		object value = p.GetValue(_model.Options);
		Control c;
		if (t == typeof(bool))
		{
			CheckBox cb = new CheckBox { Checked = (bool)value, Text = "" };
			cb.CheckedChanged += delegate { Changed(); };
			c = cb;
		}
		else if (t.IsEnum)
		{
			DropDown dd = new DropDown();
			foreach (object v in Enum.GetValues(t))
			{
				dd.Items.Add(new ListItem { Text = Loc.T("env.enum." + t.Name + "." + v), Key = v.ToString() });
			}
			dd.SelectedKey = value.ToString();
			dd.SelectedIndexChanged += delegate { Changed(); };
			c = dd;
		}
		else if (t == typeof(string))
		{
			TextBox tb = new TextBox { Text = (string)value ?? "" };
			tb.TextChanged += delegate { Changed(); };
			c = tb;
		}
		else
		{
			OptionRange range = OptionRanges.For("Env." + name);
			NumericStepper ns = new NumericStepper
			{
				DecimalPlaces = t == typeof(int) ? 0 : (name == "Latitude" || name == "Longitude" ? 5 : 1),
				Increment = t == typeof(int) ? 1 : (name == "Latitude" || name == "Longitude" ? 0.01 : 1.0),
				MinValue = range != null ? range.Min : -1e9,
				MaxValue = range != null ? range.Max : 1e9,
				Value = Convert.ToDouble(value, CultureInfo.InvariantCulture)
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
		_model.Dirty = true;
		Refresh();
	}

	private void Collect()
	{
		foreach (KeyValuePair<string, Control> kv in _controls)
		{
			PropertyInfo p = typeof(EnvOptions).GetProperty(kv.Key);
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
			if (v != null)
			{
				p.SetValue(_model.Options, v);
			}
		}
	}

	private Control PlacePage()
	{
		EnvOptions o = _model.Options;
		List<(string label, Control control, string tip)> rows = new List<(string label, Control control, string tip)>();
		foreach (string f in EnvDialogModel.PlaceFields(o.PlaceMode))
		{
			if (f == "ElevationM" && !EnvDialogModel.ShowElevation(o))
			{
				continue;
			}
			if (f == "TimeZone")
			{
				DropDown zone = new DropDown();
				zone.Items.Add(new ListItem { Text = Loc.T("env.ui.zone.auto"), Key = "" });
				EnvPlaceResult r = EnvPlaceResolver.Resolve(_site(o));
				double lat = r.Place != null ? r.Place.Latitude : o.Latitude;
				double lon = r.Place != null ? r.Place.Longitude : o.Longitude;
				foreach (string id in EnvDialogModel.ZoneChoices(lat, lon))
				{
					zone.Items.Add(new ListItem { Text = id, Key = id });
				}
				if (!string.IsNullOrEmpty(o.TimeZone) && zone.Items.All(i => i.Key != o.TimeZone))
				{
					zone.Items.Add(new ListItem { Text = o.TimeZone, Key = o.TimeZone });
				}
				zone.SelectedKey = o.TimeZone ?? "";
				zone.SelectedIndexChanged += delegate { if (!_loading) { o.TimeZone = zone.SelectedKey ?? ""; _model.Dirty = true; Refresh(); } };
				_controls["TimeZone"] = zone;
				rows.Add((Label("TimeZone"), zone, Tip("TimeZone")));
				continue;
			}
			Control c = Make(f);
			if (f == "PlaceMode" || f == "ElevationMode")
			{
				((DropDown)c).SelectedIndexChanged += delegate { if (!_loading) { Collect(); _model.Dirty = true; Show(); } };
			}
			rows.Add((Label(f), c, Tip(f)));
		}
		Button build = null;
		if (_canOpenBuildReport)
		{
			build = new Button { Text = Loc.T("env.ui.buildreport") };
			build.Click += delegate
			{
				Collect();
				_model.Action = EnvAction.BuildReport;
				Close(true);
			};
		}
		return build == null ? FormLayout.Stack(FormLayout.Form(rows)) : FormLayout.Stack(FormLayout.Form(rows), build);
	}

	private Control DataPage()
	{
		List<(string label, Control control, string tip)> rows = new List<(string label, Control control, string tip)>();
		foreach (string f in EnvDialogModel.DataFields)
		{
			rows.Add((Label(f), Make(f), Tip(f)));
		}
		((CheckBox)_controls["OnlineConsent"]).CheckedChanged += delegate { if (!_loading) { Show(); } };
		((CheckBox)_controls["OfflineMode"]).CheckedChanged += delegate { if (!_loading) { Show(); } };
		Label hint = new Label { Text = Loc.F("env.ui.privacy.hint", _model.Options.PrivacyDecimals), Wrap = WrapMode.Word };
		TextArea statement = new TextArea { ReadOnly = true, Text = _model.Plan(Loc.French).Statement, Wrap = true, Height = 220 };
		EnvCache cache = new EnvCache(_model.Options.CacheFolder);
		Label info = new Label { Text = Loc.F("env.ui.cache.info", cache.Count(), (cache.SizeBytes() / 1048576.0).ToString("0.#", CultureInfo.InvariantCulture), cache.Folder), Wrap = WrapMode.Word };
		Button clear = new Button { Text = Loc.T("env.ui.cache.clear") };
		clear.Click += delegate
		{
			int n = cache.Clear();
			info.Text = Loc.F("env.ui.cache.cleared", n);
		};
		return FormLayout.Stack(FormLayout.Form(rows), hint, new Label { Text = Loc.T("env.ui.consent.title"), Font = SystemFonts.Bold() }, statement, info, clear);
	}

	private Control ReportPage()
	{
		List<(string label, Control control, string tip)> rows = new List<(string label, Control control, string tip)>();
		foreach (string f in EnvDialogModel.ReportFields)
		{
			rows.Add((Label(f), Make(f), Tip(f)));
		}
		_advanced = new SettingsPanel(_job, EnvDialogModel.AdvancedPaths().ToList());
		Expander more = new Expander { Header = new Label { Text = Loc.T("env.ui.more") }, Content = _advanced, Expanded = false };
		return FormLayout.Stack(FormLayout.Form(rows), new Label { Text = Loc.T("env.ui.report.hint"), Wrap = WrapMode.Word }, more);
	}
}
