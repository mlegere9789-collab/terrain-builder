using System;
using System.Collections.Generic;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;
using Terra.City;
using Terra.Core;

namespace Terra.UI;

/// <summary>What the dialog asks of the command that opened it (picking in the model, reading the data's facts).</summary>
public interface ICityDialogHost
{
	/// <summary>Lets the user pick the area in the model (the dialog is hidden meanwhile); true when an area was picked.</summary>
	bool PickArea(CityAreaChoice kind);

	/// <summary>Reads the chosen source cheaply and fills <see cref="CityDialogModel.Facts"/>, <see cref="CityDialogModel.FileCrs"/> and the point object count.</summary>
	void Inspect(CityDialogModel model);

	/// <summary>Asks for point cloud files; returns the paths (empty when cancelled).</summary>
	IReadOnlyList<string> ChooseFiles();
}

/// <summary>
/// The city dialog: three pages (data, what to build, check and build) with Back and Exit, scroll bars on every page and a size that
/// fits the screen. All rules are in <see cref="CityDialogModel"/>.
/// </summary>
public sealed class CityDialog : Dialog<bool>
{
	private readonly CityDialogModel _m;

	private readonly ICityDialogHost _host;

	private readonly Job _job;

	private readonly Panel _body = new Panel();

	private readonly Button _back = new Button();

	private readonly Button _next = new Button();

	private readonly Button _exit = new Button();

	private readonly Label _title = new Label();

	private readonly Label _status = new Label
	{
		Wrap = WrapMode.Word
	};

	private SettingsPanel _advanced;

	private bool _closing;

	public CityDialog(CityDialogModel model, Job job, ICityDialogHost host)
	{
		_m = model;
		_job = job;
		_host = host;
		_job.City = _m.Options;
		Title = Loc.T("city.dialog.title");
		Resizable = true;
		Padding = new Padding(12);
		WindowPlacement.Rect r = CityDialogModel.WindowFor(Screen.PrimaryScreen.WorkingArea.Width, Screen.PrimaryScreen.WorkingArea.Height, 100.0);
		ClientSize = new Size(r.Width, r.Height);
		MinimumSize = new Size(r.MinWidth, r.MinHeight);
		_title.Font = SystemFonts.Bold();
		_back.Text = Loc.T("city.dialog.back");
		_next.Text = Loc.T("city.dialog.next");
		_exit.Text = Loc.T("city.dialog.exit");
		_back.Click += delegate
		{
			if (_m.Back())
			{
				Show();
			}
		};
		_next.Click += delegate
		{
			OnNext();
		};
		_exit.Click += delegate
		{
			OnExit();
		};
		AbortButton = null;
		Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
		{
			if (!_closing && !_m.Confirmed && _m.Dirty && !Confirm())
			{
				e.Cancel = true;
			}
		};
		Content = new TableLayout
		{
			Spacing = new Size(0, 8),
			Rows =
			{
				new TableRow(_title),
				new TableRow(new Scrollable
				{
					Content = _body,
					ExpandContentWidth = true,
					Border = BorderType.None
				})
				{
					ScaleHeight = true
				},
				new TableRow(_status),
				new TableRow(FormLayout.Bar(_back, _next, _exit))
			}
		};
		Show();
	}

	private bool Confirm()
	{
		DialogResult res = MessageBox.Show(this, Loc.T("city.dialog.exit.text"), Loc.T("city.dialog.exit.title"), MessageBoxButtons.YesNo, MessageBoxType.Question, MessageBoxDefaultButton.No);
		return res == DialogResult.Yes;
	}

	private void OnExit()
	{
		if (_m.Exit() && !Confirm())
		{
			return;
		}
		_closing = true;
		Close(false);
	}

	private void OnNext()
	{
		if (_m.Page == CityPage.Review)
		{
			if (_m.CanBuild(out string reason))
			{
				_advanced?.Apply();
				_m.Confirm();
				_closing = true;
				Close(true);
			}
			else
			{
				_status.Text = Loc.T(reason);
			}
			return;
		}
		if (_m.Next())
		{
			if (_m.Page == CityPage.Review)
			{
				_advanced?.Apply();
				_host.Inspect(_m);
				_m.Refresh();
			}
			Show();
		}
		else
		{
			_m.CanNext(out string why);
			_status.Text = Loc.T(why);
		}
	}

	private static DropDown Drop(IReadOnlyList<CityChoice> choices, string selected, Action<string> set)
	{
		DropDown d = new DropDown
		{
			DataStore = choices.Select((CityChoice c) => c.Text).ToList()
		};
		d.SelectedIndex = Math.Max(0, choices.ToList().FindIndex((CityChoice c) => c.Id == selected));
		d.SelectedIndexChanged += delegate
		{
			if (d.SelectedIndex >= 0)
			{
				set(choices[d.SelectedIndex].Id);
			}
		};
		return d;
	}

	private static CheckBox Check(string textKey, bool value, Action<bool> set)
	{
		CheckBox c = new CheckBox
		{
			Text = Loc.T(textKey),
			Checked = value
		};
		c.CheckedChanged += delegate
		{
			set(c.Checked == true);
		};
		return c;
	}

	private void Show()
	{
		_status.Text = "";
		_back.Enabled = _m.CanBack;
		_next.Text = _m.Page == CityPage.Review ? Loc.T("city.dialog.build") : Loc.T("city.dialog.next");
		_title.Text = Loc.T(_m.Page == CityPage.Data ? "city.dialog.page.data" : (_m.Page == CityPage.Build ? "city.dialog.page.build" : "city.dialog.page.review"));
		switch (_m.Page)
		{
		case CityPage.Data:
			_body.Content = DataPage();
			break;
		case CityPage.Build:
			_body.Content = BuildPage();
			break;
		default:
			_body.Content = ReviewPage();
			break;
		}
		if (_m.Page == CityPage.Review && !_m.CanBuild(out string reason))
		{
			_status.Text = Loc.T(reason);
		}
		else if (_m.Page == CityPage.Review)
		{
			_status.Text = Loc.T("city.dialog.status.ready");
		}
	}

	private Control DataPage()
	{
		DynamicLayout l = new DynamicLayout
		{
			Spacing = new Size(8, 8),
			Padding = new Padding(4)
		};
		l.AddRow(new Label { Text = Loc.T("city.dialog.source") });
		l.AddRow(Drop(_m.AvailableSources, _m.SourceId, delegate(string id)
		{
			_m.SourceId = id;
			Show();
		}));
		if (_m.Source == CitySource.Files)
		{
			ListBox list = new ListBox
			{
				DataStore = _m.Files.ToList(),
				Height = 120
			};
			Button add = new Button { Text = Loc.T("city.dialog.files.add") };
			add.Click += delegate
			{
				foreach (string f in _host.ChooseFiles())
				{
					if (!_m.Files.Contains(f))
					{
						_m.Files.Add(f);
					}
				}
				_m.Touch();
				_host.Inspect(_m);
				Show();
			};
			Button clear = new Button { Text = Loc.T("city.dialog.files.clear") };
			clear.Click += delegate
			{
				_m.Files.Clear();
				_m.Touch();
				Show();
			};
			l.AddRow(_m.Files.Count == 0 ? (Control)new Label { Text = Loc.T("city.dialog.files.none") } : list);
			l.AddRow(FormLayout.Bar(add, clear));
			if (!string.IsNullOrWhiteSpace(_m.FileCrs))
			{
				l.AddRow(new Label { Text = Loc.F("city.dialog.crs.detected", _m.FileCrs), Wrap = WrapMode.Word });
			}
			else
			{
				l.AddRow(new Label { Text = Loc.T("city.dialog.crs") });
				ComboBox crs = new ComboBox { Text = _m.CrsText };
				foreach (string suggestion in _m.CrsSuggestions)
				{
					crs.Items.Add(suggestion);
				}
				crs.TextChanged += delegate
				{
					_m.CrsText = crs.Text;
					_m.Touch();
				};
				l.AddRow(crs);
				l.AddRow(new Label { Text = Loc.T("city.dialog.crs.hint"), Wrap = WrapMode.Word });
			}
		}
		else if (_m.Source == CitySource.Provider)
		{
			l.AddRow(new Label { Text = Loc.T("city.dialog.provider") });
			l.AddRow(Drop(_m.Providers, _m.ProviderId, delegate(string id)
			{
				_m.ProviderId = id;
				_m.Touch();
			}));
			l.AddRow(Check("city.dialog.online", _m.Options.OnlineConsent, delegate(bool v)
			{
				_m.Options.OnlineConsent = v;
				_m.Touch();
			}));
		}
		l.AddRow(new Label { Text = Loc.T("city.dialog.area") });
		l.AddRow(Drop(CityDialogModel.AreaChoices, _m.AreaId, delegate(string id)
		{
			_m.AreaId = id;
			Show();
		}));
		if (_m.Area != CityAreaChoice.Whole)
		{
			Button pick = new Button { Text = _m.AreaPicked ? Loc.T("city.dialog.area.done") : Loc.T("city.dialog.area.pick") };
			pick.Click += delegate
			{
				_m.AreaPicked = _host.PickArea(_m.Area);
				Show();
			};
			l.AddRow(pick);
		}
		l.Add(null);
		return l;
	}

	private Control BuildPage()
	{
		DynamicLayout l = new DynamicLayout
		{
			Spacing = new Size(8, 8),
			Padding = new Padding(4)
		};
		l.AddRow(new Label { Text = Loc.T("city.dialog.detail") });
		l.AddRow(Drop(CityDialogModel.DetailChoices, _m.DetailId, delegate(string id)
		{
			_m.DetailId = id;
		}));
		l.AddRow(new Label { Text = Loc.T("city.dialog.classes") });
		l.AddRow(Drop(CityDialogModel.ClassChoices, _m.ClassId, delegate(string id)
		{
			_m.ClassId = id;
		}));
		l.AddRow(new Label { Text = Loc.T("city.dialog.things") });
		l.AddRow(Check("city.dialog.sheds", _m.Options.DetectSheds, delegate(bool v)
		{
			_m.Options.DetectSheds = v;
			_m.Touch();
		}));
		l.AddRow(Check("city.dialog.towers", _m.Options.DetectTowers, delegate(bool v)
		{
			_m.Options.DetectTowers = v;
			_m.Touch();
		}));
		l.AddRow(Check("city.dialog.walls", _m.Options.DetectWalls, delegate(bool v)
		{
			_m.Options.DetectWalls = v;
			_m.Touch();
		}));
		l.AddRow(Check("city.dialog.fences", _m.Options.DetectFences, delegate(bool v)
		{
			_m.Options.DetectFences = v;
			_m.Touch();
		}));
		l.AddRow(Check("city.dialog.bridges", _m.Options.DetectBridges, delegate(bool v)
		{
			_m.Options.DetectBridges = v;
			_m.Touch();
		}));
		l.AddRow(new Label { Text = Loc.T("city.dialog.base") });
		l.AddRow(Drop(CityDialogModel.BaseChoices, _m.BaseId, delegate(string id)
		{
			_m.BaseId = id;
		}));
		l.AddRow(new Label { Text = Loc.T("city.dialog.export") });
		l.AddRow(Drop(CityDialogModel.ExportChoices, _m.ExportFormat, delegate(string id)
		{
			_m.ExportFormat = id;
			_m.Touch();
		}));
		_advanced = new SettingsPanel(_job, CityDialogModel.AdvancedPaths().ToList());
		l.AddRow(new Expander
		{
			Header = new Label { Text = Loc.T("city.dialog.advanced") },
			Content = _advanced,
			Expanded = false
		});
		l.Add(null);
		return l;
	}

	private Control ReviewPage()
	{
		DynamicLayout l = new DynamicLayout
		{
			Spacing = new Size(8, 8),
			Padding = new Padding(4)
		};
		l.AddRow(new Label { Text = _m.Summary(), Wrap = WrapMode.Word });
		l.AddRow(new Label { Text = Loc.T("city.dialog.advice"), Font = SystemFonts.Bold() });
		if (_m.Advice != null)
		{
			foreach (AdviceItem a in _m.Advice.Items)
			{
				Color c = a.Severity == Severity.Block ? Color.FromArgb(Accessibility.Palette.Block) : (a.Severity == Severity.Warn ? Color.FromArgb(Accessibility.Palette.NodataOutline) : SystemColors.ControlText);
				l.AddRow(new Label { Text = "- " + a, TextColor = c, Wrap = WrapMode.Word });
			}
		}
		l.Add(null);
		return l;
	}
}
