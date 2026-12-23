using System;
using System.Globalization;
using System.Threading.Tasks;
using Eto.Drawing;
using Eto.Forms;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.UI;

/// <summary>What the "Where?" box needs from the plug-in: settings that persist, the model's coordinate system, and ways to act. Implemented in the Rhino layer.</summary>
public interface IPlaceHost
{
	bool OnlineSearch { get; set; }

	bool OnlineData { get; set; }

	/// <summary>The coordinate system of the data or of the job ("" when none is known yet).</summary>
	string KnownCrs { get; }

	double AreaSide { get; set; }

	string LastText { get; }

	/// <summary>True until the one-time hint has been shown.</summary>
	bool FirstRunHintPending { get; }

	void FirstRunHintShown();

	/// <summary>Writes the place and its area into the job; throws TerraException (E201...) when the coordinate system cannot be decided.</summary>
	PlaceArea UsePlace(PlaceFix fix, string typed, double side, bool autoZone);

	void RunCommand(string command);
}

/// <summary>
/// The "Where?" box at the top of the panel: type a place, coordinates, UTM, MGRS or a plus code, press Go, see what was understood and which data is
/// listed for it. Names that are not in the built-in list are sent to the place search only if its switch is on. English and French.
/// </summary>
public sealed class PlaceBox : Panel
{
	private readonly IPlaceHost _host;

	private readonly TextBox _text;

	private readonly Label _status;

	private readonly Label _plan;

	private readonly CheckBox _auto;

	private readonly CheckBox _onlineSearch;

	private readonly CheckBox _onlineData;

	private readonly NumericStepper _side;

	/// <summary>Several places have the name (or several countries the postal code) that was typed: the choices, one click, a double click or Enter on one of them uses it. Nothing is picked for the person.</summary>
	private readonly ListBox _which;

	private System.Collections.Generic.IReadOnlyList<PlaceChoice> _choices = new PlaceChoice[0];

	private readonly Button _go;

	private readonly Button _use;

	private PlaceFix _fix;

	private PlacePlan _current;

	private bool _busy;

	public PlaceBox(IPlaceHost host)
	{
		_host = host;
		_text = new TextBox { PlaceholderText = Loc.T("place.box.hint"), ToolTip = Loc.T("place.box.hint"), Text = host.LastText ?? "" };
		_go = new Button { Text = Loc.T("place.go"), ToolTip = Loc.T("place.go.tip") };
		_use = new Button { Text = Loc.T("place.use"), ToolTip = Loc.T("place.use.tip"), Enabled = false };
		Button find = new Button { Text = Loc.T("place.find"), ToolTip = Loc.T("panel.t.providers") };
		_status = new Label { Wrap = WrapMode.Word, TextColor = Color.FromArgb(Accessibility.Palette.HintText) };
		_plan = new Label { Wrap = WrapMode.Word };
		_auto = new CheckBox { Text = Loc.F("place.autozone", "?"), ToolTip = Loc.T("place.autozone.tip"), Visible = false };
		_onlineSearch = new CheckBox { Text = Loc.T("place.online"), ToolTip = Loc.F("place.online.tip", new Uri(new GeocoderOptions().BaseUrl).Host), Checked = host.OnlineSearch };
		_onlineData = new CheckBox { Text = Loc.T("place.onlinedata"), ToolTip = Loc.T("place.onlinedata.tip"), Checked = host.OnlineData };
		_which = new ListBox { Visible = false, Height = 150, ToolTip = Loc.T("place.which.tip") };
		_which.MouseUp += delegate(object s, MouseEventArgs e)
		{
			if (e.Buttons == MouseButtons.Primary)
			{
				Choose();
			}
		};
		_which.MouseDoubleClick += delegate
		{
			Choose();
		};
		_which.KeyDown += delegate(object s, KeyEventArgs e)
		{
			if (e.Key == Keys.Enter)
			{
				e.Handled = true;
				Choose();
			}
		};
		_side = new NumericStepper { MinValue = 10, MaxValue = 100000, DecimalPlaces = 0, Increment = 50, Value = host.AreaSide, ToolTip = Loc.T("place.side") };
		_onlineSearch.CheckedChanged += delegate
		{
			_host.OnlineSearch = _onlineSearch.Checked == true;
		};
		_onlineData.CheckedChanged += delegate
		{
			_host.OnlineData = _onlineData.Checked == true;
		};
		_side.ValueChanged += delegate
		{
			_host.AreaSide = _side.Value;
		};
		_go.Click += async delegate
		{
			await GoAsync();
		};
		_text.KeyDown += async (s, e) =>
		{
			if (e.Key == Keys.Enter)
			{
				e.Handled = true;
				await GoAsync();
			}
		};
		_use.Click += delegate
		{
			UseHere();
		};
		find.Click += delegate
		{
			_host.RunCommand("_TerrainProviders");
		};
		StackLayout row = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 4 };
		row.Items.Add(new StackLayoutItem(_text, true));
		row.Items.Add(new StackLayoutItem(_go));
		StackLayout sideRow = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6, VerticalContentAlignment = VerticalAlignment.Center };
		sideRow.Items.Add(new Label { Text = Loc.T("place.side") });
		sideRow.Items.Add(new StackLayoutItem(_side, true));
		StackLayout buttons = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 4 };
		buttons.Items.Add(new StackLayoutItem(_use, true));
		buttons.Items.Add(new StackLayoutItem(find, true));
		StackLayout col = new StackLayout { Spacing = 4, Padding = new Padding(0, 0, 0, 4), HorizontalContentAlignment = HorizontalAlignment.Stretch };
		col.Items.Add(new Label { Text = Loc.T("place.title"), Font = SystemFonts.Bold(), TextColor = Color.FromArgb(Accessibility.Palette.Navy) });
		if (host.FirstRunHintPending)
		{
			Label hint = new Label { Text = FirstRun.Hint(Loc.French), Wrap = WrapMode.Word, TextColor = Color.FromArgb(Accessibility.Palette.HintText) };
			col.Items.Add(hint);
			host.FirstRunHintShown();
		}
		col.Items.Add(row);
		col.Items.Add(_status);
		col.Items.Add(_which);
		col.Items.Add(sideRow);
		col.Items.Add(_auto);
		col.Items.Add(_onlineSearch);
		col.Items.Add(_onlineData);
		col.Items.Add(buttons);
		col.Items.Add(_plan);
		Content = col;
	}

	private async Task GoAsync()
	{
		if (_busy)
		{
			return;
		}
		string text = _text.Text ?? "";
		_busy = true;
		_go.Enabled = false;
		_use.Enabled = false;
		_status.Text = "...";
		try
		{
			ResolveOptions ro = new ResolveOptions { OnlineAllowed = _host.OnlineSearch, French = Loc.French, SharedThrottle = true };
			PlaceFix fix = null;
			string error = null;
			_choices = new PlaceChoice[0];
			_which.Visible = false;
			using (HttpClientGet http = new HttpClientGet(null, null, NetPurpose.PlaceSearch, () => _host.OnlineSearch))
			{
				ro.Http = http;
				try
				{
					fix = await Task.Run(() => PlaceResolver.ResolveAsync(text, ro)).ConfigureAwait(true);
				}
				catch (TerraException ex)
				{
					if (ex.Msg.Code == "E1410")
					{
						_choices = PlaceParser.Choices(text);
					}
					error = PlaceAnswer.Failure(ex.Msg, Loc.French);
				}
			}
			if (_choices.Count >= 2)
			{
				// "Which one?": the list, the most populous first; picking one goes on exactly as a found place does
				_fix = null;
				_current = null;
				_status.Text = Loc.F("place.which", text.Trim());
				_plan.Text = "";
				_auto.Visible = false;
				_which.Items.Clear();
				foreach (string line in PlaceAnswer.ChoiceLines(_choices))
				{
					_which.Items.Add(line);
				}
				_which.Visible = true;
				return;
			}
			if (fix == null)
			{
				_fix = null;
				_current = null;
				_status.Text = Loc.F("place.fail", error ?? "");
				_plan.Text = "";
				_auto.Visible = false;
				return;
			}
			Show(fix);
		}
		finally
		{
			_busy = false;
			_go.Enabled = true;
		}
	}

	/// <summary>What was understood: the line, the data listed for it, the choice of map zone, the button that centres the area.</summary>
	private void Show(PlaceFix fix)
	{
		_fix = fix;
		double side = _side.Value;
		_current = PlacePlan.For(fix, side);
		// typed coordinates (or UTM, MGRS, a plus code, a map link) get the populated place nearest to them, offline ("2.1 km SW of Name, Region")
		string nearest = _current.NearestLine(Loc.French);
		_status.Text = Loc.F("place.found", _current.StatusLine(Loc.French)) + (nearest.Length > 0 ? "\n" + nearest : "") + (fix.Warnings.Count > 0 ? "\n" + string.Join("\n", System.Linq.Enumerable.Select(fix.Warnings, w => w.ToString())) : "");
		_plan.Text = _current.Summary(Loc.French);
		bool noCrs = string.IsNullOrWhiteSpace(_host.KnownCrs);
		_auto.Visible = noCrs;
		_auto.Text = Loc.F("place.autozone", _current.AutoCrs.Epsg);
		_auto.Checked = false;
		_use.Enabled = true;
	}

	private void Choose()
	{
		int i = _which.SelectedIndex;
		if (i >= 0 && i < _choices.Count)
		{
			PlaceFix chosen = _choices[i].Fix;
			_choices = new PlaceChoice[0];
			_which.Visible = false;
			Show(chosen);
		}
	}

	private void UseHere()
	{
		if (_fix == null)
		{
			return;
		}
		try
		{
			PlaceArea a = _host.UsePlace(_fix, _text.Text ?? "", _side.Value, _auto.Checked == true);
			_status.Text = Loc.F("place.centred", a.Aoi.XMin.ToString("F1", CultureInfo.InvariantCulture), a.Aoi.XMax.ToString("F1", CultureInfo.InvariantCulture), a.Aoi.YMin.ToString("F1", CultureInfo.InvariantCulture), a.Aoi.YMax.ToString("F1", CultureInfo.InvariantCulture), a.Crs.Epsg);
			if (_current != null && NearestPlace.IsTypedPosition(_fix.Kind))
			{
				// the area was centred on a typed position: the populated place nearest to the centre of the area
				_status.Text += "\n" + _current.AreaNearestLine(Loc.French);
			}
		}
		catch (TerraException ex)
		{
			_status.Text = ex.Msg.Code == "E201" ? Loc.T("place.nocrs") : ex.Msg.ToString();
		}
	}
}
