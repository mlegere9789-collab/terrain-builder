using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;
using Terra.Figures;

namespace Terra.UI;

public enum FigureDialogAction
{
	Cancel,
	Place,
	PickArea
}

public sealed class FigureDialogResult
{
	public FigureDialogAction Action;

	public FigureJobOptions Options;
}

/// <summary>
/// The figure window: step 1 chooses person, animal or crowd; step 2 adjusts it beside a live picture.
/// Dropdowns, sliders and buttons for the common settings, a searchable list for every other setting, Back and Exit at the bottom,
/// scroll bars on the settings column, and a size that is clamped to the screen.
/// </summary>
public sealed class FigureDialog : Dialog<FigureDialogResult>
{
	private readonly Job _job = new Job();
	private readonly bool _edit;
	private readonly IList<V2> _area;
	private readonly string _areaText;
	private readonly ImageView _picture = new ImageView();
	private readonly Label _summary = new Label { Wrap = WrapMode.Word };
	private readonly Label _note = new Label { Wrap = WrapMode.Word };
	private readonly Panel _page = new Panel();
	private readonly Panel _settingsHost = new Panel();
	private SettingsPanel _more;
	private readonly UITimer _timer = new UITimer { Interval = 0.25 };
	private int _generation;
	private double _yaw = 30;
	private bool _loading;
	private Button _place;
	private Scrollable _leftScroll;

	/// <summary>The picture follows the window: smaller in a small window, never larger than its natural size.</summary>
	private void FitPicture()
	{
		PictureFit.Size(Math.Max(1, Width), Math.Max(1, Height), out int w, out int h);
		_picture.Size = new Size(w, h);
		if (_leftScroll != null)
		{
			_leftScroll.Width = w + 40;
		}
	}

	private FigureJobOptions Fo => _job.Figures;

	public FigureDialog(FigureJobOptions options, bool editMode, IList<V2> area, string areaText)
	{
		_job.Figures = Copy(options);
		_edit = editMode;
		_area = area;
		_areaText = areaText;
		Title = Loc.T("fig.ui.title");
		Resizable = true;
		Padding = new Padding(10);
		RectangleF wa = Screen.PrimaryScreen.WorkingArea;
		WindowPlacement.Rect r = WindowPlacement.Compute(null, wa.X, wa.Y, wa.Width, wa.Height, 640, 480, 1000, 720);
		AutoSize = false;
		MinimumSize = new Size(r.MinWidth, r.MinHeight);
		Size = new Size(r.Width, r.Height);
		Location = new Point(r.X, r.Y);
		_timer.Elapsed += delegate
		{
			_timer.Stop();
			RenderPreview();
		};
		AbortButton = null;
		SizeChanged += delegate { FitPicture(); };
		Closed += delegate
		{
			_timer.Stop();
			_generation++;
		};
		if (editMode)
		{
			ShowAdjust();
		}
		else
		{
			ShowChoose();
		}
	}

	public static FigureJobOptions Copy(FigureJobOptions o)
	{
		return new FigureJobOptions
		{
			Kind = o.Kind, Detail = o.Detail, UseTexture = o.UseTexture, SnapToGround = o.SnapToGround, ReuseBlocks = o.ReuseBlocks, LayerName = o.LayerName,
			Person = PersonSpecs.Clone(o.Person), Animal = AnimalBuilder.Clone(o.Animal),
			Crowd = new FigureCrowdOptions
			{
				Count = o.Crowd.Count, DensityPerSquareMetre = o.Crowd.DensityPerSquareMetre, Profile = o.Crowd.Profile, Arrangement = o.Crowd.Arrangement, FlowDeg = o.Crowd.FlowDeg, GroupShare = o.Crowd.GroupShare,
				Variants = o.Crowd.Variants, MinSpacing = o.Crowd.MinSpacing, Seed = o.Crowd.Seed, SkinShadeMin = o.Crowd.SkinShadeMin, SkinShadeMax = o.Crowd.SkinShadeMax
			}
		};
	}

	// ------------------------------------------------------------------ step 1
	private void ShowChoose()
	{
		Label head = new Label { Text = Loc.T("fig.ui.step1"), Font = SystemFonts.Bold(14f) };
		StackLayout col = new StackLayout { Orientation = Orientation.Vertical, Spacing = 10, Padding = new Padding(6) };
		col.Items.Add(head);
		foreach (FigureKind k in new[] { FigureKind.Person, FigureKind.Animal, FigureKind.Crowd })
		{
			FigureKind kind = k;
			Button b = new Button { Text = Loc.T("fig.ui.choose." + k.ToString().ToLowerInvariant()), Height = 54, Font = SystemFonts.Bold(12f) };
			b.Click += delegate
			{
				Fo.Kind = kind;
				ShowAdjust();
			};
			col.Items.Add(b);
			col.Items.Add(new Label { Text = Loc.T("fig.ui.choose." + k.ToString().ToLowerInvariant() + ".tip"), Wrap = WrapMode.Word, TextColor = Color.FromArgb(Accessibility.Palette.HintText) });
		}
		Scrollable scroll = new Scrollable { Content = col, Border = BorderType.None, ExpandContentWidth = true };
		_page.Content = new TableLayout
		{
			Spacing = new Size(6, 8),
			Rows =
			{
				new TableRow(scroll) { ScaleHeight = true },
				new TableRow(ButtonsRow(false))
			}
		};
		Content = _page;
	}

	private Control ButtonsRow(bool showBack)
	{
		Button exit = new Button { Text = Loc.T("fig.ui.exit") };
		exit.Click += delegate { Finish(FigureDialogAction.Cancel); };
		StackLayout row = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 8 };
		if (showBack && !_edit)
		{
			Button back = new Button { Text = Loc.T("fig.ui.back") };
			back.Click += delegate { ShowChoose(); Content = _page; };
			row.Items.Add(back);
		}
		row.Items.Add(exit);
		row.Items.Add(new StackLayoutItem(null, true));
		if (showBack)
		{
			_place = new Button { Text = _edit ? Loc.T("fig.ui.update") : Loc.T("fig.ui.place") };
			_place.Font = SystemFonts.Bold();
			_place.Click += delegate { Finish(FigureDialogAction.Place); };
			row.Items.Add(_place);
			DefaultButton = _place;
		}
		return row;
	}

	private void Finish(FigureDialogAction action)
	{
		if (_more != null)
		{
			_more.Apply();
		}
		Close(new FigureDialogResult { Action = action, Options = Copy(Fo) });
	}

	// ------------------------------------------------------------------ step 2
	private void ShowAdjust()
	{
		_loading = true;
		Label head = new Label { Text = Loc.T("fig.ui.step2") + "  -  " + Loc.T("fig.kind." + Fo.Kind), Font = SystemFonts.Bold(13f) };
		FitPicture();
		Slider turn = new Slider { MinValue = 0, MaxValue = 359, Value = (int)_yaw };
		turn.ValueChanged += delegate { _yaw = turn.Value; Changed(); };
		StackLayout views = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 4 };
		foreach ((string key, int yaw) in new[] { ("fig.ui.view.front", 0), ("fig.ui.view.side", 90), ("fig.ui.view.back", 180) })
		{
			Button vb = new Button { Text = Loc.T(key) };
			int y = yaw;
			vb.Click += delegate { _yaw = y; turn.Value = y; Changed(); };
			views.Items.Add(vb);
		}
		StackLayout left = new StackLayout { Orientation = Orientation.Vertical, Spacing = 6, Padding = new Padding(2) };
		left.Items.Add(_picture);
		left.Items.Add(views);
		left.Items.Add(new Label { Text = Loc.T("fig.ui.view.turn") });
		left.Items.Add(turn);
		left.Items.Add(_summary);
		left.Items.Add(_note);
		_settingsHost.Content = BuildSettings();
		Scrollable right = new Scrollable { Content = _settingsHost, Border = BorderType.None, ExpandContentWidth = true };
		// the picture column scrolls too, so on a small screen nothing under the picture is cut off and the button row below stays in view
		_leftScroll = new Scrollable { Content = left, Border = BorderType.None, ExpandContentWidth = true, ExpandContentHeight = false };
		FitPicture();
		TableLayout body = new TableLayout
		{
			Spacing = new Size(10, 6),
			Rows =
			{
				new TableRow(new TableCell(_leftScroll, false), new TableCell(right, true)) { ScaleHeight = true }
			}
		};
		_page.Content = new TableLayout
		{
			Spacing = new Size(6, 8),
			Rows =
			{
				new TableRow(head),
				new TableRow(body) { ScaleHeight = true },
				new TableRow(ButtonsRow(true))
			}
		};
		Content = _page;
		_loading = false;
		Changed();
	}

	private Control BuildSettings()
	{
		StackLayout col = new StackLayout { Orientation = Orientation.Vertical, Spacing = 6, Padding = new Padding(4) };
		switch (Fo.Kind)
		{
		case FigureKind.Person:
			PersonControls(col);
			break;
		case FigureKind.Animal:
			AnimalControls(col);
			break;
		default:
			CrowdControls(col);
			break;
		}
		col.Items.Add(Section(Loc.T("fig.ui.sec.output"), OutputControls()));
		// every other setting of figures, searchable
		HashSet<string> paths = new HashSet<string>(JobOptions.All.Where((JobOption o) => o.Path.StartsWith("Figures.", StringComparison.Ordinal)).Select((JobOption o) => o.Path), StringComparer.OrdinalIgnoreCase);
		_more = new SettingsPanel(_job, paths) { Height = 260 };
		Expander ex = new Expander { Header = new Label { Text = Loc.T("fig.ui.sec.more"), Font = SystemFonts.Bold() }, Content = _more, Expanded = false };
		col.Items.Add(ex);
		return col;
	}

	private static Control Section(string title, Control content)
	{
		Expander e = new Expander { Header = new Label { Text = title, Font = SystemFonts.Bold() }, Content = content, Expanded = true };
		return e;
	}

	private void Changed()
	{
		if (_loading)
		{
			return;
		}
		if (_more != null)
		{
			_more.Refresh();
		}
		_summary.Text = Loc.T("fig.ui.preview.wait");
		_timer.Stop();
		_timer.Start();
	}

	// ------------------------------------------------------------------ controls
	private DropDown EnumDrop<T>(string group, T current, Action<T> set) where T : struct
	{
		DropDown d = new DropDown();
		T[] values = Enum.GetValues(typeof(T)).Cast<T>().ToArray();
		foreach (T v in values)
		{
			d.Items.Add(new ListItem { Text = Loc.T("fig." + group + "." + v), Key = v.ToString() });
		}
		d.SelectedIndex = Math.Max(0, Array.IndexOf(values, current));
		d.SelectedIndexChanged += delegate
		{
			if (d.SelectedIndex >= 0)
			{
				set(values[d.SelectedIndex]);
				Changed();
			}
		};
		return d;
	}

	private DropDown ColourDrop(string[] names, string current, Action<string> set)
	{
		DropDown d = new DropDown();
		List<string> list = new List<string>(names);
		if (!list.Contains(current, StringComparer.OrdinalIgnoreCase))
		{
			list.Add(current);
		}
		foreach (string n in list)
		{
			d.Items.Add(new ListItem { Text = FigureColours.Label(n), Key = n });
		}
		d.SelectedIndex = Math.Max(0, list.FindIndex((string n) => string.Equals(n, current, StringComparison.OrdinalIgnoreCase)));
		d.SelectedIndexChanged += delegate
		{
			if (d.SelectedIndex >= 0)
			{
				set(list[d.SelectedIndex]);
				Changed();
			}
		};
		return d;
	}

	private Control Slide(string label, double min, double max, double value, double step, string format, Action<double> set)
	{
		int steps = (int)Math.Round((max - min) / step);
		Slider s = new Slider { MinValue = 0, MaxValue = steps, Value = (int)Math.Round((M(value, min, max) - min) / step) };
		Label val = new Label { Text = value.ToString(format, System.Globalization.CultureInfo.CurrentCulture), Width = 56 };
		s.ValueChanged += delegate
		{
			double v = min + s.Value * step;
			val.Text = v.ToString(format, System.Globalization.CultureInfo.CurrentCulture);
			set(v);
			Changed();
		};
		return Labelled(label, new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6, Items = { new StackLayoutItem(s, true), val } });
	}

	private static double M(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);

	private static Control Labelled(string label, Control c)
	{
		return new StackLayout { Orientation = Orientation.Vertical, Spacing = 2, Items = { new Label { Text = label }, c } };
	}

	private CheckBox Check(string label, bool value, Action<bool> set)
	{
		CheckBox c = new CheckBox { Text = label, Checked = value };
		c.CheckedChanged += delegate { set(c.Checked == true); Changed(); };
		return c;
	}

	private Control NumberBox(string label, double value, Action<double> set, string prompt = null)
	{
		TextBox t = new TextBox { Text = value.ToString("0.###", System.Globalization.CultureInfo.CurrentCulture) };
		t.TextChanged += delegate
		{
			if (double.TryParse(t.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.CurrentCulture, out double v))
			{
				set(v);
				Changed();
			}
		};
		return Labelled(label, t);
	}

	private void PersonControls(StackLayout col)
	{
		FigurePersonOptions p = Fo.Person;
		DropDown preset = new DropDown();
		foreach (string n in FigurePresets.Names)
		{
			preset.Items.Add(new ListItem { Text = Loc.T("fig.ui.preset." + n), Key = n });
		}
		preset.Items.Add(new ListItem { Text = Loc.T("fig.ui.preset.Custom"), Key = "Custom" });
		preset.SelectedIndex = FigurePresets.Names.Length;
		preset.SelectedIndexChanged += delegate
		{
			if (preset.SelectedIndex >= 0 && preset.SelectedIndex < FigurePresets.Names.Length)
			{
				FigurePersonOptions np = FigurePresets.Get(FigurePresets.Names[preset.SelectedIndex]);
				np.Activity = Fo.Person.Activity;
				_job.Figures.Person = np;
				ShowAdjust();
			}
		};
		Button surprise = new Button { Text = Loc.T("fig.ui.randomise") };
		surprise.Click += delegate
		{
			_job.Figures.Person = FigurePresets.Random(DateTime.UtcNow.Ticks & 0xFFFFFF, Fo.Person.Activity);
			ShowAdjust();
		};
		col.Items.Add(Labelled(Loc.T("fig.ui.preset"), new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6, Items = { new StackLayoutItem(preset, true), surprise } }));
		StackLayout body = new StackLayout { Orientation = Orientation.Vertical, Spacing = 6 };
		body.Items.Add(Slide(Loc.T("fig.ui.age"), 0, 100, p.Age, 0.5, "0.#", v => p.Age = v));
		body.Items.Add(Labelled(Loc.T("fig.ui.sex"), EnumDrop("sex", p.Sex, v => p.Sex = v)));
		body.Items.Add(NumberBox(Loc.T("fig.ui.height"), p.HeightCm, v => p.HeightCm = v));
		body.Items.Add(Slide(Loc.T("fig.ui.heightPct"), 1, 99, p.HeightPercentile, 1, "0", v => p.HeightPercentile = v));
		body.Items.Add(Slide(Loc.T("fig.ui.build"), 1, 99, p.BuildPercentile, 1, "0", v => p.BuildPercentile = v));
		body.Items.Add(Slide(Loc.T("fig.ui.population"), 0.85, 1.15, p.PopulationScale, 0.01, "0.00", v => p.PopulationScale = v));
		col.Items.Add(Section(Loc.T("fig.ui.sec.body"), body));
		StackLayout look = new StackLayout { Orientation = Orientation.Vertical, Spacing = 6 };
		look.Items.Add(Slide(Loc.T("fig.ui.skin"), 0, 1, p.SkinShade, 0.01, "0.00", v => p.SkinShade = v));
		look.Items.Add(Labelled(Loc.T("fig.ui.hairStyle"), EnumDrop("hair", p.HairStyle, v => p.HairStyle = v)));
		look.Items.Add(Labelled(Loc.T("fig.ui.hairColour"), ColourDrop(FigureColours.Hair, p.HairColour, v => p.HairColour = v)));
		look.Items.Add(Check(Loc.T("fig.ui.autoGrey"), p.AutoGrey, v => p.AutoGrey = v));
		look.Items.Add(Labelled(Loc.T("fig.ui.eyeColour"), ColourDrop(FigureColours.Eyes, p.EyeColour, v => p.EyeColour = v)));
		col.Items.Add(Section(Loc.T("fig.ui.sec.look"), look));
		StackLayout clothes = new StackLayout { Orientation = Orientation.Vertical, Spacing = 6 };
		clothes.Items.Add(Labelled(Loc.T("fig.ui.top"), Pair(EnumDrop("top", p.Top, v => p.Top = v), ColourDrop(FigureColours.Clothes, p.TopColour, v => p.TopColour = v))));
		clothes.Items.Add(Labelled(Loc.T("fig.ui.bottom"), Pair(EnumDrop("bottom", p.Bottom, v => p.Bottom = v), ColourDrop(FigureColours.Clothes, p.BottomColour, v => p.BottomColour = v))));
		clothes.Items.Add(Labelled(Loc.T("fig.ui.shoes"), Pair(EnumDrop("shoes", p.Shoes, v => p.Shoes = v), ColourDrop(FigureColours.Clothes, p.ShoeColour, v => p.ShoeColour = v))));
		clothes.Items.Add(Labelled(Loc.T("fig.ui.hat"), Pair(EnumDrop("hat", p.Hat, v => p.Hat = v), ColourDrop(FigureColours.Clothes, p.HatColour, v => p.HatColour = v))));
		clothes.Items.Add(new StackLayout { Orientation = Orientation.Horizontal, Spacing = 16, Items = { Check(Loc.T("fig.ui.backpack"), p.Backpack, v => p.Backpack = v), Check(Loc.T("fig.ui.glasses"), p.Glasses, v => p.Glasses = v) } });
		col.Items.Add(Section(Loc.T("fig.ui.sec.clothes"), clothes));
		StackLayout pose = new StackLayout { Orientation = Orientation.Vertical, Spacing = 6 };
		pose.Items.Add(Labelled(Loc.T("fig.ui.activity"), EnumDrop("activity", p.Activity, v => p.Activity = v)));
		pose.Items.Add(Slide(Loc.T("fig.ui.phase"), 0, 1, p.Phase, 0.025, "0.00", v => p.Phase = v));
		pose.Items.Add(Slide(Loc.T("fig.ui.intensity"), 0, 1, p.Intensity, 0.05, "0.00", v => p.Intensity = v));
		pose.Items.Add(Slide(Loc.T("fig.ui.posture"), 0, 1, p.Posture, 0.05, "0.00", v => p.Posture = v));
		pose.Items.Add(Slide(Loc.T("fig.ui.facing"), -180, 180, p.FacingDeg, 5, "0", v => p.FacingDeg = v));
		col.Items.Add(Section(Loc.T("fig.ui.sec.pose"), pose));
	}

	private static Control Pair(Control a, Control b)
	{
		return new TableLayout { Spacing = new Size(6, 0), Rows = { new TableRow(new TableCell(a, true), new TableCell(b, true)) } };
	}

	private void AnimalControls(StackLayout col)
	{
		FigureAnimalOptions a = Fo.Animal;
		StackLayout body = new StackLayout { Orientation = Orientation.Vertical, Spacing = 6 };
		DropDown species = EnumDrop("species", a.Species, v =>
		{
			a.Species = v;
			SpeciesInfo info = AnimalCatalog.Info(v);
			a.CoatColour = info.DefaultCoat;
			a.SecondaryColour = info.DefaultSecondary;
			a.Pose = AnimalCatalog.Allowed(v, a.Pose);
			Application.Instance.AsyncInvoke(ShowAdjust);
		});
		body.Items.Add(Labelled(Loc.T("fig.ui.species"), species));
		DropDown pose = new DropDown();
		AnimalPose[] poses = AnimalCatalog.PosesFor(a.Species).ToArray();
		foreach (AnimalPose p in poses)
		{
			pose.Items.Add(new ListItem { Text = Loc.T("fig.pose." + p), Key = p.ToString() });
		}
		pose.SelectedIndex = Math.Max(0, Array.IndexOf(poses, a.Pose));
		pose.SelectedIndexChanged += delegate
		{
			if (pose.SelectedIndex >= 0)
			{
				a.Pose = poses[pose.SelectedIndex];
				Changed();
			}
		};
		body.Items.Add(Labelled(Loc.T("fig.ui.pose"), pose));
		body.Items.Add(Slide(Loc.T("fig.ui.phase"), 0, 1, a.Phase, 0.025, "0.00", v => a.Phase = v));
		body.Items.Add(Slide(Loc.T("fig.ui.size"), 0.4, 1.8, a.SizeScale, 0.05, "0.00", v => a.SizeScale = v));
		body.Items.Add(Slide(Loc.T("fig.ui.maturity"), 0, 1, a.Maturity, 0.05, "0.00", v => a.Maturity = v));
		body.Items.Add(Labelled(Loc.T("fig.ui.coat"), ColourDrop(FigureColours.Coats, a.CoatColour, v => a.CoatColour = v)));
		body.Items.Add(Labelled(Loc.T("fig.ui.coat2"), ColourDrop(FigureColours.Coats, a.SecondaryColour, v => a.SecondaryColour = v)));
		body.Items.Add(Slide(Loc.T("fig.ui.facing"), -180, 180, a.FacingDeg, 5, "0", v => a.FacingDeg = v));
		col.Items.Add(Section(Loc.T("fig.ui.sec.animal"), body));
	}

	private void CrowdControls(StackLayout col)
	{
		FigureCrowdOptions c = Fo.Crowd;
		StackLayout body = new StackLayout { Orientation = Orientation.Vertical, Spacing = 6 };
		Button pick = new Button { Text = Loc.T("fig.ui.crowd.pick") };
		pick.Click += delegate { Finish(FigureDialogAction.PickArea); };
		body.Items.Add(new Label { Text = Loc.T("fig.ui.hint.crowd.area"), Wrap = WrapMode.Word });
		body.Items.Add(pick);
		body.Items.Add(new Label { Text = _areaText ?? Loc.T("fig.ui.crowd.noarea") });
		body.Items.Add(NumberBox(Loc.T("fig.ui.count"), c.Count, v => c.Count = (int)Math.Max(0, Math.Round(v))));
		body.Items.Add(Slide(Loc.T("fig.ui.density"), 0.01, 2.0, c.DensityPerSquareMetre, 0.01, "0.00", v => c.DensityPerSquareMetre = v));
		body.Items.Add(Labelled(Loc.T("fig.ui.profile"), EnumDrop("profile", c.Profile, v => c.Profile = v)));
		body.Items.Add(Labelled(Loc.T("fig.ui.arrangement"), EnumDrop("arrangement", c.Arrangement, v => c.Arrangement = v)));
		body.Items.Add(Slide(Loc.T("fig.ui.flow"), -180, 180, c.FlowDeg, 5, "0", v => c.FlowDeg = v));
		body.Items.Add(Slide(Loc.T("fig.ui.groups"), 0, 1, c.GroupShare, 0.05, "0.00", v => c.GroupShare = v));
		body.Items.Add(Slide(Loc.T("fig.ui.variants"), 1, 100, c.Variants, 1, "0", v => c.Variants = (int)v));
		body.Items.Add(Slide(Loc.T("fig.ui.spacing"), 0.3, 2.0, c.MinSpacing, 0.05, "0.00", v => c.MinSpacing = v));
		body.Items.Add(Slide(Loc.T("fig.ui.skinMin"), 0, 1, c.SkinShadeMin, 0.05, "0.00", v => c.SkinShadeMin = v));
		body.Items.Add(Slide(Loc.T("fig.ui.skinMax"), 0, 1, c.SkinShadeMax, 0.05, "0.00", v => c.SkinShadeMax = v));
		Button reseed = new Button { Text = Loc.T("fig.ui.randomise") };
		reseed.Click += delegate { c.Seed = (DateTime.UtcNow.Ticks & 0xFFFFFF); Changed(); };
		body.Items.Add(reseed);
		col.Items.Add(Section(Loc.T("fig.ui.sec.crowd"), body));
	}

	private Control OutputControls()
	{
		StackLayout body = new StackLayout { Orientation = Orientation.Vertical, Spacing = 6 };
		body.Items.Add(Labelled(Loc.T("fig.ui.detail"), EnumDrop("detail", Fo.Detail, v => Fo.Detail = v)));
		body.Items.Add(Check(Loc.T("fig.ui.snap"), Fo.SnapToGround, v => Fo.SnapToGround = v));
		body.Items.Add(Check(Loc.T("fig.ui.reuse"), Fo.ReuseBlocks, v => Fo.ReuseBlocks = v));
		body.Items.Add(Check(Loc.T("fig.ui.texture"), Fo.UseTexture, v => Fo.UseTexture = v));
		body.Items.Add(new Label { Text = Loc.T("fig.ui.hint.scale"), Wrap = WrapMode.Word, TextColor = Color.FromArgb(Accessibility.Palette.HintText) });
		return body;
	}

	// ------------------------------------------------------------------ preview
	private void RenderPreview()
	{
		int gen = ++_generation;
		FigureJobOptions snap = Copy(Fo);
		double yaw = _yaw;
		IList<V2> area = _area;
		bool french = Loc.French;
		Task.Run(() =>
		{
			try
			{
				return DrawPreview(snap, yaw, area);
			}
			catch (TerraException ex)
			{
				return (null, ex.Msg.ToString());
			}
		}).ContinueWith(t =>
		{
			Application.Instance.AsyncInvoke(delegate
			{
				if (gen != _generation || t.IsFaulted)
				{
					return;
				}
				(byte[] png, string text) = t.Result;
				if (png != null)
				{
					using (MemoryStream ms = new MemoryStream(png))
					{
						_picture.Image = new Bitmap(ms);
					}
				}
				_summary.Text = text ?? "";
			});
		});
	}

	private static (byte[] png, string text) DrawPreview(FigureJobOptions o, double yaw, IList<V2> area)
	{
		FigureDetail detail = o.Detail == FigureDetail.High ? FigureDetail.Medium : o.Detail;
		if (o.Kind == FigureKind.Person)
		{
			PersonFigure f = PersonBuilder.Build(o.Person, detail);
			string note = string.Join(" ", f.Messages.Where((Msg m) => m.Severity != Severity.Info).Select((Msg m) => m.ToString()));
			return (Draw(f.Mesh, yaw, 340, 440), Loc.F("fig.ui.summary", FigureLabels.Activity(f.Spec.Activity), f.Measures.Age, f.Measures.Stature * 100.0, f.Measures.Mass, f.Mesh.TriangleCount) + (note.Length > 0 ? "\n" + note : ""));
		}
		if (o.Kind == FigureKind.Animal)
		{
			AnimalFigure f = AnimalBuilder.Build(o.Animal, detail);
			f.Mesh.Bounds(out V3 mn, out V3 mx);
			string note = string.Join(" ", f.Messages.Where((Msg m) => m.Severity != Severity.Info).Select((Msg m) => m.ToString()));
			return (Draw(f.Mesh, yaw, 340, 440), Loc.F("fig.ui.summary.animal", FigureLabels.Species(f.Spec.Species), mx.Z - mn.Z, f.Mesh.TriangleCount) + (note.Length > 0 ? "\n" + note : ""));
		}
		IList<V2> poly = area ?? new List<V2> { new V2(0, 0), new V2(30, 0), new V2(30, 20), new V2(0, 20) };
		CrowdResult res = CrowdPlanner.Plan(poly, o.Crowd);
		Raster r = CrowdPreview.Render(res, poly, 340, 340);
		return (r.ToPng(), Loc.F("fig.ui.summary.crowd", res.Members.Count, res.AreaSquareMetres, res.Variants.Count));
	}

	private static byte[] Draw(FigureMesh mesh, double yaw, int w, int h)
	{
		mesh.Bounds(out V3 min, out V3 max);
		double span = Math.Max(Math.Max(max.Z - min.Z, Math.Max(max.X - min.X, max.Y - min.Y)) * 1.12, 0.05);
		Raster r = new Raster(w, h);
		V3 c = new V3((min.X + max.X) / 2, (min.Y + max.Y) / 2, (min.Z + max.Z) / 2);
		r.Draw(mesh, yaw, 8, 0, 0, span / Math.Min(w, h), -c);
		return r.ToPng();
	}
}
