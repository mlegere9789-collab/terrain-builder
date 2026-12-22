using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Eto.Drawing;
using Eto.Forms;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.UI;

/// <summary>What the chooser hands back: the coordinate system, the height system and the height unit (the three values of <c>JobSource</c>), and whether it is for all the files that need one.</summary>
public sealed record CrsChooserResult(string Crs, string Vertical, string VerticalUnit, string Name, bool Exit);

/// <summary>What the chooser is told: the files it is for, where their numbers lie, the place of the job and what is already chosen.</summary>
/// <param name="Files">The names of the files (shown in the first line).</param>
/// <param name="Extent">minX, maxX, minY, maxY of the numbers of the files (null when not known).</param>
/// <param name="PlaceLat">Latitude of the place of the job (NaN when none).</param>
/// <param name="PlaceLon">Longitude of the place of the job (NaN when none).</param>
/// <param name="InitialCrs">The system already named ("" when none).</param>
/// <param name="InitialHeights">The position of the heights choice already made (<see cref="HeightsChoice"/>).</param>
public sealed record CrsChooserContext(IReadOnlyList<string> Files, double[]? Extent, double PlaceLat, double PlaceLon, string InitialCrs, int InitialHeights);

/// <summary>
/// "Set the coordinate system..." (FixZ): a point cloud or raster that states no coordinate system used to stop the audit with "no coordinate system in the file" and the wizard gave no way out. Here the person searches
/// the registry (name, EPSG code, country, state, "UTM 19N") and sees the unit of every system, or presses "Suggest from the data" for the few systems in which the numbers of the files land where the place is. A
/// suggestion is only a suggestion: nothing is applied until "Use this system". The heights are asked separately, with the unit of the horizontal system as the clear default, so that no height is converted silently.
/// The searches run on worker threads; the decisions are in <see cref="CrsSearch"/>, <see cref="CrsSuggest"/> and <see cref="HeightsChoice"/>.
/// </summary>
public sealed class CrsChooserDialog : Dialog<CrsChooserResult?>
{
	private readonly CrsChooserContext _ctx;

	private readonly TextBox _search = new TextBox
	{
		PlaceholderText = Loc.T("crschooser.search.hint")
	};

	private readonly ListBox _results = new ListBox
	{
		Height = 190
	};

	private readonly Label _state = new Label
	{
		Wrap = WrapMode.Word,
		TextColor = Color.FromArgb(Accessibility.Palette.HintText)
	};

	private readonly Label _chosen = new Label
	{
		Wrap = WrapMode.Word,
		Font = SystemFonts.Bold()
	};

	private readonly DropDown _heights = new DropDown();

	private readonly Label _heightsHint = new Label
	{
		Wrap = WrapMode.Word,
		TextColor = Color.FromArgb(Accessibility.Palette.HintText)
	};

	private readonly Button _use = new Button
	{
		Text = Loc.T("crschooser.use")
	};

	private readonly UITimer _timer = new UITimer
	{
		Interval = 0.35
	};

	private readonly List<(string Id, string Name)> _shown = new List<(string, string)>();

	private int _generation;

	private string _id = "";

	private string _name = "";

	public CrsChooserDialog(CrsChooserContext ctx)
	{
		_ctx = ctx;
		Title = Loc.T("crschooser.title");
		Resizable = true;
		Padding = new Padding(12);
		RectangleF wa = Screen.PrimaryScreen.WorkingArea;
		WindowPlacement.Rect placement = WindowPlacement.Compute(null, wa.X, wa.Y, wa.Width, wa.Height, 520, 520, 680, 700);
		AutoSize = false;
		MinimumSize = new Size(placement.MinWidth, placement.MinHeight);
		Size = new Size(placement.Width, placement.Height);
		Location = new Point(placement.X, placement.Y);
		string names = ctx.Files.Count <= 3 ? string.Join(", ", ctx.Files) : string.Join(", ", ctx.Files.Take(3)) + ", ...";
		Label intro = new Label
		{
			Text = Loc.F("crschooser.intro", ctx.Files.Count, names),
			Wrap = WrapMode.Word
		};
		Button suggest = new Button
		{
			Text = Loc.T("crschooser.suggest"),
			ToolTip = Loc.T("crschooser.suggest.tip")
		};
		suggest.Click += delegate
		{
			Suggest();
		};
		foreach (HeightsChoice c in HeightsChoice.All)
		{
			((Collection<IListItem>)_heights.Items).Add(new ListItem
			{
				Text = Loc.T(c.Key),
				Key = c.Index.ToString(System.Globalization.CultureInfo.InvariantCulture)
			});
		}
		_heights.SelectedIndex = Math.Max(0, Math.Min(HeightsChoice.All.Count - 1, ctx.InitialHeights));
		_heights.SelectedIndexChanged += delegate
		{
			ShowHeightsHint();
		};
		_search.TextChanged += delegate
		{
			_timer.Stop();
			_timer.Start();
		};
		_timer.Elapsed += delegate
		{
			_timer.Stop();
			Search();
		};
		_results.SelectedIndexChanged += delegate
		{
			Pick();
		};
		_results.MouseDoubleClick += delegate
		{
			if (_id.Length > 0)
			{
				Done();
			}
		};
		_use.Enabled = false;
		_use.Click += delegate
		{
			Done();
		};
		Button back = new Button
		{
			Text = Loc.T(DialogNav.BackKey),
			ToolTip = Loc.T(DialogNav.BackTipKey)
		};
		back.Click += delegate
		{
			Close(null);
		};
		Button exit = new Button
		{
			Text = Loc.T(DialogNav.ExitKey),
			ToolTip = Loc.T(DialogNav.ExitTipKey)
		};
		exit.Click += delegate
		{
			Close(new CrsChooserResult("", "", "", "", Exit: true));
		};
		DefaultButton = _use;
		AbortButton = back;
		StackLayout buttons = new StackLayout
		{
			Orientation = Orientation.Horizontal,
			Spacing = 6
		};
		buttons.Items.Add(new StackLayoutItem(null, true));
		buttons.Items.Add(new StackLayoutItem(back));
		buttons.Items.Add(new StackLayoutItem(exit));
		buttons.Items.Add(new StackLayoutItem(_use));
		Label heightsTitle = new Label
		{
			Text = Loc.T("crschooser.heights"),
			Font = SystemFonts.Bold()
		};
		TableLayout body = new TableLayout
		{
			Spacing = new Size(4, 8)
		};
		body.Rows.Add(new TableRow(new TableCell(intro, true)));
		body.Rows.Add(new TableRow(new TableCell(_search, true)));
		body.Rows.Add(new TableRow(new TableCell(FormLayout.Bar(suggest), true)));
		body.Rows.Add(new TableRow(new TableCell(_state, true)));
		body.Rows.Add(new TableRow(new TableCell(_results, true)));
		body.Rows.Add(new TableRow(new TableCell(_chosen, true)));
		body.Rows.Add(new TableRow(new TableCell(heightsTitle, true)));
		body.Rows.Add(new TableRow(new TableCell(_heights, true)));
		body.Rows.Add(new TableRow(new TableCell(_heightsHint, true)));
		body.Rows.Add(new TableRow());
		TableLayout layout = new TableLayout
		{
			Spacing = new Size(4, 8)
		};
		layout.Rows.Add(new TableRow(new TableCell(FormLayout.Scroll(body), true))
		{
			ScaleHeight = true
		});
		layout.Rows.Add(new TableRow(new TableCell(buttons, true)));
		Content = layout;
		_state.Text = Loc.T("crschooser.start");
		_chosen.Text = Loc.T("crschooser.none");
		if (ctx.InitialCrs.Length > 0)
		{
			_search.Text = ctx.InitialCrs;
		}
		ShowHeightsHint();
		Closed += delegate
		{
			_generation++;
			_timer.Stop();
		};
	}

	private bool HasPlace => !double.IsNaN(_ctx.PlaceLat) && !double.IsNaN(_ctx.PlaceLon);

	private void ShowHeightsHint()
	{
		HeightsChoice c = HeightsChoice.At(_heights.SelectedIndex);
		string unit = VerticalUnitChoice.DefaultFor(_id);
		_heightsHint.Text = c.Index == 0 ? Loc.F("crschooser.heights.default", unit.Length > 0 ? VerticalUnitChoice.Describe(unit, Loc.French) : Loc.T("crschooser.heights.unknown")) : Loc.T("crschooser.heights.named");
	}

	private void Fill(IEnumerable<(string Id, string Name, string Text)> rows, string state)
	{
		_shown.Clear();
		Collection<IListItem> items = (Collection<IListItem>)_results.Items;
		items.Clear();
		foreach ((string id, string name, string text) in rows)
		{
			_shown.Add((id, name));
			items.Add(new ListItem
			{
				Text = text,
				Key = id
			});
		}
		_state.Text = state;
		Pick();
	}

	private void Pick()
	{
		int i = _results.SelectedIndex;
		if (i >= 0 && i < _shown.Count)
		{
			_id = _shown[i].Id;
			_name = _shown[i].Name;
			_chosen.Text = Loc.F("crschooser.chosen", _id, _name, UnitWords(_id));
			_use.Enabled = true;
		}
		else
		{
			_id = "";
			_name = "";
			_chosen.Text = Loc.T("crschooser.none");
			_use.Enabled = false;
		}
		ShowHeightsHint();
	}

	private static string UnitWords(string id)
	{
		string unit = VerticalUnitChoice.DefaultFor(id);
		return unit.Length == 0 ? Loc.T("crschooser.unit.unknown") : CrsSuggestion.UnitWords(unit, Loc.French);
	}

	private void Search()
	{
		string text = (_search.Text ?? "").Trim();
		int gen = ++_generation;
		if (text.Length == 0)
		{
			Fill(Array.Empty<(string, string, string)>(), Loc.T("crschooser.start"));
			return;
		}
		_state.Text = Loc.T("crschooser.searching");
		double lat = _ctx.PlaceLat;
		double lon = _ctx.PlaceLon;
		Task.Run(delegate
		{
			IReadOnlyList<CrsFound> found;
			try
			{
				found = CrsSearch.Find(text, 60, lat, lon);
			}
			catch (Exception ex) when (!(ex is OperationCanceledException))
			{
				found = Array.Empty<CrsFound>();
			}
			Application.Instance.AsyncInvoke(delegate
			{
				if (gen != _generation)
				{
					return;
				}
				Fill(found.Select(f => (f.Id, f.Name, f.Label(Loc.French) + (f.ContainsPlace ? "  " + Loc.T("crschooser.coversplace") : ""))), found.Count == 0 ? Loc.F("crschooser.nothing", text) : Loc.F("crschooser.found", found.Count));
			});
		});
	}

	private void Suggest()
	{
		if (_ctx.Extent == null)
		{
			_state.Text = Loc.T("crschooser.noextent");
			return;
		}
		int gen = ++_generation;
		_state.Text = Loc.T("crschooser.suggesting");
		double[] e = _ctx.Extent;
		double lat = _ctx.PlaceLat;
		double lon = _ctx.PlaceLon;
		Task.Run(delegate
		{
			IReadOnlyList<CrsSuggestion> list;
			try
			{
				list = CrsSuggest.Suggest(e[0], e[1], e[2], e[3], lat, lon, 5);
			}
			catch (Exception ex) when (!(ex is OperationCanceledException))
			{
				list = Array.Empty<CrsSuggestion>();
			}
			Application.Instance.AsyncInvoke(delegate
			{
				if (gen != _generation)
				{
					return;
				}
				string state = list.Count == 0 ? Loc.T(HasPlace ? "crschooser.suggest.none" : "crschooser.suggest.none.noplace") : Loc.T(HasPlace ? "crschooser.suggest.some" : "crschooser.suggest.some.noplace");
				Fill(list.Select(s => (s.Id, s.Name, s.Label(Loc.French) + (double.IsNaN(s.DistanceKm) ? "" : "  " + Loc.F("crschooser.distance", s.DistanceKm.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture))) + (s.Alternatives != null && s.Alternatives.Count > 0 ? "  " + Loc.F("crschooser.alternatives", string.Join("; ", s.Alternatives.Take(3))) : ""))), state);
			});
		});
	}

	private void Done()
	{
		HeightsChoice h = HeightsChoice.At(_heights.SelectedIndex);
		Close(new CrsChooserResult(_id, h.Vertical, h.UnitId, _name, Exit: false));
	}
}
