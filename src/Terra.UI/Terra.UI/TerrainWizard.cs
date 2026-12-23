using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Eto;
using Eto.Drawing;
using Eto.Forms;
using Terra.Audit;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;
using Terra.Pipeline;

namespace Terra.UI;

public sealed class TerrainWizard : Dialog<WizardResult>
{
	private enum DrawKind
	{
		None,
		ExtraArea,
		Zone,
		Redetail
	}

	private sealed class UiProgress : IProgress<IngestProgress>
	{
		private readonly Action<IngestProgress> _show;

		private long _last;

		public UiProgress(Action<IngestProgress> show)
		{
			_show = show;
		}

		public void Report(IngestProgress p)
		{
			IngestProgress p2 = p;
			long num = Environment.TickCount;
			if (!(p2.Fraction < 1.0) || num - Interlocked.Read(ref _last) >= 100)
			{
				Interlocked.Exchange(ref _last, num);
				Application.Instance.AsyncInvoke((Action)delegate
				{
					_show(p2);
				});
			}
		}
	}

	public const int QuickScreen = 0;

	public const int DataScreen = 1;

	public const int ModelScreen = 2;

	public const int BuildScreen = 3;

	public const int ScreenCount = 4;

	private static readonly string[] HelpTopics = new string[4] { "wizard", "tab.data", "tab.surface", "tab.build" };

	private readonly WizardResult _r;

	private readonly Control[] _screens = (Control[])(object)new Control[4];

	private readonly Scrollable?[] _scrolls = (Scrollable?[])(object)new Scrollable[4];

	private readonly Panel _host = new Panel();

	private readonly Label _status = new Label
	{
		Text = Loc.T("status.ready"),
		Wrap = (WrapMode)1
	};

	private readonly ProgressBar _progress = new ProgressBar
	{
		MinValue = 0,
		MaxValue = 100
	};

	private readonly UITimer _debounce = new UITimer
	{
		Interval = 0.45
	};

	private int _screen = -1;

	private bool _loading;

	private bool _closed;

	private string? _startJson;

	private WizardLevel _level;

	private bool _fitting;

	private int _fitPasses;

	private Label _stepLabel;

	private readonly Button[] _chips = (Button[])(object)new Button[4];

	private DropDown _levelDrop;

	private TextBox _search;

	private Button _searchLink;

	private Button _allBtn;

	private readonly ListBox _results = new ListBox
	{
		Height = 150,
		Visible = false
	};

	private readonly List<SearchHit> _hits = new List<SearchHit>();

	private bool _searchSync;

	private Control? _footer;

	private readonly Button _backBtn = new Button();

	private readonly Button _nextBtn = new Button();

	private readonly Button _buildBtn = new Button();

	private readonly Button _previewBtn = new Button();

	private readonly Button _helpBtn = new Button();

	private readonly Button _exitBtn = new Button();

	private readonly AsyncOperation<string> _estOp = new AsyncOperation<string>();

	private readonly AsyncOperation<(QuickPlan? plan, string problem)> _planOp = new AsyncOperation<(QuickPlan, string)>();

	private readonly List<Expander> _chain = new List<Expander>();

	private readonly Dictionary<string, Control> _focus = new Dictionary<string, Control>(StringComparer.OrdinalIgnoreCase);

	private readonly Dictionary<string, Expander[]> _chains = new Dictionary<string, Expander[]>(StringComparer.OrdinalIgnoreCase);

	private readonly Dictionary<(StepId step, string section), Expander> _sectionStart = new Dictionary<(StepId, string), Expander>();

	private readonly Dictionary<string, SettingRow> _rows = new Dictionary<string, SettingRow>(StringComparer.OrdinalIgnoreCase);

	private DetailChoice _pickDetail;

	private readonly TileMapView _map = new TileMapView();

	private readonly TileMapView _mapQuick = new TileMapView();

	private IReadOnlyList<TileInfo> _tiles = Array.Empty<TileInfo>();

	private Aoi? _aoi;

	private bool _fieldsEdited;

	private bool _modeSync;

	private readonly DropDown _areaMode = new DropDown();

	private readonly DropDown _savedAois = new DropDown();

	private readonly DropDown _extraMode = new DropDown();

	private readonly DropDown _zoneMode = new DropDown();

	private readonly DropDown _zoneDetail = new DropDown();

	private readonly DropDown _redetailMode = new DropDown();

	private readonly DropDown _redetailDetail = new DropDown();

	private readonly DropDown _sectionMode = new DropDown();

	private readonly DropDown _shape = new DropDown();

	private readonly Label _areaSize = new Label
	{
		Wrap = (WrapMode)1
	};

	private readonly Label _areaWarn = new Label
	{
		Wrap = (WrapMode)1,
		Font = SystemFonts.Bold((float?)null, (FontDecoration)0),
		TextColor = Color.FromArgb(Accessibility.Palette.Block),
		Visible = false
	};

	private readonly Label _quickSite = new Label
	{
		Wrap = (WrapMode)1,
		Font = SystemFonts.Bold((float?)null, (FontDecoration)0),
		TextColor = Color.FromArgb(Accessibility.Palette.Warn),
		Visible = false
	};

	private AreaStart _areaStart = new AreaStart(null, NeedsSite: false, 0, 0L, 0.0);

	private readonly Label _quickAreaSize = new Label
	{
		Wrap = (WrapMode)1
	};

	private readonly Label _quickAreaWarn = new Label
	{
		Wrap = (WrapMode)1,
		Font = SystemFonts.Bold((float?)null, (FontDecoration)0),
		TextColor = Color.FromArgb(Accessibility.Palette.Block),
		Visible = false
	};

	private readonly TextBox _xmin = new TextBox();

	private readonly TextBox _xmax = new TextBox();

	private readonly TextBox _ymin = new TextBox();

	private readonly TextBox _ymax = new TextBox();

	private readonly TextBox _position = new TextBox();

	private readonly TextBox _sectionName = new TextBox();

	private readonly TextBox _sectionPoints = new TextBox();

	private readonly List<AreaSpec> _areaList = new List<AreaSpec>();

	private readonly List<DetailZone> _zoneList = new List<DetailZone>();

	private readonly List<RedetailRegion> _redetailList = new List<RedetailRegion>();

	private readonly List<SectionSpec> _sectionList = new List<SectionSpec>();

	private readonly EntryList _areaEntries = new EntryList();

	private readonly EntryList _zoneEntries = new EntryList();

	private readonly EntryList _redetailEntries = new EntryList();

	private readonly EntryList _sectionEntries = new EntryList();

	private readonly Label _breakInfo = new Label();

	private Label? _extrasHead;

	private DrawKind _drawKind;

	private static readonly AreaChoice[] AreaChoices = new AreaChoice[6]
	{
		AreaChoice.WholeData,
		AreaChoice.WholeTile,
		AreaChoice.Draw,
		AreaChoice.Rhino,
		AreaChoice.File,
		AreaChoice.Saved
	};

	private readonly ListBox _files = new ListBox
	{
		Height = 110
	};

	private readonly ListBox _photos = new ListBox
	{
		Height = 70
	};

	private readonly Dictionary<string, string> _origins = new Dictionary<string, string>();

	private readonly Dictionary<string, double[]?> _photoBounds = new Dictionary<string, double[]>();

	private readonly Dictionary<string, bool> _photoFit = new Dictionary<string, bool>();

	private readonly Label _dropInfo = new Label
	{
		Wrap = (WrapMode)1
	};

	private readonly ProgressBar _ingestBar = new ProgressBar
	{
		MinValue = 0,
		MaxValue = 100,
		Visible = false
	};

	private readonly Label _ingestText = new Label
	{
		Visible = false
	};

	private readonly Button _ingestCancel = new Button
	{
		Visible = false
	};

	private CancellationTokenSource? _statusCts;

	private int _statusGen;

	private int _statusTotal;

	private readonly AsyncOperation<PartialIngest> _ingestOp = new AsyncOperation<PartialIngest>();

	private readonly AsyncOperation<AuditReport?> _auditOp = new AsyncOperation<AuditReport>();

	private readonly List<Action<bool>> _auditWaiters = new List<Action<bool>>();

	private readonly Button _quickCancel = new Button
	{
		Visible = false
	};

	// the queue of inputs and its "busy" flag live in a headless helper whose Complete() always lets go of the flag (FixZ)
	private readonly IntakeQueue<(string path, bool photo)> _ingestQueue = new IntakeQueue<(string, bool)>();

	private bool _ingestBusy => _ingestQueue.Busy;

	private int _statusPending;

	private readonly Dictionary<string, FileStatus> _fileStatus = new Dictionary<string, FileStatus>();

	private readonly Dictionary<string, DataFileInfo> _dataInfo = new Dictionary<string, DataFileInfo>();

	/// <summary>Every added file that is not elevation data or a photo: files that cannot be used, map layers and documents that are skipped, companion files. They all have a line in the data list (FixZ).</summary>
	private readonly List<DataFileInfo> _unusable = new List<DataFileInfo>();

	/// <summary>What the last "Add" said about empty folders, files added twice, stopped readings ... (fix round AF): shown as lines of the data list until the person removes them.</summary>
	private readonly List<IntakeNote> _notices = new List<IntakeNote>();

	private readonly RefreshThrottle _refreshThrottle = new RefreshThrottle();

	private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

	private readonly DataListView _dataListQuick = new DataListView();

	private readonly DataListView _dataListData = new DataListView();

	/// <summary>The coordinate system, height system and height unit the person named for files that state none, by path (written into the job's sources).</summary>
	private readonly Dictionary<string, NamedChoice> _naming = new Dictionary<string, NamedChoice>(StringComparer.Ordinal);

	private IReadOnlyList<DataLine> _lastLines = Array.Empty<DataLine>();

	private DataLineSummary _lastSummary = new DataLineSummary(0, 0, 0, 0, 0, 0, 0, "");

	private readonly TextArea _sidecarView = new TextArea
	{
		ReadOnly = true,
		Wrap = true,
		Height = 90
	};

	private readonly TextArea _techInfo = new TextArea
	{
		ReadOnly = true,
		Wrap = true,
		Height = 90
	};

	private readonly TextBox _pxmin = new TextBox
	{
		Width = 100
	};

	private readonly TextBox _pymin = new TextBox
	{
		Width = 100
	};

	private readonly TextBox _pxmax = new TextBox
	{
		Width = 100
	};

	private readonly TextBox _pymax = new TextBox
	{
		Width = 100
	};

	private readonly CheckBox _pfit = new CheckBox
	{
		Text = Loc.T("photo.fit")
	};

	private readonly DropDown _recent = new DropDown();

	private readonly AuditListView _auditList = new AuditListView();

	private readonly AuditListView _auditListQuick = new AuditListView();

	private readonly AuditHandled _handled = new AuditHandled();

	private readonly Label _auditDot = new Label
	{
		Text = "●",
		Font = SystemFonts.Bold((float?)Accessibility.Scaled(12f), (FontDecoration)0)
	};

	private readonly Label _auditText = new Label
	{
		Wrap = (WrapMode)1,
		VerticalAlignment = (VerticalAlignment)1
	};

	private readonly Label _quickDot = new Label
	{
		Text = "●",
		Font = SystemFonts.Bold((float?)Accessibility.Scaled(12f), (FontDecoration)0)
	};

	private readonly Label _quickAuditText = new Label
	{
		Wrap = (WrapMode)1,
		VerticalAlignment = (VerticalAlignment)1
	};

	private Expander? _auditExp;

	private Expander? _quickAuditExp;

	private bool _syncingAck;

	private bool _auditStale;

	private readonly UITimer _auditTimer = new UITimer
	{
		Interval = 0.6
	};

	private readonly TextArea _summary = new TextArea
	{
		ReadOnly = true,
		Wrap = true,
		Height = 130
	};

	private readonly Label _est = new Label
	{
		Wrap = (WrapMode)1
	};

	private readonly Label _buildReason = new Label
	{
		Wrap = (WrapMode)1,
		TextColor = Color.FromArgb(Accessibility.Palette.Warn)
	};

	private readonly CheckBox _live = new CheckBox
	{
		Text = Loc.T("live.preview")
	};

	private readonly Label _differ = new Label
	{
		Wrap = (WrapMode)1
	};

	private Button _stepBuild;

	private Button _stepPreview;

	private readonly AsyncOperation<string> _refineOp = new AsyncOperation<string>();

	private readonly Label _quickSummary = new Label
	{
		Wrap = (WrapMode)1,
		Text = Loc.T("quick.nodata")
	};

	private readonly Label _quickAccuracy = new Label
	{
		Wrap = (WrapMode)1
	};

	private readonly Label _quickNotes = new Label
	{
		Wrap = (WrapMode)1,
		TextColor = Color.FromArgb(Accessibility.Palette.HintText)
	};

	private readonly Label _guardLine = new Label
	{
		Wrap = (WrapMode)1,
		Font = SystemFonts.Bold((float?)null, (FontDecoration)0),
		Visible = false
	};

	private readonly Label _quickReason = new Label
	{
		Wrap = (WrapMode)1,
		TextColor = Color.FromArgb(Accessibility.Palette.Warn)
	};

	private readonly Label _previewCaption = new Label
	{
		Wrap = (WrapMode)1,
		TextColor = Color.FromArgb(Accessibility.Palette.HintText),
		Visible = false
	};

	private readonly Label _quickDiffer = new Label
	{
		Wrap = (WrapMode)1
	};

	private readonly RadioButtonList _goalRadio = new RadioButtonList
	{
		Orientation = (Orientation)1
	};

	private readonly RadioButtonList _detailRadio = new RadioButtonList
	{
		Orientation = (Orientation)0
	};

	private readonly CheckBox _contours = new CheckBox();

	private readonly CheckBox _photosChk = new CheckBox();

	private readonly Button _guardSmaller = new Button
	{
		Visible = false
	};

	private readonly Button _guardLower = new Button
	{
		Visible = false
	};

	private readonly Label _gapLine = new Label
	{
		Wrap = (WrapMode)1,
		Font = SystemFonts.Bold((float?)null, (FontDecoration)0),
		TextColor = Color.FromArgb(Accessibility.Palette.Block),
		Visible = false
	};

	private readonly Label _quickScope = new Label
	{
		Wrap = (WrapMode)1,
		TextColor = Color.FromArgb(Accessibility.Palette.HintText)
	};

	private readonly Button _gapSmaller = new Button
	{
		Visible = false
	};

	private readonly Button _gapKeep = new Button
	{
		Visible = false
	};

	private Button _quickBuild;

	private Button _quickPreview;

	private Button _quickResetBtn;

	private Control? _firstRunCard;

	private QuickPlan? _quickPlan;

	private bool _quickTouched;

	private bool _quickSync;

	private bool _previewOn;

	public Func<Job, Func<Action<int, int>, Action<double>, CancellationToken, AuditReport?>>? AuditStarter { get; set; }

	public Func<Job, string>? EstimateFor { get; set; }

	public Func<Job, string>? EstimateRefined { get; set; }

	public Func<Job, Aoi, string>? AreaStats { get; set; }

	public Action<string>? ShowHelp { get; set; }

	public Action<Job>? LivePreview { get; set; }

	public Action? CancelLivePreview { get; set; }

	public Func<string?, (double min, double max)?, string?>? EditRamp { get; set; }

	public Func<IReadOnlyList<(string path, bool job, bool pinned)>>? Recents { get; set; }

	public Action<string, bool>? RecentTouched { get; set; }

	public Func<Job, QuickChoices, (QuickPlan? plan, string problem)>? QuickPlanFor { get; set; }

	public Action<WizardLevel>? LevelChanged { get; set; }

	public int PendingTab { get; set; } = -1;


	public int CurrentTab => _screen;

	public Job CurrentJob => _r.Job;

	public Action<string>? PlacementChanged { get; set; }

	public WizardLevel Level
	{
		get
		{
			return _level;
		}
		set
		{
			_level = value;
			if (_levelDrop != null)
			{
				ApplyLevel();
			}
		}
	}

	private IEnumerable<TileMapView> Maps => new TileMapView[2] { _map, _mapQuick };

	private bool AreaOutsideData => AreaFit.IsOutsideData(_aoi, _tiles);

	private bool AuditRunning => _auditOp.IsRunning;

	private IReadOnlyList<AuditRow> _auditRows => _auditList.Rows;

	public TerrainWizard(Job? start = null, string? placement = null)
	{
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Expected O, but got Unknown
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Expected O, but got Unknown
		//IL_0046: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0052: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Expected O, but got Unknown
		//IL_0060: Unknown result type (might be due to invalid IL or missing references)
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_0079: Expected O, but got Unknown
		//IL_0094: Unknown result type (might be due to invalid IL or missing references)
		//IL_0099: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b0: Expected O, but got Unknown
		//IL_00bc: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c6: Expected O, but got Unknown
		//IL_00c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d1: Expected O, but got Unknown
		//IL_00d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dc: Expected O, but got Unknown
		//IL_00dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e7: Expected O, but got Unknown
		//IL_00e8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f2: Expected O, but got Unknown
		//IL_00f3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fd: Expected O, but got Unknown
		//IL_017b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0185: Expected O, but got Unknown
		//IL_0186: Unknown result type (might be due to invalid IL or missing references)
		//IL_0190: Expected O, but got Unknown
		//IL_0191: Unknown result type (might be due to invalid IL or missing references)
		//IL_019b: Expected O, but got Unknown
		//IL_019c: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a6: Expected O, but got Unknown
		//IL_01a7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b1: Expected O, but got Unknown
		//IL_01b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bc: Expected O, but got Unknown
		//IL_01bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c7: Expected O, but got Unknown
		//IL_01c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d2: Expected O, but got Unknown
		//IL_01d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01dd: Expected O, but got Unknown
		//IL_01de: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ef: Expected O, but got Unknown
		//IL_01f0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0211: Unknown result type (might be due to invalid IL or missing references)
		//IL_0217: Unknown result type (might be due to invalid IL or missing references)
		//IL_0221: Unknown result type (might be due to invalid IL or missing references)
		//IL_022d: Expected O, but got Unknown
		//IL_022e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0233: Unknown result type (might be due to invalid IL or missing references)
		//IL_023a: Unknown result type (might be due to invalid IL or missing references)
		//IL_024f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0255: Unknown result type (might be due to invalid IL or missing references)
		//IL_025f: Unknown result type (might be due to invalid IL or missing references)
		//IL_026b: Expected O, but got Unknown
		//IL_0285: Unknown result type (might be due to invalid IL or missing references)
		//IL_028a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0296: Expected O, but got Unknown
		//IL_0297: Unknown result type (might be due to invalid IL or missing references)
		//IL_029c: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a3: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_02be: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d4: Expected O, but got Unknown
		//IL_02d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_02df: Expected O, but got Unknown
		//IL_02e0: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ea: Expected O, but got Unknown
		//IL_02eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f5: Expected O, but got Unknown
		//IL_02f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_0300: Expected O, but got Unknown
		//IL_0301: Unknown result type (might be due to invalid IL or missing references)
		//IL_030b: Expected O, but got Unknown
		//IL_030c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0316: Expected O, but got Unknown
		//IL_0317: Unknown result type (might be due to invalid IL or missing references)
		//IL_0321: Expected O, but got Unknown
		//IL_037a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0384: Expected O, but got Unknown
		//IL_0385: Unknown result type (might be due to invalid IL or missing references)
		//IL_038a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0397: Expected O, but got Unknown
		//IL_0398: Unknown result type (might be due to invalid IL or missing references)
		//IL_039d: Unknown result type (might be due to invalid IL or missing references)
		//IL_03aa: Expected O, but got Unknown
		//IL_03cc: Unknown result type (might be due to invalid IL or missing references)
		//IL_03d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_03dd: Expected O, but got Unknown
		//IL_03de: Unknown result type (might be due to invalid IL or missing references)
		//IL_03e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ea: Unknown result type (might be due to invalid IL or missing references)
		//IL_03f2: Unknown result type (might be due to invalid IL or missing references)
		//IL_03fe: Expected O, but got Unknown
		//IL_03ff: Unknown result type (might be due to invalid IL or missing references)
		//IL_0404: Unknown result type (might be due to invalid IL or missing references)
		//IL_0410: Expected O, but got Unknown
		//IL_0411: Unknown result type (might be due to invalid IL or missing references)
		//IL_0416: Unknown result type (might be due to invalid IL or missing references)
		//IL_0422: Expected O, but got Unknown
		//IL_0444: Unknown result type (might be due to invalid IL or missing references)
		//IL_0449: Unknown result type (might be due to invalid IL or missing references)
		//IL_0455: Expected O, but got Unknown
		//IL_0482: Unknown result type (might be due to invalid IL or missing references)
		//IL_0487: Unknown result type (might be due to invalid IL or missing references)
		//IL_048e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0495: Unknown result type (might be due to invalid IL or missing references)
		//IL_04a2: Expected O, but got Unknown
		//IL_04a3: Unknown result type (might be due to invalid IL or missing references)
		//IL_04a8: Unknown result type (might be due to invalid IL or missing references)
		//IL_04af: Unknown result type (might be due to invalid IL or missing references)
		//IL_04b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_04c3: Expected O, but got Unknown
		//IL_04c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_04c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_04d6: Expected O, but got Unknown
		//IL_04d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_04dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_04e9: Expected O, but got Unknown
		//IL_04ea: Unknown result type (might be due to invalid IL or missing references)
		//IL_04ef: Unknown result type (might be due to invalid IL or missing references)
		//IL_04fc: Expected O, but got Unknown
		//IL_04fd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0502: Unknown result type (might be due to invalid IL or missing references)
		//IL_050f: Expected O, but got Unknown
		//IL_0510: Unknown result type (might be due to invalid IL or missing references)
		//IL_0515: Unknown result type (might be due to invalid IL or missing references)
		//IL_052a: Expected O, but got Unknown
		//IL_052b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0535: Expected O, but got Unknown
		//IL_0557: Unknown result type (might be due to invalid IL or missing references)
		//IL_055c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0567: Unknown result type (might be due to invalid IL or missing references)
		//IL_0587: Expected O, but got Unknown
		//IL_0588: Unknown result type (might be due to invalid IL or missing references)
		//IL_058d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0594: Unknown result type (might be due to invalid IL or missing references)
		//IL_05a0: Expected O, but got Unknown
		//IL_05a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_05a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_05b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_05d1: Expected O, but got Unknown
		//IL_05d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_05d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_05de: Unknown result type (might be due to invalid IL or missing references)
		//IL_05ea: Expected O, but got Unknown
		//IL_05eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_05f0: Unknown result type (might be due to invalid IL or missing references)
		//IL_0604: Expected O, but got Unknown
		//IL_0605: Unknown result type (might be due to invalid IL or missing references)
		//IL_060a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0611: Unknown result type (might be due to invalid IL or missing references)
		//IL_0618: Unknown result type (might be due to invalid IL or missing references)
		//IL_0628: Expected O, but got Unknown
		//IL_0629: Unknown result type (might be due to invalid IL or missing references)
		//IL_062e: Unknown result type (might be due to invalid IL or missing references)
		//IL_063a: Expected O, but got Unknown
		//IL_063b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0640: Unknown result type (might be due to invalid IL or missing references)
		//IL_0647: Unknown result type (might be due to invalid IL or missing references)
		//IL_064d: Unknown result type (might be due to invalid IL or missing references)
		//IL_065c: Expected O, but got Unknown
		//IL_065d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0662: Unknown result type (might be due to invalid IL or missing references)
		//IL_0677: Expected O, but got Unknown
		//IL_0678: Unknown result type (might be due to invalid IL or missing references)
		//IL_067d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0689: Expected O, but got Unknown
		//IL_0695: Unknown result type (might be due to invalid IL or missing references)
		//IL_069a: Unknown result type (might be due to invalid IL or missing references)
		//IL_06a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_06b6: Expected O, but got Unknown
		//IL_06b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_06bc: Unknown result type (might be due to invalid IL or missing references)
		//IL_06c8: Expected O, but got Unknown
		//IL_06c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_06ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_06d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_06db: Unknown result type (might be due to invalid IL or missing references)
		//IL_06ea: Expected O, but got Unknown
		//IL_06eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_06f0: Unknown result type (might be due to invalid IL or missing references)
		//IL_06f7: Unknown result type (might be due to invalid IL or missing references)
		//IL_070c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0718: Expected O, but got Unknown
		//IL_0719: Unknown result type (might be due to invalid IL or missing references)
		//IL_071e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0725: Unknown result type (might be due to invalid IL or missing references)
		//IL_072b: Unknown result type (might be due to invalid IL or missing references)
		//IL_073a: Expected O, but got Unknown
		//IL_073b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0740: Unknown result type (might be due to invalid IL or missing references)
		//IL_0747: Unknown result type (might be due to invalid IL or missing references)
		//IL_074d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0757: Unknown result type (might be due to invalid IL or missing references)
		//IL_0763: Expected O, but got Unknown
		//IL_0764: Unknown result type (might be due to invalid IL or missing references)
		//IL_0769: Unknown result type (might be due to invalid IL or missing references)
		//IL_0775: Expected O, but got Unknown
		//IL_0776: Unknown result type (might be due to invalid IL or missing references)
		//IL_077b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0787: Expected O, but got Unknown
		//IL_0788: Unknown result type (might be due to invalid IL or missing references)
		//IL_078d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0799: Expected O, but got Unknown
		//IL_079a: Unknown result type (might be due to invalid IL or missing references)
		//IL_07a4: Expected O, but got Unknown
		//IL_07a5: Unknown result type (might be due to invalid IL or missing references)
		//IL_07af: Expected O, but got Unknown
		//IL_07b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_07b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_07c1: Expected O, but got Unknown
		//IL_07c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_07c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_07d3: Expected O, but got Unknown
		//IL_07d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_07d9: Unknown result type (might be due to invalid IL or missing references)
		//IL_07e0: Unknown result type (might be due to invalid IL or missing references)
		//IL_07f5: Unknown result type (might be due to invalid IL or missing references)
		//IL_07fb: Unknown result type (might be due to invalid IL or missing references)
		//IL_0805: Unknown result type (might be due to invalid IL or missing references)
		//IL_0811: Expected O, but got Unknown
		//IL_0812: Unknown result type (might be due to invalid IL or missing references)
		//IL_0817: Unknown result type (might be due to invalid IL or missing references)
		//IL_081e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0824: Unknown result type (might be due to invalid IL or missing references)
		//IL_0833: Expected O, but got Unknown
		//IL_0834: Unknown result type (might be due to invalid IL or missing references)
		//IL_0839: Unknown result type (might be due to invalid IL or missing references)
		//IL_0845: Expected O, but got Unknown
		//IL_0846: Unknown result type (might be due to invalid IL or missing references)
		//IL_084b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0857: Expected O, but got Unknown
		//IL_08a5: Unknown result type (might be due to invalid IL or missing references)
		//IL_091e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0925: Expected O, but got Unknown
		//IL_0929: Unknown result type (might be due to invalid IL or missing references)
		//IL_0944: Unknown result type (might be due to invalid IL or missing references)
		//IL_094a: Expected O, but got Unknown
		//IL_094a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0954: Expected O, but got Unknown
		//IL_096a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0970: Expected O, but got Unknown
		//IL_0970: Unknown result type (might be due to invalid IL or missing references)
		//IL_097a: Expected O, but got Unknown
		//IL_0990: Unknown result type (might be due to invalid IL or missing references)
		//IL_0996: Expected O, but got Unknown
		//IL_0996: Unknown result type (might be due to invalid IL or missing references)
		//IL_099b: Unknown result type (might be due to invalid IL or missing references)
		//IL_09a7: Expected O, but got Unknown
		//IL_09bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_09c3: Expected O, but got Unknown
		//IL_09c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_09cd: Expected O, but got Unknown
		//IL_09de: Unknown result type (might be due to invalid IL or missing references)
		//IL_09e4: Expected O, but got Unknown
		//IL_09e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_09ee: Expected O, but got Unknown
		string placement2 = placement;
		TerrainWizard terrainWizard = this;
		_r = new WizardResult
		{
			Job = (start ?? new Job())
		};
		((Window)this).Title = Loc.T("title");
		((Window)this).Resizable = true;
		((Panel)this).Padding = (Padding)(8);
		ApplyPlacement(placement2);
		Accessibility.Dark = IsDark();
		MakeRows();
		_screens[0] = BuildQuickScreen();
		_screens[1] = BuildDataScreen();
		_screens[2] = BuildModelScreen();
		_screens[3] = BuildBuildScreen();
		Control val = BuildHeader();
		Control val2 = BuildFooter();
		_status.Wrap = (WrapMode)1;
		TableLayout val3 = new TableLayout();
		val3.Spacing = new Size(4, 6);
		val3.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell(val, true)
		}));
		val3.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell((Control)(object)_results, true)
		}));
		val3.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell((Control)(object)_host, true)
		})
		{
			ScaleHeight = true
		});
		val3.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell((Control)(object)_status, true)
		}));
		val3.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell(val2, true)
		}));
		((Panel)this).Content = (Control)(object)val3;
		((Dialog)this).AbortButton = _exitBtn;
		WireEvents();
		((Control)this).KeyDown += OnKey;
		LoadFrom(_r.Job);
		ApplyScale((Control)(object)this);
		ShowScreen(0);
		ApplyLevel();
		try
		{
			if (Collect())
			{
				_startJson = _r.Job.ToJson();
			}
		}
		catch (Exception ex) when (((ex is TerraException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			_startJson = null;
		}
		((Control)this).Shown += delegate
		{
			if (terrainWizard.PendingTab >= 0 && terrainWizard.PendingTab < 4)
			{
				if (terrainWizard.PendingTab > 0 && terrainWizard._level == WizardLevel.Beginner)
				{
					terrainWizard._level = WizardLevel.Standard;
					terrainWizard.ApplyLevel();
				}
				terrainWizard.ShowScreen(terrainWizard.PendingTab);
			}
			terrainWizard.RefreshEstimate();
			terrainWizard.RefreshQuick();
			terrainWizard.ApplyPlacement(placement2);
			terrainWizard.EnsureOnScreen();
		};
		((Control)this).SizeChanged += delegate
		{
			terrainWizard.EnsureOnScreenSoon();
		};
		((Window)this).LocationChanged += delegate
		{
			terrainWizard.EnsureOnScreenSoon();
		};
	}

	private void ApplyPlacement(string? saved)
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_005c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		//IL_008e: Unknown result type (might be due to invalid IL or missing references)
		RectangleF workingArea = Screen.PrimaryScreen.WorkingArea;
		WindowPlacement.Rect rect = WindowPlacement.Compute(saved, workingArea.X, workingArea.Y, workingArea.Width, workingArea.Height);
		((Window)this).AutoSize = false;
		((Panel)this).MinimumSize = new Size(rect.MinWidth, rect.MinHeight);
		((Control)this).Size = new Size(rect.Width, rect.Height);
		((Window)this).Location = new Point(rect.X, rect.Y);
	}

	private void EnsureOnScreen()
	{
		//IL_0027: Unknown result type (might be due to invalid IL or missing references)
		//IL_002c: Unknown result type (might be due to invalid IL or missing references)
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_014a: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ab: Unknown result type (might be due to invalid IL or missing references)
		//IL_0179: Unknown result type (might be due to invalid IL or missing references)
		//IL_0192: Unknown result type (might be due to invalid IL or missing references)
		if (_fitting || _closed)
		{
			return;
		}
		_fitting = true;
		try
		{
			RectangleF workingArea = (((Window)this).Screen ?? Screen.PrimaryScreen).WorkingArea;
			Rectangle bounds = ((Window)this).Bounds;
			int num = R(bounds.X);
			int num2 = R(bounds.Y);
			int num3 = R(bounds.Width);
			int num4 = R(bounds.Height);
			double num5 = num2 + num4;
			if (_footer != null && _footer.Loaded)
			{
				PointF val = _footer.PointToScreen(new PointF(0f, (float)_footer.Height));
				num5 = Math.Max(num5, val.Y + 8f);
			}
			int h = Math.Max(num4, R((float)(num5 - (double)num2)));
			WindowPlacement.Rect rect = WindowPlacement.Fit(num, num2, num3, h, workingArea.X, workingArea.Y, workingArea.Width, workingArea.Height);
			if (rect.X != num || rect.Y != num2 || rect.Width != num3 || rect.Height != num4)
			{
				((Panel)this).MinimumSize = new Size(rect.MinWidth, rect.MinHeight);
				if (rect.Width != num3 || rect.Height != num4)
				{
					((Control)this).Size = new Size(rect.Width, rect.Height);
				}
				((Window)this).Location = new Point(rect.X, rect.Y);
			}
		}
		catch (Exception ex) when (((ex is InvalidOperationException || ex is NotSupportedException || ex is NullReferenceException) ? 1 : 0) != 0)
		{
			((TextControl)_status).Text = ex.Message;
		}
		finally
		{
			_fitting = false;
		}
	}

	private static int R(float v)
	{
		return (int)Math.Round(v);
	}

	private void EnsureOnScreenSoon()
	{
		if (_fitting || _closed || !((Control)this).Loaded || _fitPasses > 6)
		{
			return;
		}
		_fitPasses++;
		Application.Instance.AsyncInvoke((Action)delegate
		{
			if (!_closed)
			{
				EnsureOnScreen();
			}
		});
	}

	private Control BuildHeader()
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_0048: Expected O, but got Unknown
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_006f: Expected O, but got Unknown
		//IL_0070: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		//IL_008a: Expected O, but got Unknown
		//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00da: Expected O, but got Unknown
		//IL_0116: Unknown result type (might be due to invalid IL or missing references)
		//IL_011b: Unknown result type (might be due to invalid IL or missing references)
		//IL_012b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0140: Expected O, but got Unknown
		//IL_016f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0174: Unknown result type (might be due to invalid IL or missing references)
		//IL_0184: Unknown result type (might be due to invalid IL or missing references)
		//IL_0199: Expected O, but got Unknown
		//IL_01b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01db: Expected O, but got Unknown
		//IL_023f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0244: Unknown result type (might be due to invalid IL or missing references)
		//IL_0256: Unknown result type (might be due to invalid IL or missing references)
		//IL_027f: Expected O, but got Unknown
		//IL_02a8: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ad: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02bc: Expected O, but got Unknown
		//IL_02f0: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f5: Unknown result type (might be due to invalid IL or missing references)
		//IL_02fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0303: Unknown result type (might be due to invalid IL or missing references)
		//IL_030b: Expected O, but got Unknown
		//IL_0318: Unknown result type (might be due to invalid IL or missing references)
		//IL_0322: Expected O, but got Unknown
		//IL_0338: Unknown result type (might be due to invalid IL or missing references)
		//IL_033f: Expected O, but got Unknown
		//IL_0343: Unknown result type (might be due to invalid IL or missing references)
		//IL_035e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0364: Expected O, but got Unknown
		//IL_036d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0373: Expected O, but got Unknown
		//IL_0375: Unknown result type (might be due to invalid IL or missing references)
		//IL_037a: Unknown result type (might be due to invalid IL or missing references)
		//IL_038a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0397: Expected O, but got Unknown
		//IL_0392: Unknown result type (might be due to invalid IL or missing references)
		//IL_0398: Expected O, but got Unknown
		//IL_03a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_03a7: Expected O, but got Unknown
		//IL_03a7: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b1: Expected O, but got Unknown
		//IL_03c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_03c8: Expected O, but got Unknown
		//IL_03df: Unknown result type (might be due to invalid IL or missing references)
		//IL_03e5: Expected O, but got Unknown
		//IL_03e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_03fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0409: Expected O, but got Unknown
		//IL_0404: Unknown result type (might be due to invalid IL or missing references)
		//IL_040a: Expected O, but got Unknown
		//IL_041d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0423: Expected O, but got Unknown
		//IL_0423: Unknown result type (might be due to invalid IL or missing references)
		//IL_042d: Expected O, but got Unknown
		Label val = new Label
		{
			Text = Loc.T("title"),
			Font = SystemFonts.Bold((float?)Accessibility.Scaled(13f), (FontDecoration)0),
			TextColor = Color.FromArgb(Accessibility.Palette.Navy),
			VerticalAlignment = (VerticalAlignment)1
		};
		_stepLabel = new Label
		{
			VerticalAlignment = (VerticalAlignment)1,
			Font = SystemFonts.Bold((float?)null, (FontDecoration)0)
		};
		_levelDrop = new DropDown
		{
			ToolTip = Loc.T("level.tip")
		};
		WizardLevel[] array = new WizardLevel[3]
		{
			WizardLevel.Beginner,
			WizardLevel.Standard,
			WizardLevel.Expert
		};
		foreach (WizardLevel l in array)
		{
			((Collection<IListItem>)(object)((ListControl)_levelDrop).Items).Add((IListItem)new ListItem
			{
				Text = WizardLevels.Title(l, Loc.French),
				Key = WizardLevels.Format(l)
			});
		}
		((ListControl)_levelDrop).SelectedKey = WizardLevels.Format(_level);
		((ListControl)_levelDrop).SelectedIndexChanged += delegate
		{
			if (!_loading && !_searchSync)
			{
				_level = WizardLevels.Parse(((ListControl)_levelDrop).SelectedKey);
				ApplyLevel();
				LevelChanged?.Invoke(_level);
			}
		};
		_search = new TextBox
		{
			PlaceholderText = Loc.T("search.placeholder"),
			ToolTip = Loc.T("search.tip")
		};
		((TextControl)_search).TextChanged += delegate
		{
			RunSearch();
		};
		((Control)_search).KeyDown += delegate(object? _, KeyEventArgs e)
		{
			//IL_0001: Unknown result type (might be due to invalid IL or missing references)
			//IL_0008: Invalid comparison between Unknown and I4
			//IL_0023: Unknown result type (might be due to invalid IL or missing references)
			//IL_002a: Invalid comparison between Unknown and I4
			if ((int)e.Key == 72)
			{
				((TextControl)_search).Text = "";
				e.Handled = true;
			}
			else if ((int)e.Key == 62 && ((Control)_results).Visible && ((Collection<IListItem>)(object)((ListControl)_results).Items).Count > 0)
			{
				((ListControl)_results).SelectedIndex = 0;
				((Control)_results).Focus();
				e.Handled = true;
			}
		};
		_searchLink = new Button
		{
			Text = Loc.T("search.link"),
			ToolTip = Loc.T("search.tip")
		};
		_searchLink.Click += delegate
		{
			FocusSearch();
		};
		_allBtn = new Button
		{
			Text = Loc.T("all.settings.list"),
			ToolTip = Loc.T("all.settings.tip")
		};
		_allBtn.Click += delegate
		{
			ShowAllSettings();
		};
		((ListControl)_results).SelectedIndexChanged += delegate
		{
			if (!_searchSync && ((ListControl)_results).SelectedIndex >= 0 && ((ListControl)_results).SelectedIndex < _hits.Count)
			{
				SearchHit hit = _hits[((ListControl)_results).SelectedIndex];
				ClearSearch();
				JumpTarget jumpTarget = WizardUi.FromHit(hit);
				if ((object)jumpTarget != null)
				{
					JumpTo(jumpTarget);
				}
			}
		};
		for (int j = 0; j < 4; j++)
		{
			int idx = j;
			StepInfo stepInfo = WizardModel.Steps[j];
			_chips[j] = new Button
			{
				Text = stepInfo.MnemonicLabel(Loc.French),
				ToolTip = stepInfo.Hint(Loc.French) + "  (" + stepInfo.Shortcut + ")"
			};
			_chips[j].Click += delegate
			{
				if (CanLeave(idx))
				{
					ShowScreen(idx);
				}
			};
		}
		StackLayout val2 = new StackLayout
		{
			Orientation = (Orientation)0,
			Spacing = 4
		};
		Button[] chips = _chips;
		foreach (Button val3 in chips)
		{
			val2.Items.Add((StackLayoutItem)((Control)(object)val3));
		}
		StackLayout val4 = new StackLayout
		{
			Orientation = (Orientation)0,
			Spacing = 4,
			VerticalContentAlignment = (VerticalAlignment)1
		};
		val4.Items.Add(new StackLayoutItem((Control)(object)_search, true));
		val4.Items.Add((StackLayoutItem)((Control)(object)_searchLink));
		TableLayout val5 = new TableLayout();
		val5.Spacing = new Size(8, 4);
		val5.Rows.Add(new TableRow((TableCell[])(object)new TableCell[4]
		{
			new TableCell((Control)(object)val, false),
			new TableCell((Control)(object)_stepLabel, true),
			new TableCell((Control)new Label
			{
				Text = Loc.T("level.label"),
				VerticalAlignment = (VerticalAlignment)1
			}, false),
			new TableCell((Control)(object)_levelDrop, false)
		}));
		val5.Rows.Add(new TableRow((TableCell[])(object)new TableCell[4]
		{
			new TableCell((Control)(object)val2, false),
			new TableCell(FormLayout.Bar((Control)_allBtn), true),
			new TableCell((Control)new Label
			{
				Text = Loc.T("search.label"),
				VerticalAlignment = (VerticalAlignment)1
			}, false),
			new TableCell(FormLayout.Sized((Control)(object)val4, 240), false)
		}));
		return (Control)(object)val5;
	}

	private void ApplyLevel()
	{
		bool searchSync = _searchSync;
		_searchSync = true;
		try
		{
			((ListControl)_levelDrop).SelectedKey = WizardLevels.Format(_level);
		}
		finally
		{
			_searchSync = searchSync;
		}
		bool flag = WizardLevels.ShowsSteps(_level);
		for (int i = 1; i < 4; i++)
		{
			((Control)_chips[i]).Visible = flag;
		}
		((Control)_chips[0]).Visible = flag;
		SearchStyle searchStyle = WizardLevels.SearchFor(_level);
		((Control)_search).Visible = searchStyle != SearchStyle.Link;
		((Control)_searchLink).Visible = searchStyle == SearchStyle.Link;
		((Control)_search).Width = ((searchStyle == SearchStyle.Prominent) ? 420 : 220);
		((Control)_allBtn).Visible = flag;
		if (!flag && _screen > 0)
		{
			ShowScreen(0);
		}
		if (_level == WizardLevel.Expert)
		{
			foreach (KeyValuePair<(StepId, string), Expander> item in _sectionStart)
			{
				item.Value.Expanded = WizardUi.StartsExpanded(item.Key.Item1, item.Key.Item2, _level);
			}
		}
		UpdateFooter();
	}

	private void FocusSearch()
	{
		if (!((Control)_search).Visible)
		{
			((Control)_search).Visible = true;
		}
		((Control)_search).Focus();
	}

	private void ClearSearch()
	{
		_searchSync = true;
		try
		{
			((TextControl)_search).Text = "";
			((Control)_results).Visible = false;
			((Collection<IListItem>)(object)((ListControl)_results).Items).Clear();
			_hits.Clear();
		}
		finally
		{
			_searchSync = false;
		}
	}

	private void RunSearch()
	{
		//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b8: Expected O, but got Unknown
		//IL_015d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0162: Unknown result type (might be due to invalid IL or missing references)
		//IL_0172: Unknown result type (might be due to invalid IL or missing references)
		//IL_0182: Expected O, but got Unknown
		if (_searchSync)
		{
			return;
		}
		string text = (((TextControl)_search).Text ?? "").Trim();
		_searchSync = true;
		try
		{
			((Collection<IListItem>)(object)((ListControl)_results).Items).Clear();
			_hits.Clear();
			if (text.Length == 0)
			{
				((Control)_results).Visible = false;
				return;
			}
			foreach (SearchHit item in SettingsSearch.Search(text, 12, Loc.French))
			{
				(StepInfo, StepSection)? tuple = WizardModel.Placement(item.Path);
				if (tuple.HasValue)
				{
					_hits.Add(item);
					ListItemCollection items = ((ListControl)_results).Items;
					ListItem val = new ListItem();
					val.Text = item.Entry.Label() + "   -   " + tuple.Value.Item1.Title(Loc.French) + " > " + tuple.Value.Item2.Title(Loc.French);
					val.Key = item.Path;
					((Collection<IListItem>)(object)items).Add((IListItem)(object)val);
				}
			}
			if (_hits.Count == 0)
			{
				((Collection<IListItem>)(object)((ListControl)_results).Items).Add((IListItem)new ListItem
				{
					Text = Loc.T("search.none"),
					Key = ""
				});
			}
			((Control)_results).Visible = true;
		}
		finally
		{
			_searchSync = false;
		}
	}

	private Control BuildFooter()
	{
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		//IL_0162: Unknown result type (might be due to invalid IL or missing references)
		//IL_0168: Expected O, but got Unknown
		//IL_016b: Unknown result type (might be due to invalid IL or missing references)
		//IL_018a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0190: Expected O, but got Unknown
		//IL_0199: Unknown result type (might be due to invalid IL or missing references)
		//IL_019f: Expected O, but got Unknown
		//IL_01a8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ae: Expected O, but got Unknown
		//IL_01b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b8: Expected O, but got Unknown
		//IL_01c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c7: Expected O, but got Unknown
		//IL_01d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d6: Expected O, but got Unknown
		//IL_01df: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e5: Expected O, but got Unknown
		//IL_01e5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ef: Expected O, but got Unknown
		((TextControl)_buildBtn).Text = Loc.T("build");
		((Control)_buildBtn).BackgroundColor = Color.FromArgb(Accessibility.Palette.PrimaryButton);
		((TextControl)_buildBtn).TextColor = Color.FromArgb(Accessibility.Palette.PrimaryText);
		((CommonControl)_buildBtn).Font = SystemFonts.Bold((float?)null, (FontDecoration)0);
		_buildBtn.Click += delegate
		{
			BuildNow();
		};
		((TextControl)_previewBtn).Text = Loc.T("preview");
		((Control)_previewBtn).ToolTip = Loc.T("preview.tip");
		_previewBtn.Click += delegate
		{
			Finish(WizardAction.Preview);
		};
		((TextControl)_exitBtn).Text = Loc.T("exit");
		_exitBtn.Click += delegate
		{
			Exit();
		};
		((TextControl)_helpBtn).Text = Loc.T("help");
		_helpBtn.Click += delegate
		{
			ShowHelp?.Invoke(HelpTopics[Math.Max(0, _screen)]);
		};
		((TextControl)_backBtn).Text = Loc.T("back");
		_backBtn.Click += delegate
		{
			Step(-1);
		};
		((TextControl)_nextBtn).Text = Loc.T("next");
		_nextBtn.Click += delegate
		{
			Step(1);
		};
		TableLayout val = new TableLayout();
		val.Spacing = new Size(6, 0);
		val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[7]
		{
			new TableCell((Control)(object)_backBtn, false),
			new TableCell((Control)(object)_nextBtn, false),
			new TableCell((Control)(object)_helpBtn, false),
			new TableCell((Control)null, true),
			new TableCell((Control)(object)_previewBtn, false),
			new TableCell((Control)(object)_buildBtn, false),
			new TableCell((Control)(object)_exitBtn, false)
		}));
		_footer = (Control?)(object)val;
		return _footer;
	}

	private void UpdateFooter()
	{
		int num = Math.Max(0, _screen);
		WizardNav.State state = WizardNav.For(num, 4, 3);
		bool flag = WizardLevels.ShowsSteps(_level);
		((Control)_backBtn).Visible = flag && num > 0;
		((Control)_backBtn).Enabled = state.BackEnabled;
		((Control)_nextBtn).Visible = flag && state.NextVisible;
		((Control)_nextBtn).Enabled = state.NextEnabled;
		Button buildBtn = _buildBtn;
		bool visible = (((Control)_previewBtn).Visible = state.BuildVisible || num == 0);
		((Control)buildBtn).Visible = visible;
		UpdateBuildState();
	}

	private void ShowScreen(int i)
	{
		i = Math.Max(0, Math.Min(3, i));
		if (i != 3 || _loading || _screen < 0 || Collect())
		{
			_screen = i;
			_host.Content = _screens[i];
			((TextControl)_stepLabel).Text = ((i == 0) ? WizardModel.Quick.Title(Loc.French) : Loc.F("step.of", i, 3, WizardModel.Steps[i].Title(Loc.French)));
			for (int j = 0; j < 4; j++)
			{
				((CommonControl)_chips[j]).Font = ((j == i) ? SystemFonts.Bold((float?)null, (FontDecoration)0) : SystemFonts.Default((float?)null, (FontDecoration)0));
			}
			UpdateFooter();
			if (i == 3)
			{
				RefreshBuildPage();
			}
			if (i == 0)
			{
				RefreshQuick();
			}
		}
	}

	private bool CanLeave(int to)
	{
		return true;
	}

	private void Step(int delta)
	{
		int num = WizardNav.Move(_screen, delta, 4);
		if (num != _screen)
		{
			ShowScreen(num);
		}
	}

	private void Exit()
	{
		//IL_0094: Unknown result type (might be due to invalid IL or missing references)
		//IL_009a: Invalid comparison between Unknown and I4
		bool flag = false;
		try
		{
			if (_startJson != null && Collect())
			{
				flag = _r.Job.ToJson() != _startJson;
			}
		}
		catch (Exception ex) when (((ex is TerraException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			((TextControl)_status).Text = ex.Message;
		}
		Job job = _r.Job;
		if (flag)
		{
			if ((int)MessageBox.Show((Control)(object)this, Loc.T("exit.discard"), Loc.T("exit.discard.title"), (MessageBoxButtons)2, (MessageBoxType)3, (MessageBoxDefaultButton)0) != 3)
			{
				return;
			}
			job = Job.FromJson(_startJson);
		}
		_closed = true;
		_debounce.Stop();
		CancelLivePreview?.Invoke();
		base.Close(new WizardResult
		{
			Action = WizardAction.Close,
			Job = job,
			Audit = _r.Audit
		});
	}

	private void OnKey(object? s, KeyEventArgs e)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0008: Invalid comparison between Unknown and I4
		//IL_003f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Invalid comparison between Unknown and I4
		//IL_0056: Unknown result type (might be due to invalid IL or missing references)
		//IL_005d: Invalid comparison between Unknown and I4
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Invalid comparison between Unknown and I4
		//IL_0060: Unknown result type (might be due to invalid IL or missing references)
		//IL_0067: Invalid comparison between Unknown and I4
		//IL_0086: Unknown result type (might be due to invalid IL or missing references)
		//IL_008b: Unknown result type (might be due to invalid IL or missing references)
		//IL_008c: Unknown result type (might be due to invalid IL or missing references)
		//IL_008f: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a5: Expected I4, but got Unknown
		if ((int)e.Key == (int)Keys.Escape && (_ingestBusy || _statusPending > 0 || AuditRunning))
		{
			// Esc stops the reading and the checking at once (FixZ)
			CancelBackground();
			e.Handled = true;
			return;
		}
		if ((int)e.Key == 27)
		{
			ShowHelp?.Invoke(HelpTopics[Math.Max(0, _screen)]);
			e.Handled = true;
		}
		else
		{
			if (!e.Alt)
			{
				return;
			}
			if ((int)e.Key == 6)
			{
				FocusSearch();
				e.Handled = true;
				return;
			}
			if ((int)e.Key == 63 || (int)e.Key == 64)
			{
				Step(((int)e.Key != 63) ? 1 : (-1));
				e.Handled = true;
				return;
			}
			Keys key = e.Key;
			int num = ((int)key - 39) switch
			{
				0 => 0, 
				1 => 1, 
				2 => 2, 
				3 => 3, 
				_ => -1, 
			};
			if (num >= 0)
			{
				if (num > 0 && _level == WizardLevel.Beginner)
				{
					_level = WizardLevel.Standard;
					ApplyLevel();
					LevelChanged?.Invoke(_level);
				}
				ShowScreen(num);
				e.Handled = true;
			}
		}
	}

	private static void ApplyScale(Control root)
	{
		if (!(Math.Abs(Accessibility.FontScale - 1.0) < 1E-06))
		{
			Visit(root);
		}
		static Font Of(Font? old)
		{
			if (old == null || !old.Bold)
			{
				return SystemFonts.Default((float?)Accessibility.Scaled(9f), (FontDecoration)0);
			}
			return SystemFonts.Bold((float?)Accessibility.Scaled(9f), (FontDecoration)0);
		}
		static void Visit(Control c)
		{
			Label val = (Label)(object)((c is Label) ? c : null);
			if (val == null)
			{
				Button val2 = (Button)(object)((c is Button) ? c : null);
				if (val2 == null)
				{
					CheckBox val3 = (CheckBox)(object)((c is CheckBox) ? c : null);
					if (val3 == null)
					{
						TextBox val4 = (TextBox)(object)((c is TextBox) ? c : null);
						if (val4 == null)
						{
							DropDown val5 = (DropDown)(object)((c is DropDown) ? c : null);
							if (val5 == null)
							{
								TextArea val6 = (TextArea)(object)((c is TextArea) ? c : null);
								if (val6 == null)
								{
									ListBox val7 = (ListBox)(object)((c is ListBox) ? c : null);
									if (val7 != null)
									{
										((CommonControl)val7).Font = Of(((CommonControl)val7).Font);
									}
								}
								else
								{
									((CommonControl)val6).Font = Of(((CommonControl)val6).Font);
								}
							}
							else
							{
								((CommonControl)val5).Font = Of(((CommonControl)val5).Font);
							}
						}
						else
						{
							((CommonControl)val4).Font = Of(((CommonControl)val4).Font);
						}
					}
					else
					{
						((CommonControl)val3).Font = Of(((CommonControl)val3).Font);
					}
				}
				else
				{
					((CommonControl)val2).Font = Of(((CommonControl)val2).Font);
				}
			}
			else
			{
				((CommonControl)val).Font = Of(((CommonControl)val).Font);
			}
			Expander val8 = (Expander)(object)((c is Expander) ? c : null);
			if (val8 != null && val8.Header != null)
			{
				Visit(val8.Header);
			}
			Container val9 = (Container)(object)((c is Container) ? c : null);
			if (val9 != null)
			{
				foreach (Control child in val9.Children)
				{
					Visit(child);
				}
			}
		}
	}

	private static bool IsDark()
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		Color windowBackground = SystemColors.WindowBackground;
		return 0.2126 * (double)windowBackground.R + 0.7152 * (double)windowBackground.G + 0.0722 * (double)windowBackground.B < 0.45;
	}

	private void Changed()
	{
		if (!_loading && !_closed)
		{
			_debounce.Stop();
			_debounce.Start();
			UpdateBuildState();
		}
	}

	public void RefreshEstimateNow()
	{
		if (!_closed)
		{
			RefreshEstimate(force: true);
			RefreshQuick(force: true);
		}
	}

	private void StartWork<T>(AsyncOperation<T> op, string key, Func<AsyncTicket, T> work, Action<T> done, Action<string>? failed = null)
	{
		Func<AsyncTicket, T> work2 = work;
		AsyncOperation<T> op2 = op;
		Action<string> failed2 = failed;
		Action<T> done2 = done;
		AsyncTicket t = op2.Begin(key);
		Task.Run(delegate
		{
			T result;
			try
			{
				result = work2(t);
			}
			catch (OperationCanceledException)
			{
				return;
			}
			catch (Exception ex2) when (!(ex2 is OperationCanceledException))
			{
				string i = ((ex2 is TerraException ex3) ? ex3.Msg.ToString() : PlainReason.Of(ex2));
				Application.Instance.AsyncInvoke((Action)delegate
				{
					if (!_closed && op2.Fail(t, i))
					{
						failed2?.Invoke(i);
					}
				});
				return;
			}
			Application.Instance.AsyncInvoke((Action)delegate
			{
				if (!_closed && op2.Complete(t, result))
				{
					done2(result);
				}
			});
		});
	}

	private void RefreshEstimate(bool force = false)
	{
		if (EstimateFor == null || _closed || !Collect())
		{
			return;
		}
		Job snap = Job.FromJson(_r.Job.ToJson());
		Func<Job, string> hook = EstimateFor;
		string text2 = AsyncKeys.ForJob(snap);
		if (force || (!_estOp.IsFresh(text2) && (!_estOp.IsRunning || !(_estOp.Key == text2))))
		{
			((TextControl)_est).Text = Loc.T("est.calculating");
			StartWork(_estOp, text2, (AsyncTicket t) => hook(snap), delegate(string text)
			{
				((TextControl)_est).Text = text;
			}, delegate(string msg)
			{
				((TextControl)_est).Text = msg;
			});
		}
	}

	private void Reg(string id, Control c)
	{
		_focus[id] = c;
		_chains[id] = _chain.ToArray();
	}

	private static Label Header(string key)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Unknown result type (might be due to invalid IL or missing references)
		//IL_002c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Expected O, but got Unknown
		return new Label
		{
			Text = Loc.T(key),
			Font = SystemFonts.Bold((float?)null, (FontDecoration)0),
			TextColor = Color.FromArgb(Accessibility.Palette.Navy)
		};
	}

	private static Label Hint(string key)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Expected O, but got Unknown
		return new Label
		{
			Text = Loc.T(key),
			Wrap = (WrapMode)1,
			TextColor = Color.FromArgb(Accessibility.Palette.HintText)
		};
	}

	private Button HelpButton(string topic)
	{
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		//IL_004f: Expected O, but got Unknown
		string topic2 = topic;
		Button val = new Button
		{
			Text = "?",
			ToolTip = Loc.T("help.topic.tip"),
			Width = 28
		};
		val.Click += delegate
		{
			ShowHelp?.Invoke(topic2);
		};
		return val;
	}

	private Expander Exp(string title, bool expanded, Func<Control> build, out Label head, bool bold = true)
	{
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_0059: Expected O, but got Unknown
		//IL_0059: Unknown result type (might be due to invalid IL or missing references)
		//IL_005e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0067: Unknown result type (might be due to invalid IL or missing references)
		//IL_006f: Expected O, but got Unknown
		head = new Label
		{
			Text = title,
			Font = (bold ? SystemFonts.Bold((float?)null, (FontDecoration)0) : SystemFonts.Default((float?)null, (FontDecoration)0)),
			TextColor = (bold ? Color.FromArgb(Accessibility.Palette.Navy) : Color.FromArgb(Accessibility.Palette.HintText))
		};
		Expander val = new Expander
		{
			Header = (Control)(object)head,
			Expanded = expanded
		};
		_chain.Add(val);
		try
		{
			((Panel)val).Content = build();
			return val;
		}
		finally
		{
			_chain.RemoveAt(_chain.Count - 1);
		}
	}

	private Expander Exp(string title, bool expanded, Func<Control> build, bool bold = true)
	{
		Label head;
		return Exp(title, expanded, build, out head, bold);
	}

	private void MakeRows()
	{
		foreach (SettingEntry item in SettingsCatalog.All)
		{
			SettingRow settingRow = ((item.Path == "Style.Ramp") ? new RampRow(item)
			{
				EditRamp = (string? json) => EditRamp?.Invoke(json, DataHeightRange()),
				ExitRequested = delegate
				{
					Exit();
				}
			} : ((item.Path == "Place.Crs") ? new CrsRow(item)
			{
				Suggest = () => Terra.City.CityCrsSuggestions.For(_r.Job.Place.Crs, _r.Job.Place.Position, 0.0, 0.0)
			} : new SettingRow(item)));
			settingRow.Changed = Changed;
			_rows[item.Path] = settingRow;
		}
	}

	private Control SettingsOfSection(StepSection sec, Func<SettingRow, bool>? include = null)
	{
		Func<SettingRow, bool> include2 = include;
		if (include2 == null)
		{
			include2 = (SettingRow _) => true;
		}
		List<Control> list = new List<Control>();
		List<SettingRow> list2 = sec.Common.Select((SettingEntry e) => _rows[e.Path]).Where(include2).ToList();
		if (list2.Count > 0)
		{
			list.Add((Control)(object)SettingRow.Form(list2));
			foreach (SettingRow item in list2)
			{
				Reg(item.Entry.Path, item.Editor);
			}
		}
		List<(MoreGroup g, List<SettingRow> rows)> groups = (from g in WizardUi.MoreGroups(sec)
			select (g: g, rows: g.Entries.Select((SettingEntry e) => _rows[e.Path]).Where(include2).ToList()) into x
			where x.rows.Count > 0
			select x).ToList();
		if (groups.Count > 0)
		{
			int num = groups.Sum(((MoreGroup g, List<SettingRow> rows) x) => x.rows.Count);
			list.Add((Control)(object)Exp(Loc.T("more.options") + " (" + num + ")", expanded: false, delegate
			{
				List<Control> list3 = new List<Control>();
				foreach (var item2 in groups)
				{
					var (moreGroup, rows) = item2;
					if (moreGroup.Id.Length == 0)
					{
						list3.Add((Control)(object)SettingRow.Form(rows));
						foreach (SettingRow item3 in rows)
						{
							Reg(item3.Entry.Path, item3.Editor);
						}
					}
					else
					{
						list3.Add((Control)(object)Exp(moreGroup.Title(Loc.French) + " (" + rows.Count + ")", expanded: false, delegate
						{
							foreach (SettingRow item4 in rows)
							{
								Reg(item4.Entry.Path, item4.Editor);
							}
							return (Control)(object)FormLayout.Column((Control)SettingRow.Form(rows));
						}, bold: false));
					}
				}
				return (Control)(object)FormLayout.Column(list3.ToArray());
			}, bold: false));
		}
		return (Control)(object)FormLayout.Column(list.ToArray());
	}

	private void JumpTo(JumpTarget t)
	{
		if (_level == WizardLevel.Beginner)
		{
			_level = WizardLevel.Standard;
			ApplyLevel();
			LevelChanged?.Invoke(_level);
		}
		ShowScreen((int)t.Step);
		if (_sectionStart.TryGetValue((t.Step, t.Section), out Expander value))
		{
			value.Expanded = true;
		}
		if (_chains.TryGetValue(t.ControlId, out Expander[] value2))
		{
			Expander[] array = value2;
			for (int i = 0; i < array.Length; i++)
			{
				array[i].Expanded = true;
			}
		}
		if (!_focus.TryGetValue(t.ControlId, out Control ctl))
		{
			return;
		}
		Scrollable scroll = _scrolls[(int)t.Step];
		Application.Instance.AsyncInvoke((Action)delegate
		{
			Application.Instance.AsyncInvoke((Action)delegate
			{
				ScrollAndFocus(scroll, ctl);
			});
		});
	}

	private static void ScrollAndFocus(Scrollable? sc, Control c)
	{
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			if (((sc != null) ? ((Panel)sc).Content : null) != null && c.Loaded)
			{
				PointF val = c.PointToScreen(PointF.Empty);
				float y = val.Y;
				val = ((Panel)sc).Content.PointToScreen(PointF.Empty);
				double num = y - val.Y;
				sc.ScrollPosition = new Point(0, Math.Max(0, (int)num - 48));
			}
			c.Focus();
		}
		catch (Exception ex) when (((ex is InvalidOperationException || ex is NotSupportedException || ex is NullReferenceException) ? 1 : 0) != 0)
		{
			c.Focus();
		}
	}

	private readonly List<FindDataBlock> _findBlocks = new List<FindDataBlock>();

	/// <summary>The stored Online data switch, read and written by the plug-in (the wizard has no settings of its own).</summary>
	public Func<bool>? OnlineDataGet { get; set; }

	public Action<bool>? OnlineDataSet { get; set; }

	/// <summary>The stored "Fetch site data automatically" setting (off until the person agrees), read and written by the plug-in.</summary>
	public Func<bool>? AutoFetchGet { get; set; }

	public Action<bool>? AutoFetchSet { get; set; }

	private FindDataBlock MakeFindDataBlock()
	{
		FindDataBlock block = new FindDataBlock(() => OnlineDataGet?.Invoke() ?? false, delegate(bool on)
		{
			OnlineDataSet?.Invoke(on);
			RefreshFindData();
		}, delegate
		{
			Finish(WizardAction.FindData);
		}, delegate
		{
			Finish(WizardAction.Download);
		}, AutoFetchGet == null ? null : (() => AutoFetchGet() ), AutoFetchSet == null ? null : (Action<bool>)(on => AutoFetchSet(on)));
		_findBlocks.Add(block);
		return block;
	}

	/// <summary>Redraws the data cards' "find data" blocks for the job and the files now (QC-4 M-4).</summary>
	private void RefreshFindData()
	{
		bool hasData = ((Collection<IListItem>)(object)((ListControl)_files).Items).Count > 0 || ((Collection<IListItem>)(object)((ListControl)_photos).Items).Count > 0;
		foreach (FindDataBlock block in _findBlocks)
		{
			block.Update(_r.Job, hasData);
		}
	}

	/// <summary>The name of an area shape in the language of the wizard (Rectangle, Circle, Polygon).</summary>
	private static string ShapeWord(AoiShape shape)
	{
		string key = shape.ToString().ToLowerInvariant();
		string word = Loc.T(key == "rectangle" ? "rect" : key);
		return word == key || word == "rect" ? shape.ToString() : word;
	}

	private void ShowAllSettings()
	{
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_004a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_005c: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Expected O, but got Unknown
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0070: Unknown result type (might be due to invalid IL or missing references)
		//IL_0081: Expected O, but got Unknown
		//IL_0099: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a0: Expected O, but got Unknown
		//IL_00a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c5: Expected O, but got Unknown
		//IL_00c5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ca: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d6: Expected O, but got Unknown
		//IL_00e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ed: Expected O, but got Unknown
		//IL_00ed: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f7: Expected O, but got Unknown
		//IL_010d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0112: Unknown result type (might be due to invalid IL or missing references)
		//IL_0149: Unknown result type (might be due to invalid IL or missing references)
		if (Collect())
		{
			SettingsDialog settingsDialog = new SettingsDialog(_r.Job, this, withMore: false);
			SettingsPanel settingsPanel = settingsDialog.Panel;
			string leftBy = settingsDialog.ShowModal((Control)(object)this);
			if (!settingsPanel.Apply(out var changed))
			{
				((TextControl)_status).Text = settingsPanel.Error;
			}
			else if (changed)
			{
				LoadAll(_r.Job);
				Changed();
			}
			if (DialogNav.EndsTool(leftBy))
			{
				// Exit in the list of settings leaves the wizard too (with the usual question when something changed)
				Exit();
			}
		}
	}

	private void LoadFrom(Job j)
	{
		bool loading = _loading;
		_loading = true;
		try
		{
			foreach (KeyValuePair<string, NamedChoice> named in CrsNaming.Read(j))
			{
				_naming[named.Key] = named.Value;
			}
			foreach (JobSource source in j.Sources)
			{
				AddFile(source.Path);
				if (source.Origin.Length > 0)
				{
					_origins[source.Path] = source.Origin;
				}
			}
			foreach (JobImage im in j.Images)
			{
				if (!((IEnumerable<IListItem>)((ListControl)_photos).Items).Any((IListItem i) => i.Text == im.Path))
				{
					((ListControl)_photos).Items.Add(im.Path);
				}
				if (im.Origin.Length > 0)
				{
					_origins[im.Path] = im.Origin;
				}
				_photoBounds[im.Path] = im.Bounds;
				_photoFit[im.Path] = im.FitToArea;
			}
			LoadAll(j);
		}
		finally
		{
			_loading = loading;
		}
		CheckStatuses((from x in j.Sources
			select x.Path into x
			where !_fileStatus.ContainsKey(x)
			select x).Distinct().ToList());
		FillSaved();
		FillRecents();
	}

	private void LoadAll(Job j)
	{
		bool loading = _loading;
		_loading = true;
		try
		{
			foreach (SettingRow value in _rows.Values)
			{
				value.Load(j);
			}
			LoadAreaControls(j);
		}
		finally
		{
			_loading = loading;
		}
	}

	private (double, double)? DataHeightRange()
	{
		List<TileStats> list = _r.Audit?.Tiles.Where((TileInfo t) => t.LoadError == null && t.Stats != null).Select((TileInfo t) => t.Stats).ToList();
		if (list == null || list.Count <= 0)
		{
			return null;
		}
		return (((IEnumerable<TileStats>)list).Min((Func<TileStats, double>)((TileStats x) => x.Min)), ((IEnumerable<TileStats>)list).Max((Func<TileStats, double>)((TileStats x) => x.Max)));
	}

	private static string F(double v)
	{
		return v.ToString("R", CultureInfo.InvariantCulture);
	}

	private static double P(TextBox t, double d)
	{
		if (!double.TryParse((((TextControl)t).Text ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) || !Compat.IsFinite(result))
		{
			return d;
		}
		return result;
	}

	public bool Collect()
	{
		Job job = _r.Job;
		CollectData(job);
		CollectArea(job);
		foreach (SettingRow value in _rows.Values)
		{
			if (!value.TryApply(job, out string err))
			{
				((TextControl)_status).Text = value.Entry.Label() + ": " + err;
				return false;
			}
		}
		if (job.Tin.Redetails.Count > 0 && job.Surface.Mode == SurfaceMode.ExactGrid)
		{
			job.Surface.Mode = SurfaceMode.AdaptiveTin;
			if (job.Surface.MaxError <= 0.0)
			{
				job.Surface.MaxError = 0.05;
			}
			((TextControl)_status).Text = Loc.T("redetail.modeswitch");
		}
		if (job.Tin.Lod.Enabled && job.Tin.Lod.Levels.Count == 0)
		{
			job.Tin.Lod = new LodOptions
			{
				Enabled = true
			};
		}
		try
		{
			JobValidator.Check(job);
		}
		catch (TerraException ex)
		{
			((TextControl)_status).Text = ex.Msg.ToString();
			return false;
		}
		bool loading = _loading;
		_loading = true;
		try
		{
			foreach (SettingRow value2 in _rows.Values)
			{
				value2.Load(job);
			}
		}
		finally
		{
			_loading = loading;
		}
		return true;
	}

	public static string Summarize(Job j)
	{
		return System.FormattableString.Invariant($"{Loc.T("sum.sources")}: {j.Sources.Count} / {j.Images.Count} ({j.Texture.Mode})\n{Loc.T("sum.area")}: {j.Aoi?.Shape} ({j.Aoi?.XMin:F1}, {j.Aoi?.YMin:F1}) - ({j.Aoi?.XMax:F1}, {j.Aoi?.YMax:F1}){(string.IsNullOrWhiteSpace(j.Place.Crs) ? "" : " " + j.Place.Crs.Trim())}; {Loc.T("buffer")} {j.DataOps.BufferMeters:0.###}\n{Loc.T("sum.surface")}: {j.Surface.Mode}, {j.Surface.Diagonal}, e = {j.Surface.MaxError} m ({j.Tin.ErrorMode}), {j.Surface.Nodata}, {j.Surface.FaceBudget:N0}\n{Loc.T("sum.solid")}: {(j.Solid.Enabled ? j.Solid.Base.ToString() : "-")}; {Loc.T("exag")} {j.Origin.Exaggeration}\n{Loc.T("sum.style")}: {(string.IsNullOrEmpty(j.Style.CustomRampJson) ? j.Style.Ramp : "custom")}, {j.ColorMode}, {Loc.T("contour")} {j.Style.ContourInterval} m\n{Loc.T("sum.warnings")}: {(j.AcknowledgeAllWarnings ? Loc.T("sum.ack") : Loc.T("sum.mustack"))}");
	}

	private void Finish(WizardAction a)
	{
		if (!Collect())
		{
			if (a == WizardAction.Build || a == WizardAction.Preview)
			{
				ShowScreen(3);
			}
			return;
		}
		_closed = true;
		_debounce.Stop();
		CancelLivePreview?.Invoke();
		base.Close(new WizardResult
		{
			Action = a,
			Job = _r.Job,
			Audit = _r.Audit,
			Detail = _pickDetail
		});
	}

	protected override void OnClosed(EventArgs e)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			Rectangle restoreBounds = ((Window)this).RestoreBounds;
			PlacementChanged?.Invoke(WindowPlacement.Format(restoreBounds.X, restoreBounds.Y, restoreBounds.Width, restoreBounds.Height));
		}
		catch (Exception ex) when (((ex is InvalidOperationException || ex is NotSupportedException) ? 1 : 0) != 0)
		{
			((TextControl)_status).Text = ex.Message;
		}
		_closed = true;
		CancelIngest();
		try
		{
			_statusCts?.Cancel();
		}
		catch (ObjectDisposedException)
		{
			_closed = true;
		}
		_debounce.Stop();
		((Widget)_debounce).Dispose();
		base.OnClosed(e);
	}

	public void SetProgress(string stage, double fraction)
	{
		string stage2 = stage;
		Application.Instance.Invoke((Action)delegate
		{
			_progress.Value = (int)(fraction * 100.0);
			((TextControl)_status).Text = $"{stage2} {(int)(fraction * 100.0)}%";
		});
	}

	private static string AreaChoiceText(AreaChoice c)
	{
		return Loc.T("area.mode." + c.ToString().ToLowerInvariant());
	}

	private void ConfigureMap(TileMapView m)
	{
		//IL_0078: Unknown result type (might be due to invalid IL or missing references)
		m.AoiChanged = delegate(Aoi a)
		{
			SetAoi(a);
			SetAreaMode(AreaChoice.Draw);
		};
		m.Inspect = delegate(string s)
		{
			((TextControl)_status).Text = s;
		};
		m.TileSelected = delegate
		{
		};
		m.ZoneDrawn = OnShapeDrawn;
		m.LineDrawn = OnLineDrawn;
		((Panel)m).MinimumSize = new Size(360, 240);
	}

	private Control BuildAreaBlock()
	{
		//IL_002a: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Expected O, but got Unknown
		//IL_00d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f8: Expected O, but got Unknown
		//IL_010a: Unknown result type (might be due to invalid IL or missing references)
		//IL_010f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0120: Expected O, but got Unknown
		//IL_0132: Unknown result type (might be due to invalid IL or missing references)
		//IL_0137: Unknown result type (might be due to invalid IL or missing references)
		//IL_0148: Expected O, but got Unknown
		//IL_015a: Unknown result type (might be due to invalid IL or missing references)
		//IL_015f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0170: Expected O, but got Unknown
		//IL_0193: Unknown result type (might be due to invalid IL or missing references)
		//IL_019a: Expected O, but got Unknown
		//IL_019e: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bc: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cc: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d9: Expected O, but got Unknown
		//IL_01d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01da: Expected O, but got Unknown
		//IL_01e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e9: Expected O, but got Unknown
		//IL_01f2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f8: Expected O, but got Unknown
		//IL_01fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0202: Expected O, but got Unknown
		//IL_0202: Unknown result type (might be due to invalid IL or missing references)
		//IL_020c: Expected O, but got Unknown
		ConfigureMap(_map);
		AreaChoice[] areaChoices = AreaChoices;
		for (int i = 0; i < areaChoices.Length; i++)
		{
			AreaChoice c = areaChoices[i];
			((Collection<IListItem>)(object)((ListControl)_areaMode).Items).Add((IListItem)new ListItem
			{
				Text = AreaChoiceText(c),
				Key = c.ToString()
			});
		}
		((ListControl)_areaMode).SelectedIndex = 0;
		((Control)_areaMode).ToolTip = Loc.T("area.mode.tip");
		((ListControl)_areaMode).SelectedIndexChanged += delegate
		{
			if (!_modeSync && !_loading)
			{
				OnAreaMode((AreaChoice)Math.Max(0, ((ListControl)_areaMode).SelectedIndex));
			}
		};
		((Control)_savedAois).ToolTip = Loc.T("area.saved.tip");
		((Control)_savedAois).Enabled = false;
		((ListControl)_savedAois).SelectedIndexChanged += delegate
		{
			if (!_modeSync && !_loading)
			{
				RecallSaved();
			}
		};
		Button val = new Button
		{
			Text = Loc.T("area.save.button"),
			ToolTip = Loc.T("area.save.tip")
		};
		val.Click += delegate
		{
			SaveAreaWithName();
		};
		Button val2 = new Button
		{
			Text = Loc.T("aoi.delete")
		};
		val2.Click += delegate
		{
			string selectedKey = ((ListControl)_savedAois).SelectedKey;
			if (selectedKey != null && selectedKey.Length > 0)
			{
				AoiLibrary.Remove(_r.Job, selectedKey);
				FillSaved();
			}
		};
		Button val3 = new Button
		{
			Text = Loc.T("area.whole.button")
		};
		val3.Click += delegate
		{
			UseWholeData();
			SetAreaMode(AreaChoice.WholeData);
		};
		Button val4 = new Button
		{
			Text = Loc.T("area.fit")
		};
		val4.Click += delegate
		{
			_map.FitView();
		};
		Control[] obj = new Control[5]
		{
			(Control)_map,
			default(Control),
			default(Control),
			default(Control),
			default(Control)
		};
		TableLayout val5 = new TableLayout();
		val5.Spacing = new Size(6, 0);
		val5.Rows.Add(new TableRow((TableCell[])(object)new TableCell[4]
		{
			new TableCell((Control)new Label
			{
				Text = Loc.T("area.mode.label"),
				VerticalAlignment = (VerticalAlignment)1
			}, false),
			new TableCell((Control)(object)_areaMode, true),
			new TableCell((Control)(object)_savedAois, false),
			new TableCell((Control)(object)val, false)
		}));
		obj[1] = (Control)val5;
		obj[2] = FormLayout.Bar((Control)val3, (Control)val4, (Control)val2);
		obj[3] = (Control)_areaSize;
		obj[4] = (Control)_areaWarn;
		TableLayout result = FormLayout.Column((Control?[])(object)obj);
		Reg("map", (Control)(object)_map);
		Reg("saved-areas", (Control)(object)_savedAois);
		return (Control)(object)result;
	}

	private void SetAreaMode(AreaChoice c)
	{
		bool modeSync = _modeSync;
		_modeSync = true;
		try
		{
			((ListControl)_areaMode).SelectedIndex = Array.IndexOf(AreaChoices, c);
			((Control)_savedAois).Enabled = c == AreaChoice.Saved;
		}
		finally
		{
			_modeSync = modeSync;
		}
	}

	private void OnAreaMode(AreaChoice c)
	{
		((Control)_savedAois).Enabled = c == AreaChoice.Saved;
		foreach (TileMapView map in Maps)
		{
			map.ZoneMode = false;
			map.LineMode = false;
		}
		_drawKind = DrawKind.None;
		switch (c)
		{
		case AreaChoice.WholeData:
			UseWholeData();
			break;
		case AreaChoice.WholeTile:
			UseWholeTile();
			break;
		case AreaChoice.Draw:
			((TextControl)_status).Text = Loc.T("area.draw.hint");
			((Control)_map).Focus();
			break;
		case AreaChoice.Rhino:
			Finish(WizardAction.PickArea);
			break;
		case AreaChoice.File:
			ImportAreaFile();
			break;
		case AreaChoice.Saved:
			FillSaved();
			if (((Collection<IListItem>)(object)((ListControl)_savedAois).Items).Count == 0)
			{
				((TextControl)_status).Text = Loc.T("area.saved.none");
			}
			else
			{
				RecallSaved();
			}
			break;
		}
	}

	private void UseWholeData()
	{
		Aoi aoi = AreaFit.DefaultArea(_tiles);
		if (aoi == null)
		{
			((TextControl)_status).Text = Loc.T("area.nodata");
			return;
		}
		SetAoi(aoi);
		((TextControl)_status).Text = Loc.T("area.whole.done");
	}

	private void UseWholeTile()
	{
		TileInfo tileInfo = _map.SelectedTile ?? _mapQuick.SelectedTile;
		if (tileInfo == null)
		{
			((TextControl)_status).Text = Loc.T("area.tile.hint");
			return;
		}
		Aoi aoi = AreaFit.DefaultArea(_tiles, tileInfo);
		if (aoi != null)
		{
			SetAoi(aoi);
		}
	}

	private void ImportAreaFile()
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Expected O, but got Unknown
		//IL_003f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0049: Expected O, but got Unknown
		//IL_004b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Invalid comparison between Unknown and I4
		OpenFileDialog val = new OpenFileDialog
		{
			Title = Loc.T("area.file")
		};
		((FileDialog)val).Filters.Add(new FileFilter("Shapefile / GeoJSON", new string[3] { ".shp", ".geojson", ".json" }));
		if ((int)((CommonDialog)val).ShowDialog((Window)(object)this) != 1)
		{
			return;
		}
		try
		{
			AoiImportResult aoiImportResult = AoiImport.Load(((FileDialog)val).FileName);
			if (aoiImportResult.Aois.Count == 0)
			{
				((TextControl)_status).Text = Loc.T("area.file.none");
				return;
			}
			SetAoi(aoiImportResult.Aois[0]);
			((TextControl)_status).Text = string.Join(" ", aoiImportResult.Messages.Select((Msg m) => m.ToString()));
		}
		catch (TerraException ex)
		{
			((TextControl)_status).Text = ex.Msg.ToString();
		}
	}

	private void RecallSaved()
	{
		string selectedKey = ((ListControl)_savedAois).SelectedKey;
		if (selectedKey != null && selectedKey.Length > 0)
		{
			try
			{
				SetAoi(AoiLibrary.Recall(_r.Job, selectedKey));
			}
			catch (TerraException ex)
			{
				((TextControl)_status).Text = ex.Msg.ToString();
			}
		}
	}

	private void SaveAreaWithName()
	{
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		//IL_007f: Expected O, but got Unknown
		//IL_0098: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ae: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c4: Expected O, but got Unknown
		//IL_00c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00da: Expected O, but got Unknown
		//IL_0124: Unknown result type (might be due to invalid IL or missing references)
		//IL_0129: Unknown result type (might be due to invalid IL or missing references)
		//IL_013a: Expected O, but got Unknown
		if (!Collect() || _r.Job.Aoi == null)
		{
			((TextControl)_status).Text = Loc.T("area.tile.hint");
			return;
		}
		TextBox val = new TextBox
		{
			Text = ((_r.Job.Aoi.Name == "AOI") ? "" : _r.Job.Aoi.Name)
		};
		Dialog<bool> obj = new Dialog<bool>();
		((Window)obj).Title = Loc.T("area.save.button");
		((Panel)obj).Padding = (Padding)(10);
		((Window)obj).Resizable = false;
		Dialog<bool> dlg = obj;
		Button val2 = new Button
		{
			Text = Loc.T("area.save.ok")
		};
		Button val3 = new Button
		{
			Text = Loc.T("cancel")
		};
		val2.Click += delegate
		{
			dlg.Close(true);
		};
		val3.Click += delegate
		{
			dlg.Close(false);
		};
		((Dialog)dlg).DefaultButton = val2;
		((Dialog)dlg).AbortButton = val3;
		((Panel)dlg).Content = (Control)(object)FormLayout.Column((Control)new Label
		{
			Text = Loc.T("area.save.name")
		}, (Control)val, FormLayout.Bar((Control)val2, (Control)val3));
		if (!dlg.ShowModal((Control)(object)this) || string.IsNullOrWhiteSpace(((TextControl)val).Text))
		{
			return;
		}
		try
		{
			AoiLibrary.SaveCurrent(_r.Job, ((TextControl)val).Text.Trim(), "", replace: true);
			FillSaved();
			((TextControl)_status).Text = Loc.F("area.saved.as", ((TextControl)val).Text.Trim());
		}
		catch (TerraException ex)
		{
			((TextControl)_status).Text = ex.Msg.ToString();
		}
	}

	private void FillSaved()
	{
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_003f: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Unknown result type (might be due to invalid IL or missing references)
		//IL_005c: Expected O, but got Unknown
		((Collection<IListItem>)(object)((ListControl)_savedAois).Items).Clear();
		foreach (NamedAoi item in AoiLibrary.List(_r.Job))
		{
			((Collection<IListItem>)(object)((ListControl)_savedAois).Items).Add((IListItem)new ListItem
			{
				Text = item.Name,
				Key = item.Name
			});
		}
		if (((Collection<IListItem>)(object)((ListControl)_savedAois).Items).Count > 0)
		{
			((ListControl)_savedAois).SelectedIndex = 0;
		}
	}

	private static void FillChoices(DropDown d, params string[] keys)
	{
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Expected O, but got Unknown
		foreach (string key in keys)
		{
			((Collection<IListItem>)(object)((ListControl)d).Items).Add((IListItem)new ListItem
			{
				Text = Loc.T(key),
				Key = key
			});
		}
		((ListControl)d).SelectedIndex = 0;
	}

	private static void FillDetail(DropDown d)
	{
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Expected O, but got Unknown
		DetailChoice[] array = new DetailChoice[3]
		{
			DetailChoice.Fine,
			DetailChoice.Finer,
			DetailChoice.Finest
		};
		for (int i = 0; i < array.Length; i++)
		{
			DetailChoice c = array[i];
			((Collection<IListItem>)(object)((ListControl)d).Items).Add((IListItem)new ListItem
			{
				Text = WizardUi.DetailName(c, Loc.French),
				Key = c.ToString()
			});
		}
		((ListControl)d).SelectedIndex = 0;
		((Control)d).ToolTip = Loc.T("detail.tip");
	}

	private DetailChoice ChosenDetail(DropDown d)
	{
		return ((ListControl)d).SelectedIndex switch
		{
			1 => DetailChoice.Finer, 
			2 => DetailChoice.Finest, 
			_ => DetailChoice.Fine, 
		};
	}

	private Control BuildExtras()
	{
		//IL_0124: Unknown result type (might be due to invalid IL or missing references)
		//IL_0129: Unknown result type (might be due to invalid IL or missing references)
		//IL_013e: Expected O, but got Unknown
		//IL_0156: Unknown result type (might be due to invalid IL or missing references)
		//IL_015b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0170: Expected O, but got Unknown
		FillChoices(_extraMode, "extra.none", "extra.area.draw", "extra.area.rhino");
		FillChoices(_zoneMode, "extra.none", "extra.zone.draw", "extra.zone.rhino");
		FillDetail(_zoneDetail);
		FillChoices(_redetailMode, "extra.none", "extra.redetail.draw", "extra.redetail.rhino");
		FillDetail(_redetailDetail);
		FillChoices(_sectionMode, "extra.none", "extra.section.click", "extra.section.rhino");
		((ListControl)_extraMode).SelectedIndexChanged += delegate
		{
			OnExtraMode(DrawKind.ExtraArea, _extraMode, WizardAction.PickExtraArea);
		};
		((ListControl)_zoneMode).SelectedIndexChanged += delegate
		{
			OnExtraMode(DrawKind.Zone, _zoneMode, WizardAction.PickZone);
		};
		((ListControl)_redetailMode).SelectedIndexChanged += delegate
		{
			OnExtraMode(DrawKind.Redetail, _redetailMode, WizardAction.PickRedetail);
		};
		((ListControl)_sectionMode).SelectedIndexChanged += delegate
		{
			OnSectionMode();
		};
		Button pick = new Button
		{
			Text = Loc.T("breaks.pick")
		};
		pick.Click += delegate
		{
			Finish(WizardAction.PickBreakLines);
		};
		Button clear = new Button
		{
			Text = Loc.T("breaks.clear")
		};
		clear.Click += delegate
		{
			_r.Job.Tin.BreakLines.Clear();
			((TextControl)_breakInfo).Text = BreakText(_r.Job);
			UpdateExtrasSummary();
			Changed();
		};
		return (Control)(object)Exp(Loc.T("extras.title") + ": " + Loc.T("extras.none"), expanded: false, delegate
		{
			TableLayout result = FormLayout.Column((Control)Hint("extras.hint"), (Control)Header("areas.title"), (Control)Row("extra.add", (Control)(object)_extraMode), (Control)_areaEntries, (Control)Header("zones.title"), (Control)Hint("zones.hint"), (Control)Row("zones.add", (Control)(object)_zoneMode, (Control?)(object)_zoneDetail), (Control)_zoneEntries, (Control)Header("redetail.title"), (Control)Hint("redetail.hint"), (Control)Row("redetail.add", (Control)(object)_redetailMode, (Control?)(object)_redetailDetail), (Control)_redetailEntries, (Control)Header("sections.title"), (Control)Row("sections.add", (Control)(object)_sectionMode), (Control)_sectionEntries, (Control)Header("breaks.title"), (Control)_breakInfo, FormLayout.Bar((Control)pick, (Control)clear));
			Reg("areas", (Control)(object)_extraMode);
			Reg("zones", (Control)(object)_zoneMode);
			Reg("redetail", (Control)(object)_redetailMode);
			Reg("sections", (Control)(object)_sectionMode);
			Reg("breaklines", (Control)(object)_breakInfo);
			return (Control)(object)result;
		}, out _extrasHead);
		static TableLayout Row(string labelKey, Control a, Control? b = null)
		{
			//IL_0000: Unknown result type (might be due to invalid IL or missing references)
			//IL_0006: Expected O, but got Unknown
			//IL_0009: Unknown result type (might be due to invalid IL or missing references)
			//IL_0021: Unknown result type (might be due to invalid IL or missing references)
			//IL_0026: Unknown result type (might be due to invalid IL or missing references)
			//IL_0032: Unknown result type (might be due to invalid IL or missing references)
			//IL_0039: Unknown result type (might be due to invalid IL or missing references)
			//IL_0044: Unknown result type (might be due to invalid IL or missing references)
			//IL_0051: Expected O, but got Unknown
			//IL_004c: Unknown result type (might be due to invalid IL or missing references)
			//IL_0052: Expected O, but got Unknown
			//IL_0056: Unknown result type (might be due to invalid IL or missing references)
			//IL_005c: Expected O, but got Unknown
			//IL_0060: Unknown result type (might be due to invalid IL or missing references)
			//IL_0066: Expected O, but got Unknown
			//IL_0066: Unknown result type (might be due to invalid IL or missing references)
			//IL_0070: Expected O, but got Unknown
			TableLayout val = new TableLayout();
			val.Spacing = new Size(6, 0);
			val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[3]
			{
				new TableCell((Control)new Label
				{
					Text = Loc.T(labelKey),
					VerticalAlignment = (VerticalAlignment)1,
					Width = 190,
					Wrap = (WrapMode)1
				}, false),
				new TableCell(a, true),
				new TableCell(b, false)
			}));
			return val;
		}
	}

	private void UpdateExtrasSummary()
	{
		if (_extrasHead != null)
		{
			((TextControl)_extrasHead).Text = Loc.T("extras.title") + ": " + WizardUi.ExtrasSummary(_r.Job, Loc.French);
		}
	}

	private void OnExtraMode(DrawKind kind, DropDown mode, WizardAction pickAction)
	{
		if (_modeSync || _loading)
		{
			return;
		}
		int selectedIndex = ((ListControl)mode).SelectedIndex;
		foreach (TileMapView map in Maps)
		{
			map.ZoneMode = false;
			map.LineMode = false;
		}
		_drawKind = DrawKind.None;
		if (selectedIndex <= 0)
		{
			return;
		}
		DropDown[] array = (DropDown[])(object)new DropDown[4] { _extraMode, _zoneMode, _redetailMode, _sectionMode };
		foreach (DropDown val in array)
		{
			if (val != mode)
			{
				ResetMode(val);
			}
		}
		if (selectedIndex == 1)
		{
			_drawKind = kind;
			foreach (TileMapView map2 in Maps)
			{
				map2.ZoneMode = true;
			}
			((TextControl)_status).Text = Loc.T(kind switch
			{
				DrawKind.Zone => "zones.drawing", 
				DrawKind.ExtraArea => "extra.area.drawing", 
				_ => "redetail.drawing", 
			});
			((Control)_map).Focus();
		}
		else
		{
			_pickDetail = ((kind == DrawKind.Redetail) ? ChosenDetail(_redetailDetail) : ChosenDetail(_zoneDetail));
			ResetMode(mode);
			Finish(pickAction);
		}
	}

	private void OnSectionMode()
	{
		if (_modeSync || _loading)
		{
			return;
		}
		foreach (TileMapView map in Maps)
		{
			map.ZoneMode = false;
			map.LineMode = false;
		}
		_drawKind = DrawKind.None;
		int selectedIndex = ((ListControl)_sectionMode).SelectedIndex;
		if (selectedIndex <= 0)
		{
			return;
		}
		DropDown[] array = (DropDown[])(object)new DropDown[3] { _extraMode, _zoneMode, _redetailMode };
		foreach (DropDown d in array)
		{
			ResetMode(d);
		}
		if (selectedIndex == 1)
		{
			foreach (TileMapView map2 in Maps)
			{
				map2.LineMode = true;
			}
			((TextControl)_status).Text = Loc.T("section.click.hint");
			((Control)_map).Focus();
		}
		else
		{
			ResetMode(_sectionMode);
			Finish(WizardAction.PickSection);
		}
	}

	private void ResetMode(DropDown d)
	{
		bool modeSync = _modeSync;
		_modeSync = true;
		try
		{
			((ListControl)d).SelectedIndex = 0;
		}
		finally
		{
			_modeSync = modeSync;
		}
	}

	private string NextName(string prefix, IEnumerable<string> used)
	{
		int num = 1;
		HashSet<string> hashSet = new HashSet<string>(used, StringComparer.OrdinalIgnoreCase);
		while (hashSet.Contains(prefix + " " + num))
		{
			num++;
		}
		return prefix + " " + num;
	}

	private void OnShapeDrawn(Aoi a)
	{
		switch (_drawKind)
		{
		default:
			return;
		case DrawKind.ExtraArea:
			_areaList.Add(new AreaSpec
			{
				Name = NextName(Loc.T("area.name.prefix"), _areaList.Select((AreaSpec x) => x.Name)),
				Aoi = a
			});
			ResetMode(_extraMode);
			break;
		case DrawKind.Zone:
			_zoneList.Add(ZoneFrom(a, NextName(Loc.T("zone.name.prefix"), _zoneList.Select((DetailZone x) => x.Name)), WizardUi.ZoneError(ChosenDetail(_zoneDetail), CurrentModelError())));
			ResetMode(_zoneMode);
			break;
		case DrawKind.Redetail:
			_redetailList.Add(RedetailRegion.From(a, NextName(Loc.T("redetail.name.prefix"), _redetailList.Select((RedetailRegion x) => x.Name)), WizardUi.ZoneError(ChosenDetail(_redetailDetail), CurrentModelError())));
			ResetMode(_redetailMode);
			break;
		}
		_drawKind = DrawKind.None;
		foreach (TileMapView map in Maps)
		{
			map.ZoneMode = false;
		}
		RefreshExtras();
		Changed();
	}

	private double CurrentModelError()
	{
		if (!_rows.TryGetValue("Surface.MaxError", out SettingRow value) || !double.TryParse(value.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
		{
			return _r.Job.Surface.MaxError;
		}
		return result;
	}

	private static DetailZone ZoneFrom(Aoi a, string name, double e)
	{
		return DetailZone.FromAoi(a, name, e);
	}

	private void OnLineDrawn(double x0, double y0, double x1, double y1)
	{
		string name = NextName(Loc.T("section.name.prefix"), _sectionList.Select((SectionSpec x) => x.Name));
		_sectionList.Add(SectionSpec.Plane(name, x0, y0, x1, y1));
		ResetMode(_sectionMode);
		foreach (TileMapView map in Maps)
		{
			map.LineMode = false;
		}
		RefreshExtras();
		Changed();
	}

	private static string BreakText(Job j)
	{
		return Loc.F("breaks.count", j.Tin.BreakLines.Count);
	}

	private static double PathLength(SectionSpec s)
	{
		double num = 0.0;
		for (int i = 2; i + 1 < s.PointsXY.Length; i += 2)
		{
			num += Math.Sqrt((s.PointsXY[i] - s.PointsXY[i - 2]) * (s.PointsXY[i] - s.PointsXY[i - 2]) + (s.PointsXY[i + 1] - s.PointsXY[i - 1]) * (s.PointsXY[i + 1] - s.PointsXY[i - 1]));
		}
		return num;
	}

	private void RefreshExtras()
	{
		double e = CurrentModelError();
		_areaEntries.Set(from a in _areaList.ToList()
			select ((string, Action))(a.Name + "  (" + ((a.Aoi != null) ? AreaFit.SizeSentence(a.Aoi, Loc.French) : "") + ")", delegate
			{
				_areaList.Remove(a);
				RefreshExtras();
				Changed();
			}));
		_zoneEntries.Set(from z in _zoneList.ToList()
			select ((string, Action))(System.FormattableString.Invariant($"{z.Name}  ({z.Shape}, {WizardUi.DetailName(WizardUi.DetailOf(z.MaxError, e), Loc.French)}, e = {z.MaxError:0.###} m)"), delegate
			{
				_zoneList.Remove(z);
				RefreshExtras();
				Changed();
			}));
		_redetailEntries.Set(from z in _redetailList.ToList()
			select ((string, Action))(System.FormattableString.Invariant($"{z.Name}  ({((z.Region != null) ? ShapeWord(z.Region.Shape) : "")}, {WizardUi.DetailName(WizardUi.DetailOf(z.FineError, e), Loc.French)}, e = {z.FineError:0.###} m)"), delegate
			{
				_redetailList.Remove(z);
				RefreshExtras();
				Changed();
			}));
		_sectionEntries.Set(from s in _sectionList.ToList()
			select ((string, Action))(System.FormattableString.Invariant($"{s.Name}  ({s.Kind}, {PathLength(s):0.#} m)"), delegate
			{
				_sectionList.Remove(s);
				RefreshExtras();
				Changed();
			}));
		List<DetailZone> zones = _zoneList.Concat(from r in _redetailList
			where r.Region != null
			select ZoneFrom(r.Region, r.Name, r.FineError)).ToList();
		foreach (TileMapView map in Maps)
		{
			map.Zones = zones;
			((Control)map).Invalidate();
		}
		_r.Job.DataOps.Areas = _areaList.ToList();
		_r.Job.Tin.Zones = _zoneList.ToList();
		_r.Job.Tin.Redetails = _redetailList.ToList();
		_r.Job.Derived.Sections = _sectionList.Select(CloneSection).ToList();
		UpdateExtrasSummary();
	}

	private static SectionSpec CloneSection(SectionSpec x)
	{
		return new SectionSpec
		{
			Name = x.Name,
			Kind = x.Kind,
			PointsXY = (double[])x.PointsXY.Clone()
		};
	}

	private Control BuildExactNumbers()
	{
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0032: Expected O, but got Unknown
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_0057: Expected O, but got Unknown
		//IL_0062: Unknown result type (might be due to invalid IL or missing references)
		//IL_0067: Unknown result type (might be due to invalid IL or missing references)
		//IL_007c: Expected O, but got Unknown
		//IL_0100: Unknown result type (might be due to invalid IL or missing references)
		//IL_0105: Unknown result type (might be due to invalid IL or missing references)
		//IL_011a: Expected O, but got Unknown
		//IL_0132: Unknown result type (might be due to invalid IL or missing references)
		//IL_0137: Unknown result type (might be due to invalid IL or missing references)
		//IL_014c: Expected O, but got Unknown
		((Collection<IListItem>)(object)((ListControl)_shape).Items).Add((IListItem)new ListItem
		{
			Text = Loc.T("rect")
		});
		((Collection<IListItem>)(object)((ListControl)_shape).Items).Add((IListItem)new ListItem
		{
			Text = Loc.T("circle")
		});
		((Collection<IListItem>)(object)((ListControl)_shape).Items).Add((IListItem)new ListItem
		{
			Text = Loc.T("polygon")
		});
		((ListControl)_shape).SelectedIndex = 0;
		((ListControl)_shape).SelectedIndexChanged += delegate
		{
			if (!_loading)
			{
				foreach (TileMapView map in Maps)
				{
					map.DrawShape = ShapeOf();
				}
				_fieldsEdited = true;
				Changed();
			}
		};
		TextBox[] array = (TextBox[])(object)new TextBox[4] { _xmin, _xmax, _ymin, _ymax };
		for (int i = 0; i < array.Length; i++)
		{
			((TextControl)array[i]).TextChanged += delegate
			{
				if (!_loading)
				{
					_fieldsEdited = true;
				}
			};
		}
		Button go = new Button
		{
			Text = Loc.T("area.go")
		};
		go.Click += delegate
		{
			string modelCrs = _r.Job.Place.Crs ?? "";
			string typedPosition = ((TextControl)_position).Text ?? "";
			bool located = LocationParser.TryParse(typedPosition, out LocationFix fix, out string error2, modelCrs);
			if (!located && Terra.AnyPlace.PlaceParser.TryParse(typedPosition, out Terra.AnyPlace.PlaceFix placeFix, out Terra.Core.Msg _))
			{
				// map links, geo: addresses, MGRS and plus codes are read by the place parser used everywhere else
				located = LocationParser.TryParse(FormattableString.Invariant($"{placeFix.Lat:R}, {placeFix.Lon:R}"), out fix, out error2, modelCrs);
			}
			if (!located)
			{
				((TextControl)_status).Text = (string.IsNullOrEmpty(error2) ? Loc.T("area.position.bad") : error2);
			}
			else
			{
				double num = ((_aoi != null) ? (_aoi.XMax - _aoi.XMin) : 100.0);
				double num2 = ((_aoi != null) ? (_aoi.YMax - _aoi.YMin) : 100.0);
				// the area is built in the coordinate system of the model; when none is named yet, in the UTM zone of the position (and that becomes the model's)
				SetAoi(fix.ToAoi((num > 0.0) ? num : 100.0, (num2 > 0.0) ? num2 : 100.0, "AOI", modelCrs));
				if (string.IsNullOrWhiteSpace(modelCrs) && fix.Crs.Length > 0)
				{
					_r.Job.Place.Crs = fix.Crs;
				}
				((TextControl)_status).Text = fix.Description + ((fix.Notes.Count > 0) ? (". " + string.Join(" ", fix.Notes)) : "");
			}
		};
		Button secAdd = new Button
		{
			Text = Loc.T("sections.add.typed")
		};
		secAdd.Click += delegate
		{
			string nm = (string.IsNullOrWhiteSpace(((TextControl)_sectionName).Text) ? SectionAuthoring.NextName(_sectionList) : ((TextControl)_sectionName).Text.Trim());
			SectionSpec spec;
			string error;
			if (_sectionList.Any((SectionSpec x) => x.Name.Equals(nm, StringComparison.OrdinalIgnoreCase)))
			{
				((TextControl)_status).Text = Loc.T("sections.duplicate");
			}
			else if (!SectionAuthoring.TryParse(nm, ((TextControl)_sectionPoints).Text ?? "", out spec, out error))
			{
				((TextControl)_status).Text = Loc.T("sections.bad") + " " + error;
			}
			else
			{
				_sectionList.Add(spec);
				((TextControl)_sectionPoints).Text = "";
				((TextControl)_sectionName).Text = "";
				RefreshExtras();
				Changed();
			}
		};
		StepSection areaSec = WizardModel.Step(StepId.Data).Sections.Single((StepSection s) => s.Id == "Area");
		return (Control)(object)Exp(Loc.T("exact.title"), expanded: false, delegate
		{
			//IL_00d0: Unknown result type (might be due to invalid IL or missing references)
			//IL_00d5: Unknown result type (might be due to invalid IL or missing references)
			//IL_00e5: Unknown result type (might be due to invalid IL or missing references)
			//IL_00ed: Expected O, but got Unknown
			TableLayout result = FormLayout.Column((Control)Hint("exact.hint"), (Control)FormLayout.Form((Loc.T("shape"), (Control)(object)_shape), (Loc.T("xmin"), (Control)(object)_xmin), (Loc.T("xmax"), (Control)(object)_xmax), (Loc.T("ymin"), (Control)(object)_ymin), (Loc.T("ymax"), (Control)(object)_ymax)), FormLayout.Bar((Control)new Label
			{
				Text = Loc.T("area.position"),
				VerticalAlignment = (VerticalAlignment)1
			}, FormLayout.Sized((Control)(object)_position, 220), (Control)go), (Control)FormLayout.Form((Loc.T("sections.name"), (Control)(object)_sectionName), (Loc.T("sections.points"), (Control)(object)_sectionPoints)), (Control)secAdd, SettingsOfSection(areaSec));
			Reg("shapes", (Control)(object)_xmin);
			return (Control)(object)result;
		}, bold: false);
	}

	private AoiShape ShapeOf()
	{
		return ((ListControl)_shape).SelectedIndex switch
		{
			1 => AoiShape.Circle, 
			2 => AoiShape.Polygon, 
			_ => AoiShape.Rectangle, 
		};
	}

	private void SetFields(Aoi a)
	{
		bool loading = _loading;
		_loading = true;
		try
		{
			((TextControl)_xmin).Text = F(a.XMin);
			((TextControl)_xmax).Text = F(a.XMax);
			((TextControl)_ymin).Text = F(a.YMin);
			((TextControl)_ymax).Text = F(a.YMax);
		}
		finally
		{
			_loading = loading;
		}
	}

	public void SetAoi(Aoi a)
	{
		if (_r.Audit != null)
		{
			_auditStale = true;
		}
		_aoi = a;
		_fieldsEdited = false;
		foreach (TileMapView map in Maps)
		{
			map.Aoi = a;
			map.CrsLabel = _r.Job.Place.Crs ?? "";
			((Control)map).Invalidate();
		}
		SetFields(a);
		_r.Job.Document.AoiCurveId = "";
		bool loading = _loading;
		_loading = true;
		try
		{
			DropDown shape = _shape;
			((ListControl)shape).SelectedIndex = a.Shape switch
			{
				AoiShape.Circle => 1, 
				AoiShape.Polygon => 2, 
				_ => 0, 
			};
			foreach (TileMapView map2 in Maps)
			{
				map2.DrawShape = ShapeOf();
			}
		}
		finally
		{
			_loading = loading;
		}
		RefreshAreaInfo();
		Changed();
	}

	private void OnTilesChanged(IReadOnlyList<TileInfo> tiles)
	{
		_tiles = tiles;
		foreach (TileMapView map in Maps)
		{
			map.Tiles = tiles;
			map.HasSources = ((Collection<IListItem>)(object)((ListControl)_files).Items).Count > 0;
			((Control)map).Invalidate();
		}
		_areaStart = AreaStarts.For(tiles);
		if (_aoi == null)
		{
			Aoi area = _areaStart.Area;
			if (area != null)
			{
				SetAoi(area);
				SetAreaMode(AreaChoice.WholeData);
				((TextControl)_status).Text = Loc.T("area.whole.done");
			}
		}
		RefreshAreaInfo();
		RefreshQuick();
	}

	private void RefreshMapHint()
	{
		foreach (TileMapView map in Maps)
		{
			map.HasSources = ((Collection<IListItem>)(object)((ListControl)_files).Items).Count > 0;
			((Control)map).Invalidate();
		}
	}

	private void RefreshAreaInfo()
	{
		string text = AreaFit.SizeSentence(_aoi, Loc.French);
		((TextControl)_areaSize).Text = text;
		((TextControl)_quickAreaSize).Text = text;
		bool areaOutsideData = AreaOutsideData;
		string text2 = (areaOutsideData ? Loc.T("area.outside") : "");
		((TextControl)_areaWarn).Text = text2;
		((Control)_areaWarn).Visible = areaOutsideData;
		((TextControl)_quickAreaWarn).Text = text2;
		((Control)_quickAreaWarn).Visible = areaOutsideData;
		bool flag = _aoi == null && _areaStart.NeedsSite;
		((TextControl)_quickSite).Text = (flag ? _areaStart.Message(Loc.French) : "");
		((Control)_quickSite).Visible = flag;
		UpdateBuildState();
	}

	private void LoadAreaControls(Job j)
	{
		if (j.Aoi != null)
		{
			_aoi = j.Aoi;
			SetFields(j.Aoi);
			foreach (TileMapView map in Maps)
			{
				map.Aoi = j.Aoi;
			}
			DropDown shape = _shape;
			((ListControl)shape).SelectedIndex = j.Aoi.Shape switch
			{
				AoiShape.Circle => 1, 
				AoiShape.Polygon => 2, 
				_ => 0, 
			};
		}
		_areaList.Clear();
		_areaList.AddRange(j.DataOps.Areas);
		_redetailList.Clear();
		_redetailList.AddRange(j.Tin.Redetails);
		_zoneList.Clear();
		_zoneList.AddRange(j.Tin.Zones);
		_sectionList.Clear();
		_sectionList.AddRange(j.Derived.Sections.Select(CloneSection));
		((TextControl)_breakInfo).Text = BreakText(j);
		RefreshExtras();
		foreach (TileMapView map2 in Maps)
		{
			map2.DrawShape = ShapeOf();
		}
		RefreshAreaInfo();
	}

	private Aoi? AoiFromFields()
	{
		double num = P(_xmin, double.NaN);
		double num2 = P(_xmax, double.NaN);
		double num3 = P(_ymin, double.NaN);
		double num4 = P(_ymax, double.NaN);
		if (!Compat.IsFinite(num) || !Compat.IsFinite(num2) || !Compat.IsFinite(num3) || !Compat.IsFinite(num4) || num2 <= num || num4 <= num3)
		{
			return _aoi;
		}
		switch (((ListControl)_shape).SelectedIndex)
		{
		case 1:
			return Aoi.Circle((num + num2) / 2.0, (num3 + num4) / 2.0, Math.Min(num2 - num, num4 - num3) / 2.0);
		case 2:
		{
			Aoi? aoi = _aoi;
			return (aoi != null && aoi.Shape == AoiShape.Polygon && !_fieldsEdited) ? _aoi : Aoi.Polygon(new double[8] { num, num3, num2, num3, num2, num4, num, num4 });
		}
		default:
			return Aoi.Rect(num, num3, num2, num4);
		}
	}

	private void CollectArea(Job j)
	{
		if (_fieldsEdited)
		{
			Aoi aoi = AoiFromFields();
			if (aoi != null)
			{
				if (aoi != _aoi)
				{
					j.Document.AoiCurveId = "";
				}
				_aoi = aoi;
				foreach (TileMapView map in Maps)
				{
					map.Aoi = aoi;
				}
			}
			_fieldsEdited = false;
		}
		j.Aoi = _aoi;
		j.DataOps.Areas = _areaList.ToList();
		j.Tin.Zones = _zoneList.ToList();
		j.Tin.Redetails = _redetailList.ToList();
		j.Derived.Sections = _sectionList.Select(CloneSection).ToList();
		UpdateExtrasSummary();
	}

	public void ReloadAfterPick()
	{
		LoadAll(_r.Job);
		Changed();
	}

	private Control BuildFilesBlock()
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Expected O, but got Unknown
		//IL_0026: Unknown result type (might be due to invalid IL or missing references)
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Expected O, but got Unknown
		//IL_004c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_0062: Expected O, but got Unknown
		//IL_0062: Unknown result type (might be due to invalid IL or missing references)
		//IL_0067: Unknown result type (might be due to invalid IL or missing references)
		//IL_0078: Expected O, but got Unknown
		//IL_0078: Unknown result type (might be due to invalid IL or missing references)
		//IL_007d: Unknown result type (might be due to invalid IL or missing references)
		//IL_008d: Unknown result type (might be due to invalid IL or missing references)
		//IL_009f: Expected O, but got Unknown
		//IL_010a: Unknown result type (might be due to invalid IL or missing references)
		//IL_010f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0121: Expected O, but got Unknown
		//IL_01b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c9: Expected O, but got Unknown
		//IL_0217: Unknown result type (might be due to invalid IL or missing references)
		//IL_021e: Expected O, but got Unknown
		//IL_0222: Unknown result type (might be due to invalid IL or missing references)
		//IL_0242: Unknown result type (might be due to invalid IL or missing references)
		//IL_0248: Expected O, but got Unknown
		//IL_0251: Unknown result type (might be due to invalid IL or missing references)
		//IL_0257: Expected O, but got Unknown
		//IL_025c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0262: Expected O, but got Unknown
		//IL_0262: Unknown result type (might be due to invalid IL or missing references)
		//IL_026c: Expected O, but got Unknown
		//IL_02a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a9: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c1: Expected O, but got Unknown
		Button val = new Button
		{
			Text = Loc.T("add.folder.short"),
			ToolTip = Loc.T("add.folder")
		};
		Button val2 = new Button
		{
			Text = Loc.T("add.files"),
			ToolTip = Loc.T("drop.hint")
		};
		Button val3 = new Button
		{
			Text = Loc.T("add.zip")
		};
		Button val4 = new Button
		{
			Text = Loc.T("remove")
		};
		((TextControl)_ingestCancel).Text = Loc.T("ingest.cancel");
		_ingestCancel.Click += delegate
		{
			CancelBackground();
		};
		((TextControl)_quickCancel).Text = Loc.T("ingest.cancel");
		_quickCancel.Click += delegate
		{
			CancelBackground();
		};
		Button val6 = new Button
		{
			Text = Loc.T("recent.use")
		};
		val6.Click += delegate
		{
			string selectedKey = ((ListControl)_recent).SelectedKey;
			if (selectedKey != null && selectedKey.Length > 0)
			{
				AddInput(selectedKey);
				RecentTouched?.Invoke(selectedKey, arg2: false);
			}
		};
		val2.Click += delegate
		{
			AddFilesDialog();
		};
		val.Click += delegate
		{
			AddFolderDialog();
		};
		val3.Click += delegate
		{
			//IL_0000: Unknown result type (might be due to invalid IL or missing references)
			//IL_0005: Unknown result type (might be due to invalid IL or missing references)
			//IL_000c: Unknown result type (might be due to invalid IL or missing references)
			//IL_0013: Unknown result type (might be due to invalid IL or missing references)
			//IL_0024: Expected O, but got Unknown
			//IL_0031: Unknown result type (might be due to invalid IL or missing references)
			//IL_0037: Invalid comparison between Unknown and I4
			OpenFileDialog val11 = new OpenFileDialog
			{
				MultiSelect = true,
				CheckFileExists = true,
				Title = Loc.T("add.zip")
			};
			AddFilters((FileDialog)(object)val11, WizardFileFilters.ForArchives());
			if ((int)((CommonDialog)val11).ShowDialog((Window)(object)this) == 1)
			{
				foreach (string filename in val11.Filenames)
				{
					AddInput(filename);
				}
			}
		};
		((CommonControl)val).Font = SystemFonts.Bold((float?)null, (FontDecoration)0);
		val4.Click += delegate
		{
			InvalidateAudit();
			if (((ListControl)_files).SelectedIndex >= 0)
			{
				((Collection<IListItem>)(object)((ListControl)_files).Items).RemoveAt(((ListControl)_files).SelectedIndex);
			}
			RefreshMapHint();
			RefreshDataSummary();
			ScheduleAudit();
			Changed();
		};
		((Control)_recent).Width = 220;
		((Control)_ingestBar).Width = 160;
		Button val7 = new Button
		{
			Text = Loc.T("audit.review")
		};
		val7.Click += delegate
		{
			if (_auditExp != null)
			{
				_auditExp.Expanded = !_auditExp.Expanded;
			}
		};
		_auditExp = Exp(Loc.T("audit.details"), expanded: false, () => (Control)(object)FormLayout.Column(AuditButtons(), (Control)_auditList), bold: false);
		((ListControl)_files).SelectedIndexChanged += delegate
		{
			ShowSidecar();
		};
		TableLayout val8 = new TableLayout();
		val8.Spacing = new Size(6, 0);
		val8.Rows.Add(new TableRow((TableCell[])(object)new TableCell[3]
		{
			new TableCell((Control)(object)_auditDot, false),
			new TableCell((Control)(object)_auditText, true),
			new TableCell((Control)(object)val7, false)
		}));
		TableLayout val9 = val8;
		TableLayout val10 = FormLayout.Column((Control)MakeFindDataBlock(), FormLayout.Bar((Control)val, (Control)val2, (Control)val3, (Control)val4), FormLayout.Bar((Control)new Label
		{
			Text = Loc.T("recent"),
			VerticalAlignment = (VerticalAlignment)1
		}, (Control)_recent, (Control)val6), FormLayout.Bar((Control)_ingestBar, (Control)_ingestText, (Control)_ingestCancel), (Control)Hint("drop.hint.short"), (Control)Hint("intake.folder.rule"), (Control)_files, (Control)_dataListData, (Control)val9, (Control)_auditExp, (Control)Exp(Loc.T("data.details"), expanded: false, () => (Control)(object)FormLayout.Column((Control)new Label
		{
			Text = Loc.T("sidecar.view")
		}, (Control)_sidecarView, (Control)_techInfo), bold: false));
		Reg("files", (Control)(object)_files);
		Reg("audit-summary", (Control)(object)_auditText);
		((Control)_files).AllowDrop = true;
		((Control)val10).AllowDrop = true;
		Control[] array = (Control[])(object)new Control[3]
		{
			(Control)_files,
			(Control)val10,
			(Control)_photos
		};
		foreach (Control c in array)
		{
			c.AllowDrop = true;
			c.DragEnter += delegate(object? _, DragEventArgs e)
			{
				if (e.Data.ContainsUris)
				{
					e.Effects = (DragEffects)1;
				}
			};
			c.DragDrop += delegate(object? _, DragEventArgs e)
			{
				if (e.Data.ContainsUris)
				{
					Uri[] uris = e.Data.Uris;
					foreach (Uri uri in uris)
					{
						if (uri.IsFile)
						{
							AddInput(uri.LocalPath, c == _photos);
						}
					}
				}
			};
		}
		UpdateAuditLines();
		return (Control)(object)val10;
	}

	private void AddFilesDialog()
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_0024: Expected O, but got Unknown
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Invalid comparison between Unknown and I4
		OpenFileDialog val = new OpenFileDialog
		{
			MultiSelect = true,
			CheckFileExists = true,
			Title = Loc.T("add.files")
		};
		AddFilters((FileDialog)(object)val, WizardFileFilters.ForData());
		if ((int)((CommonDialog)val).ShowDialog((Window)(object)this) != 1)
		{
			return;
		}
		// something visible at once: the chosen files are read one after the other on a worker (FixZ)
		string[] chosen = val.Filenames.ToArray();
		SetIngestUi(on: true, (chosen.Length == 1) ? Loc.T("data.reading.one") : Loc.F("data.reading", chosen.Length));
		foreach (string filename in chosen)
		{
			AddInput(filename);
		}
	}

	private void AddFolderDialog()
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Expected O, but got Unknown
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Invalid comparison between Unknown and I4
		SelectFolderDialog val = new SelectFolderDialog
		{
			Title = Loc.T("add.folder")
		};
		if ((int)((CommonDialog)val).ShowDialog((Window)(object)this) == 1)
		{
			SetIngestUi(on: true, Loc.T("ingest.reading") + ": " + Path.GetFileName(val.Directory.TrimEnd(Path.DirectorySeparatorChar)));
			AddInput(val.Directory);
			RecentTouched?.Invoke(val.Directory, arg2: false);
		}
	}

	private Control BuildPhotosBlock()
	{
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Expected O, but got Unknown
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Expected O, but got Unknown
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_003f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Expected O, but got Unknown
		Button val = new Button
		{
			Text = Loc.T("add.photos")
		};
		Button val2 = new Button
		{
			Text = Loc.T("remove")
		};
		Button setPos = new Button
		{
			Text = Loc.T("photo.set")
		};
		val.Click += delegate
		{
			//IL_0000: Unknown result type (might be due to invalid IL or missing references)
			//IL_0005: Unknown result type (might be due to invalid IL or missing references)
			//IL_000c: Unknown result type (might be due to invalid IL or missing references)
			//IL_0013: Unknown result type (might be due to invalid IL or missing references)
			//IL_0024: Expected O, but got Unknown
			//IL_0036: Unknown result type (might be due to invalid IL or missing references)
			//IL_003c: Invalid comparison between Unknown and I4
			OpenFileDialog val3 = new OpenFileDialog
			{
				MultiSelect = true,
				CheckFileExists = true,
				Title = Loc.T("add.photos")
			};
			AddFilters((FileDialog)(object)val3, WizardFileFilters.ForPhotos());
			if ((int)((CommonDialog)val3).ShowDialog((Window)(object)this) == 1)
			{
				foreach (string filename in val3.Filenames)
				{
					AddInput(filename, forcePhoto: true);
				}
			}
		};
		val2.Click += delegate
		{
			if (((ListControl)_photos).SelectedIndex >= 0)
			{
				((Collection<IListItem>)(object)((ListControl)_photos).Items).RemoveAt(((ListControl)_photos).SelectedIndex);
				RefreshDataSummary();
				Changed();
			}
		};
		setPos.Click += delegate
		{
			if (((ListControl)_photos).SelectedIndex >= 0)
			{
				string text = ((Collection<IListItem>)(object)((ListControl)_photos).Items)[((ListControl)_photos).SelectedIndex].Text;
				_photoFit[text] = _pfit.Checked == true;
				Dictionary<string, double[]?> photoBounds = _photoBounds;
				double[] array = new double[4]
				{
					P(_pxmin, double.NaN),
					P(_pymin, double.NaN),
					P(_pxmax, double.NaN),
					P(_pymax, double.NaN)
				};
				photoBounds[text] = ((array != null && array.All(Compat.IsFinite)) ? array : null);
				((TextControl)_status).Text = Path.GetFileName(text) + ": " + ((_photoBounds[text] != null) ? Loc.T("photo.pos.manual") : (_photoFit[text] ? Loc.T("photo.pos.fit") : Loc.T("photo.pos.world")));
			}
		};
		TableLayout result = FormLayout.Column((Control)Hint("photos.hint"), FormLayout.Bar((Control)val, (Control)val2), (Control)_photos, (Control)Exp(Loc.T("photo.pos.title"), expanded: false, () => (Control)(object)FormLayout.Column((Control)new Label
		{
			Text = Loc.T("photo.bounds"),
			Wrap = (WrapMode)1
		}, FormLayout.Bar((Control)_pxmin, (Control)_pymin, (Control)_pxmax, (Control)_pymax), (Control)_pfit, (Control)setPos), bold: false));
		Reg("photos", (Control)(object)_photos);
		return (Control)(object)result;
	}

	private Control AuditButtons()
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Expected O, but got Unknown
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Expected O, but got Unknown
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		//IL_007b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0085: Unknown result type (might be due to invalid IL or missing references)
		//IL_009b: Expected O, but got Unknown
		Button val = new Button
		{
			Text = Loc.T("run.audit")
		};
		val.Click += delegate
		{
			StartAudit();
		};
		Button val2 = new Button
		{
			Text = Loc.T("audit.export")
		};
		val2.Click += delegate
		{
			//IL_0029: Unknown result type (might be due to invalid IL or missing references)
			//IL_002e: Unknown result type (might be due to invalid IL or missing references)
			//IL_003e: Unknown result type (might be due to invalid IL or missing references)
			//IL_004a: Expected O, but got Unknown
			//IL_0063: Unknown result type (might be due to invalid IL or missing references)
			//IL_006d: Expected O, but got Unknown
			//IL_006f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0075: Invalid comparison between Unknown and I4
			if (_r.Audit == null)
			{
				((TextControl)_status).Text = Loc.T("audit.none");
			}
			else
			{
				SaveFileDialog val4 = new SaveFileDialog
				{
					Title = Loc.T("audit.export"),
					FileName = "terrain-audit.html"
				};
				((FileDialog)val4).Filters.Add(new FileFilter("HTML", new string[1] { ".html" }));
				if ((int)((CommonDialog)val4).ShowDialog((Window)(object)this) == 1)
				{
					try
					{
						File.WriteAllText(((FileDialog)val4).FileName, AuditReportWriter.ToHtml(_r.Audit));
						((TextControl)_status).Text = ((FileDialog)val4).FileName;
					}
					catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
					{
						((TextControl)_status).Text = ex.Message;
					}
				}
			}
		};
		Button val3 = new Button
		{
			Text = Loc.T("audit.accept"),
			BackgroundColor = Color.FromArgb(Accessibility.Palette.PrimaryButton),
			TextColor = Color.FromArgb(Accessibility.Palette.PrimaryText),
			Font = SystemFonts.Bold((float?)null, (FontDecoration)0)
		};
		val3.Click += delegate
		{
			AcceptAllAndContinue();
		};
		_auditList.FixRequested = ApplyRowFix;
		_auditListQuick.FixRequested = ApplyRowFix;
		_auditList.AcknowledgementChanged = delegate
		{
			SyncAck(_auditList, _auditListQuick);
		};
		_auditListQuick.AcknowledgementChanged = delegate
		{
			SyncAck(_auditListQuick, _auditList);
		};
		return FormLayout.Bar((Control)val, (Control)val3, (Control)val2);
	}

	private void AcceptAllAndContinue()
	{
		if (_r.Audit == null || _auditRows.Count == 0)
		{
			((TextControl)_status).Text = Loc.T("audit.none");
			return;
		}
		if (_auditRows.Any((AuditRow r) => r.Status == "BLOCK"))
		{
			((TextControl)_status).Text = Loc.T("audit.accept.block");
			return;
		}
		_auditList.SetAcknowledged(tick: true);
		if (Collect())
		{
			ShowScreen(3);
		}
	}

	private void SyncAck(AuditListView from, AuditListView to)
	{
		if (_syncingAck)
		{
			return;
		}
		_syncingAck = true;
		try
		{
			foreach (AuditRow item in from.Rows.Where((AuditRow r) => r.Tickable))
			{
				to.SetAcknowledged(item.Ack == true, item.Id);
			}
		}
		finally
		{
			_syncingAck = false;
		}
		UpdateBuildState();
	}

	private static void AddFilters(FileDialog d, IReadOnlyList<FileFilterSpec> specs)
	{
		//IL_002c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Expected O, but got Unknown
		foreach (FileFilterSpec spec in specs)
		{
			d.Filters.Add(new FileFilter(Loc.T(spec.NameKey), spec.Extensions.ToArray()));
		}
		if (d.Filters.Count > 0)
		{
			d.CurrentFilter = d.Filters[0];
		}
	}

	private void FillRecents()
	{
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_0056: Unknown result type (might be due to invalid IL or missing references)
		//IL_0071: Unknown result type (might be due to invalid IL or missing references)
		//IL_007d: Expected O, but got Unknown
		((Collection<IListItem>)(object)((ListControl)_recent).Items).Clear();
		foreach (var (text, _, flag) in Recents?.Invoke() ?? Array.Empty<(string, bool, bool)>())
		{
			((Collection<IListItem>)(object)((ListControl)_recent).Items).Add((IListItem)new ListItem
			{
				Text = (flag ? "* " : "") + text,
				Key = text
			});
		}
		if (((Collection<IListItem>)(object)((ListControl)_recent).Items).Count > 0)
		{
			((ListControl)_recent).SelectedIndex = 0;
		}
	}

	private static string KeyOf(IListItem i)
	{
		if (!string.IsNullOrEmpty(i.Key))
		{
			return i.Key;
		}
		return i.Text;
	}

	private ListItem DescribeFile(string f)
	{
		//IL_01f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fb: Unknown result type (might be due to invalid IL or missing references)
		//IL_023e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0246: Expected O, but got Unknown
		string text = "";
		string text2 = "";
		string text3 = "";
		string text4 = "";
		string text5;
		if (!File.Exists(f) && !Directory.Exists(f))
		{
			text5 = "■ " + Loc.T("file.missing");
		}
		else
		{
			if (File.Exists(f))
			{
				text3 = System.FormattableString.Invariant($"{(double)new FileInfo(f).Length / 1000000.0:F1} MB");
			}
			if (_fileStatus.TryGetValue(f, out FileStatus value))
			{
				text = value.Product;
				text2 = value.Crs;
				text4 = ((value.Level == "PASS" || value.Level == "INFO") ? "" : value.Summary);
				text5 = value.Level switch
				{
					"PASS" => "● " + Loc.T("file.ok"), 
					"WARN" => "▲ " + Loc.T("file.check"), 
					"BLOCK" => "■ " + Loc.T("file.blocked"), 
					_ => "○ " + Loc.T("file.note"), 
				};
			}
			else
			{
				text5 = "◌ " + Loc.T("file.checking");
				if (IgnNameParser.TryParse(f, out IgnName name) && name != null)
				{
					text = name.Product;
				}
			}
		}
		string text6 = string.Join(" | ", new string[4] { text, text2, text3, text4 }.Where((string x) => x.Length > 0));
		return new ListItem
		{
			Text = text5 + "   " + Path.GetFileName(f.TrimEnd(Path.DirectorySeparatorChar)) + ((text6.Length > 0) ? ("   [" + text6 + "]") : ""),
			Key = f
		};
	}

	private void CheckStatuses(IReadOnlyList<string> paths)
	{
		IReadOnlyList<string> paths2 = paths;
		if (paths2.Count == 0)
		{
			return;
		}
		if (_statusCts == null || _statusCts.IsCancellationRequested)
		{
			_statusCts = new CancellationTokenSource();
			_statusGen++;
		}
		_statusPending += paths2.Count;
		_statusTotal += paths2.Count;
		CancellationToken ct = _statusCts.Token;
		int gen = _statusGen;
		UpdateWorkRow();
		Task.Run(delegate
		{
			foreach (string item in paths2)
			{
				if (ct.IsCancellationRequested)
				{
					break;
				}
				FileStatus result;
				DataFileInfo facts;
				try
				{
					// never throws except for a cancellation: a file that makes a reader fail becomes a "Cannot be read" line, not a batch that stops half way (FixZ)
					(result, facts) = FileCheck.Run(item, ct);
				}
				catch (OperationCanceledException)
				{
					break;
				}
				string path = item;
				DataFileInfo shownFacts = facts;
				Application.Instance.AsyncInvoke((Action)delegate
				{
					ShowStatus(path, result, shownFacts, gen);
				});
			}
		});
	}

	private void ShowStatus(string path, FileStatus st, DataFileInfo? facts, int gen)
	{
		if (_closed || gen != _statusGen)
		{
			return;
		}
		_fileStatus[path] = st;
		if (facts != null)
		{
			_dataInfo[path] = facts;
		}
		// hundreds of files: the whole list is rebuilt a few times a second, not once per file (fix round AF)
		if (_refreshThrottle.ShouldRefresh(_clock.ElapsedMilliseconds, _statusPending - 1))
		{
			RefreshDataSummary();
		}
		for (int i = 0; i < ((Collection<IListItem>)(object)((ListControl)_files).Items).Count; i++)
		{
			if (KeyOf(((Collection<IListItem>)(object)((ListControl)_files).Items)[i]) == path)
			{
				int selectedIndex = ((ListControl)_files).SelectedIndex;
				((Collection<IListItem>)(object)((ListControl)_files).Items).RemoveAt(i);
				((Collection<IListItem>)(object)((ListControl)_files).Items).Insert(i, (IListItem)(object)DescribeFile(path));
				if (selectedIndex == i)
				{
					((ListControl)_files).SelectedIndex = i;
				}
				break;
			}
		}
		if (--_statusPending <= 0)
		{
			_statusPending = 0;
			_statusTotal = 0;
			UpdateWorkRow();
			ScheduleAudit();
		}
		else
		{
			UpdateWorkRow();
		}
	}

	private void AddFile(string f)
	{
		string f2 = f;
		if (!((IEnumerable<IListItem>)((ListControl)_files).Items).Any((IListItem i) => KeyOf(i) == f2))
		{
			((Collection<IListItem>)(object)((ListControl)_files).Items).Add((IListItem)(object)DescribeFile(f2));
		}
		RefreshMapHint();
		RefreshDataSummary();
	}

	private void ShowSidecar()
	{
		if (((ListControl)_files).SelectedIndex < 0)
		{
			((TextControl)_sidecarView).Text = Loc.T("data.tile.pick");
			return;
		}
		string key = KeyOf(((Collection<IListItem>)(object)((ListControl)_files).Items)[((ListControl)_files).SelectedIndex]);
		if (!_dataInfo.TryGetValue(key, out DataFileInfo value))
		{
			((TextControl)_sidecarView).Text = Loc.T("file.checking");
			return;
		}
		((TextControl)_sidecarView).Text = string.Join("\n", new string[1] { DataSummary.TileText(value, Loc.French) }.Concat(DataSummary.Details(value, Loc.French)));
	}

	/// <summary>
	/// "Details of the check" must never be empty once files were added (FixZ): until the full audit has run, or when it cannot run because no file is usable data, the list shows one line per file with the check
	/// that applies to it (A-01 integrity, A-02 coordinate system), in plain words; a click on a line explains it. The audit replaces these lines when it completes.
	/// </summary>
	private void FillCheckFallback(IReadOnlyList<DataLine> lines)
	{
		if (lines.Count == 0 || (_r.Audit != null && !_auditStale) || AuditRunning)
		{
			return;
		}
		List<AuditItem> rows = DataLines.CheckLines(lines, Loc.French).Select(((string Id, string Status, string Name, string Text) c) => new AuditItem(c.Id, Loc.F("data.check.file", c.Name), c.Status, c.Text)).ToList();
		_auditList.Fill(rows, _r.Job.Audit.WarnPolicy, (AuditItem i) => false, _handled);
		_auditListQuick.Fill(rows, _r.Job.Audit.WarnPolicy, (AuditItem i) => false, _handled);
		UpdateAuditLines();
	}

	/// <summary>"Set the coordinate system..." for the files of these paths: opens the chooser and writes the answer into the job (FixZ).</summary>
	private void ChooseCrs(IReadOnlyList<string> paths)
	{
		if (paths.Count == 0)
		{
			((TextControl)_status).Text = Loc.T("data.setall.none");
			return;
		}
		double[] extent = null;
		foreach (string path in paths)
		{
			if (_dataInfo.TryGetValue(path, out DataFileInfo f) && f.Extent != null)
			{
				extent = (extent == null) ? new double[4] { f.Extent[0], f.Extent[1], f.Extent[2], f.Extent[3] } : new double[4]
				{
					Math.Min(extent[0], f.Extent[0]),
					Math.Max(extent[1], f.Extent[1]),
					Math.Min(extent[2], f.Extent[2]),
					Math.Max(extent[3], f.Extent[3])
				};
			}
		}
		double lat = double.NaN;
		double lon = double.NaN;
		if (LocationParser.TryParse(_r.Job.Place.Position ?? "", out LocationFix fix, out string _, "") && fix != null)
		{
			lat = fix.Lat;
			lon = fix.Lon;
		}
		_naming.TryGetValue(paths[0], out NamedChoice before);
		CrsChooserContext ctx = new CrsChooserContext(paths.Select((string x) => Path.GetFileName(x)).ToList(), extent, lat, lon, before?.Crs ?? "", HeightsChoice.IndexOf(before?.VerticalUnit, before?.Vertical));
		CrsChooserResult answer = new CrsChooserDialog(ctx).ShowModal((Control)(object)this);
		if (answer == null)
		{
			return;
		}
		if (answer.Exit)
		{
			Finish(WizardAction.Close);
			return;
		}
		if (answer.Crs.Length == 0 || !CrsNaming.TryCheck(answer.Crs, out string id, out string name, out string problem))
		{
			((TextControl)_status).Text = Loc.F("data.crs.unknown", answer.Crs);
			return;
		}
		InvalidateAudit();
		foreach (string path in paths)
		{
			_naming[path] = new NamedChoice(id, answer.Vertical, answer.VerticalUnit);
		}
		((TextControl)_status).Text = Loc.F("data.crs.named", paths.Count, id + " " + name);
		RefreshDataSummary();
		ScheduleAudit();
		Changed();
	}

	/// <summary>The paths of the files that still need a coordinate system.</summary>
	private List<string> PathsNeedingCrs()
	{
		return _lastLines.Where((DataLine l) => l.Status == DataLineStatus.NeedsCrs).Select((DataLine l) => l.Path).ToList();
	}

	/// <summary>Files of several coordinate systems cannot make one terrain: keeps the files of the system of this file and takes the others out of the list (FixZ).</summary>
	private void KeepSystemOf(string path)
	{
		List<DataFileInfo> all = new List<DataFileInfo>();
		foreach (IListItem item in (Collection<IListItem>)(object)((ListControl)_files).Items)
		{
			string key = KeyOf(item);
			if (_dataInfo.TryGetValue(key, out DataFileInfo value))
			{
				all.Add(_naming.TryGetValue(key, out NamedChoice named) && named.Crs.Length > 0 ? DataFileFacts.WithNamedCrs(value, named.Crs) : value);
			}
		}
		IReadOnlyList<SystemGroup> groups = DataLines.SystemGroups(all);
		SystemGroup keep = groups.FirstOrDefault((SystemGroup g) => g.Paths.Contains(path));
		if (keep == null)
		{
			return;
		}
		HashSet<string> drop = new HashSet<string>(groups.Where((SystemGroup g) => g != keep).SelectMany((SystemGroup g) => g.Paths), StringComparer.Ordinal);
		InvalidateAudit();
		for (int i = ((Collection<IListItem>)(object)((ListControl)_files).Items).Count - 1; i >= 0; i--)
		{
			if (drop.Contains(KeyOf(((Collection<IListItem>)(object)((ListControl)_files).Items)[i])))
			{
				((Collection<IListItem>)(object)((ListControl)_files).Items).RemoveAt(i);
			}
		}
		((TextControl)_status).Text = Loc.F("data.keep.done", keep.Paths.Count, keep.Crs, drop.Count);
		RefreshMapHint();
		RefreshDataSummary();
		ScheduleAudit();
		Changed();
	}

	/// <summary>Takes one file out of the list (the file itself is not touched).</summary>
	private void RemoveFromData(string path)
	{
		InvalidateAudit();
		for (int i = ((Collection<IListItem>)(object)((ListControl)_files).Items).Count - 1; i >= 0; i--)
		{
			if (KeyOf(((Collection<IListItem>)(object)((ListControl)_files).Items)[i]) == path)
			{
				((Collection<IListItem>)(object)((ListControl)_files).Items).RemoveAt(i);
			}
		}
		for (int i = ((Collection<IListItem>)(object)((ListControl)_photos).Items).Count - 1; i >= 0; i--)
		{
			if (((Collection<IListItem>)(object)((ListControl)_photos).Items)[i].Text == path)
			{
				((Collection<IListItem>)(object)((ListControl)_photos).Items).RemoveAt(i);
			}
		}
		_unusable.RemoveAll((DataFileInfo u) => u.Path == path);
		_notices.RemoveAll((IntakeNote n) => PathKey.Same(n.Subject, path));
		_naming.Remove(path);
		RefreshMapHint();
		RefreshDataSummary();
		ScheduleAudit();
		Changed();
	}

	/// <summary>Wires one data list: its buttons act on the wizard (FixZ).</summary>
	private void WireDataList(DataListView view)
	{
		view.SetCrsRequested = delegate(string path)
		{
			ChooseCrs(new List<string> { path });
		};
		view.SetAllRequested = delegate
		{
			ChooseCrs(PathsNeedingCrs());
		};
		view.KeepSystemRequested = KeepSystemOf;
		view.RemoveRequested = RemoveFromData;
		view.FindDataRequested = delegate
		{
			Finish(WizardAction.FindData);
		};
	}

	private void RefreshDataSummary()
	{
		List<DataFileInfo> list = new List<DataFileInfo>();
		foreach (IListItem item in (Collection<IListItem>)(object)((ListControl)_files).Items)
		{
			string text = KeyOf(item);
			list.Add(_dataInfo.TryGetValue(text, out DataFileInfo value) ? value : new DataFileInfo
			{
				Path = text,
				Kind = DataKind.Elevation
			});
		}
		foreach (IListItem item2 in (Collection<IListItem>)(object)((ListControl)_photos).Items)
		{
			list.Add(new DataFileInfo
			{
				Path = item2.Text,
				Kind = DataKind.Photo
			});
		}
		list.AddRange(_unusable);
		// the coordinate system the person named is applied to the facts of the file (FixZ): the line no longer "needs" one
		for (int k = 0; k < list.Count; k++)
		{
			if (_naming.TryGetValue(list[k].Path, out NamedChoice named) && named.Crs.Length > 0)
			{
				list[k] = DataFileFacts.WithNamedCrs(list[k], named.Crs);
			}
		}
		DataSummaryResult dataSummaryResult = DataSummary.Build(list, Loc.French);
		// one line for every file added, and the sentence that counts them is counted from those lines (FixZ)
		List<DataLine> lines = DataLines.Build(list, Loc.French, _r.Job.Points.Classes).ToList();
		// what the last Add said about the folders and files that gave no line of their own (fix round AF)
		lines.AddRange(_notices.Select(DataIntake.NoteLine));
		DataLineSummary lineSummary = DataLines.Summarise(lines, Loc.French);
		string mixed = DataLines.MixedText(DataLines.SystemGroups(list), Loc.French);
		_lastLines = lines;
		_lastSummary = lineSummary;
		_dataListQuick.Update(lines, lineSummary, mixed);
		_dataListData.Update(lines, lineSummary, mixed);
		((TextControl)_dropInfo).Text = (lines.Count == 0) ? dataSummaryResult.ToText() : lineSummary.Headline;
		if (((ListControl)_files).SelectedIndex >= 0)
		{
			ShowSidecar();
		}
		bool plain = lineSummary.Cannot + lineSummary.NeedsCrs + lineSummary.Skipped + lineSummary.Checking + lineSummary.Stopped == 0 && _notices.Count == 0;
		((TextControl)_quickSummary).Text = (list.Count == 0 && _notices.Count == 0) ? Loc.T("quick.nodata") : ((plain && dataSummaryResult.Headline.Count > 0) ? dataSummaryResult.Headline[0] : lineSummary.Headline);
		FillCheckFallback(lines);
		RefreshFirstRun();
		RefreshFindData();
		UpdateBuildState();
	}

	public void AddInput(string path, bool forcePhoto = false)
	{
		_ingestQueue.Enqueue((path, forcePhoto));
		if (!_ingestBusy)
		{
			StartNextIngest();
			return;
		}
		((TextControl)_ingestText).Text = Loc.F("ingest.pending", _ingestQueue.Pending);
	}

	private void SetIngestUi(bool on, string text = "", double fraction = 0.0)
	{
		ProgressBar ingestBar = _ingestBar;
		Label ingestText = _ingestText;
		bool flag2 = (((Control)_ingestCancel).Visible = on);
		bool visible = (((Control)ingestText).Visible = flag2);
		((Control)ingestBar).Visible = visible;
		if (on)
		{
			_ingestBar.Value = Math.Max(0, Math.Min(100, (int)(fraction * 100.0)));
			((TextControl)_ingestText).Text = text;
		}
		((Control)_quickCancel).Visible = on || (((Control)_quickCancel).Visible && (_statusPending > 0 || AuditRunning));
	}

	private void UpdateWorkRow()
	{
		if (_closed)
		{
			return;
		}
		string text = "";
		double num = 0.0;
		bool flag = false;
		if (!_ingestBusy)
		{
			if (_statusPending > 0)
			{
				flag = true;
				int num2 = Math.Max(1, _statusTotal);
				num = (double)(num2 - _statusPending) / (double)num2;
				text = Loc.F("work.checking.files", num2 - _statusPending, num2);
			}
			else if (AuditRunning)
			{
				flag = true;
				num = _auditOp.Fraction;
				text = ((_auditOp.ProgressText.Length > 0) ? _auditOp.ProgressText : Loc.T("audit.line.running"));
			}
			ProgressBar ingestBar = _ingestBar;
			Label ingestText = _ingestText;
			bool flag3 = (((Control)_ingestCancel).Visible = flag);
			bool visible = (((Control)ingestText).Visible = flag3);
			((Control)ingestBar).Visible = visible;
			if (flag)
			{
				_ingestBar.Value = Math.Max(0, Math.Min(100, (int)(num * 100.0)));
				((TextControl)_ingestText).Text = text;
			}
			((Control)_quickCancel).Visible = flag;
			UpdateAuditLines();
			UpdateBuildState();
		}
	}

	private void CancelBackground()
	{
		_ingestQueue.Clear();
		_ingestOp.Cancel();
		SetIngestUi(on: false);
		if (_statusCts != null)
		{
			try
			{
				_statusCts.Cancel();
			}
			catch (ObjectDisposedException)
			{
				_statusCts = null;
			}
			_statusGen++;
		}
		if (_statusPending > 0)
		{
			for (int i = 0; i < ((Collection<IListItem>)(object)((ListControl)_files).Items).Count; i++)
			{
				string text = KeyOf(((Collection<IListItem>)(object)((ListControl)_files).Items)[i]);
				if (!_fileStatus.ContainsKey(text))
				{
					_fileStatus[text] = new FileStatus("INFO", Loc.T("work.cancelled"), "", "", "");
					if (!_dataInfo.ContainsKey(text))
					{
						// the line must not say "Checking..." for ever after Esc (fix round AF)
						_dataInfo[text] = new DataFileInfo
						{
							Path = text,
							Kind = DataIntake.GuessKind(text),
							NotChecked = true
						};
					}
					((Collection<IListItem>)(object)((ListControl)_files).Items).RemoveAt(i);
					((Collection<IListItem>)(object)((ListControl)_files).Items).Insert(i, (IListItem)(object)DescribeFile(text));
				}
			}
		}
		_statusPending = 0;
		_statusTotal = 0;
		CancelAudit(say: false);
		((TextControl)_status).Text = Loc.T("work.cancelled");
		UpdateWorkRow();
	}

	private void CancelIngest()
	{
		_ingestQueue.Clear();
		_ingestOp.Cancel();
	}

	private void StartNextIngest()
	{
		if (!_ingestQueue.TryBegin(out (string path, bool photo) tuple))
		{
			if (!_ingestQueue.Busy)
			{
				SetIngestUi(on: false);
				UpdateWorkRow();
			}
			return;
		}
		string path = tuple.path;
		bool photo = tuple.photo;
		InvalidateAudit();
		string name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar));
		// visible feedback at once: "Reading 11 files..." for several inputs, the name of the one being read otherwise (FixZ)
		SetIngestUi(on: true, (_ingestQueue.Pending > 0) ? Loc.F("data.reading", _ingestQueue.Pending + 1) : (Loc.T("ingest.reading") + ": " + name));
		StartWork(_ingestOp, path, delegate(AsyncTicket t)
		{
			AsyncTicket t2 = t;
			UiProgress progress = new UiProgress(delegate(IngestProgress p)
			{
				if (_closed || t2.Token.IsCancellationRequested)
				{
					return;
				}
				if (p.Stage == "found")
				{
					SetIngestUi(on: true, Loc.F("data.reading", p.Item), p.Fraction);
					return;
				}
				SetIngestUi(on: true, $"{Loc.T("ingest." + ((p.Stage == "hashing the archive") ? "hashing" : p.Stage))}: {name} - {Path.GetFileName(p.Item)}", p.Fraction);
			});
			PartialIngest read = DataIntake.ExpandKeepingPartial(new string[1] { path }, null, progress, t2.Token);
			if (read.Cancelled)
			{
				// the person pressed Esc or Cancel in the middle of the reading: what was read stays in the list, with a line that says how much (fix round AF; the files before it were dropped without a word)
				Application.Instance.AsyncInvoke((Action)delegate
				{
					if (!_closed)
					{
						ApplyIngest(path, read, photo, checkFiles: false);
					}
				});
				throw new OperationCanceledException();
			}
			return read;
		}, delegate(PartialIngest res)
		{
			// whatever showing the result does, the next input is read afterwards and the "busy" flag is let go (FixZ: an exception here used to leave it set for ever)
			_ingestQueue.Complete(delegate
			{
				ApplyIngest(path, res, photo, checkFiles: true);
			}, delegate(Exception ex)
			{
				((TextControl)_status).Text = (ex is TerraException te) ? te.Msg.ToString() : Loc.F("data.intake.failed", PlainReason.Of(ex));
				try
				{
					RefreshDataSummary();
				}
				catch (Exception)
				{
				}
			});
			StartNextIngest();
		}, delegate(string msg)
		{
			((TextControl)_status).Text = Loc.F("intake.failed", name, msg) + " " + Loc.T("intake.failed.next");
			_ingestQueue.Release();
			StartNextIngest();
		});
	}

	private void ApplyIngest(string input, PartialIngest read, bool forcePhoto, bool checkFiles)
	{
		IngestResult r = read.Result;
		List<string> list = new List<string>();
		// a file whose check was stopped is not "already there": adding it again checks it (the line says so)
		HashSet<string> haveData = new HashSet<string>(((IEnumerable<IListItem>)((ListControl)_files).Items).Where((IListItem i) => !(_dataInfo.TryGetValue(KeyOf(i), out DataFileInfo known) && known.NotChecked)).Select((IListItem i) => PathKey.Normalize(KeyOf(i))), StringComparer.Ordinal);
		HashSet<string> havePhotos = new HashSet<string>(((IEnumerable<IListItem>)((ListControl)_photos).Items).Select((IListItem i) => PathKey.Normalize(i.Text)), StringComparer.Ordinal);
		// what is new, what was there already (said in a notice, not dropped in silence), what stops the reading (fix round AF)
		IntakePlan plan = DataIntake.Plan(new string[1] { input }, read, (string p) => haveData.Contains(PathKey.Normalize(p)), (string p) => havePhotos.Contains(PathKey.Normalize(p)), forcePhoto, Loc.French);
		foreach (IngestItem it in plan.Data)
		{
			list.Add(it.Path);
			AddFile(it.Path);
			if (!checkFiles)
			{
				// stopped before the check: the line says "Not checked", not "Checking..." for ever
				_dataInfo[it.Path] = new DataFileInfo
				{
					Path = it.Path,
					Kind = (it.Kind == InputKind.PointCloud) ? DataKind.PointCloud : DataKind.Elevation,
					NotChecked = true
				};
			}
			if (it.Origin != it.Path && it.Origin.Length > 0)
			{
				_origins[it.Path] = it.Origin;
			}
		}
		foreach (IngestItem it in plan.Photos)
		{
			((ListControl)_photos).Items.Add(it.Path);
			if (it.Origin != it.Path && it.Origin.Length > 0)
			{
				_origins[it.Path] = it.Origin;
			}
		}
		foreach (IntakeNote note in plan.Notes)
		{
			_notices.RemoveAll((IntakeNote n) => n.Kind == note.Kind && n.Subject == note.Subject);
			_notices.Add(note);
		}
		while (_notices.Count > 20)
		{
			_notices.RemoveAt(0);
		}
		// every other file gets its line too: the ones that cannot be used (with the reason), map layers and documents (skipped), companion files (FixZ)
		foreach (IngestItem item in r.Items.Where((IngestItem x) => x.Kind != InputKind.Elevation && x.Kind != InputKind.PointCloud && x.Kind != InputKind.Photo))
		{
			DataFileInfo d = DataFileFacts.Describe(item, null);
			int at = _unusable.FindIndex((DataFileInfo u) => u.Path == d.Path);
			if (at < 0)
			{
				_unusable.Add(d);
			}
			else
			{
				_unusable[at] = d;
			}
		}
		((TextControl)_techInfo).Text = string.Join("\n", from x in Ingest.Inventory(r)
			select $"{x.Status}  {x.Name}: {x.Evidence}");
		RefreshDataSummary();
		if (plan.Notes.Count > 0)
		{
			((TextControl)_status).Text = string.Join(" ", plan.Notes.Select((IntakeNote n) => n.Text));
		}
		if (checkFiles)
		{
			if (list.Count == 0)
			{
				ScheduleAudit();
			}
			CheckStatuses(list);
		}
		Changed();
	}

	private void CollectData(Job j)
	{
		Dictionary<string, JobSource> dictionary = (from x in j.Sources
			group x by x.Path).ToDictionary((IGrouping<string, JobSource> g) => g.Key, (IGrouping<string, JobSource> g) => g.First());
		Dictionary<string, JobImage> dictionary2 = (from x in j.Images
			group x by x.Path).ToDictionary((IGrouping<string, JobImage> g) => g.Key, (IGrouping<string, JobImage> g) => g.First());
		j.Sources.Clear();
		foreach (IListItem item in (Collection<IListItem>)(object)((ListControl)_files).Items)
		{
			string text = KeyOf(item);
			JobSource value;
			JobSource jobSource = (dictionary.TryGetValue(text, out value) ? value : new JobSource
			{
				Path = text
			});
			jobSource.Origin = (_origins.TryGetValue(text, out string value2) ? value2 : "");
			j.Sources.Add(jobSource);
		}
		// what the person named for the files that state no coordinate system goes into the job, so the audit, the build and the report read them the same way (FixZ)
		CrsNaming.Merge(j, _naming);
		j.Images.Clear();
		foreach (IListItem item2 in (Collection<IListItem>)(object)((ListControl)_photos).Items)
		{
			JobImage value3;
			JobImage jobImage = (dictionary2.TryGetValue(item2.Text, out value3) ? value3 : new JobImage
			{
				Path = item2.Text
			});
			jobImage.Origin = (_origins.TryGetValue(item2.Text, out string value4) ? value4 : "");
			jobImage.Bounds = (_photoBounds.TryGetValue(item2.Text, out double[] value5) ? value5 : null);
			jobImage.FitToArea = _photoFit.TryGetValue(item2.Text, out var value6) && value6;
			j.Images.Add(jobImage);
		}
		if (_auditRows.Count > 0)
		{
			j.Acknowledged = (from r in _auditRows
				where r.Ack == true && r.Item.Status == "WARN"
				select r.Id).Distinct().Concat(HandledReportLines()).ToList();
		}
	}

	private void InvalidateAudit()
	{
		if (!_loading && (_auditRows.Count != 0 || _r.Job.Acknowledged.Count != 0 || !(_r.Audit == null) || AuditRunning))
		{
			CancelAudit(say: false);
			_auditList.Clear();
			_auditListQuick.Clear();
			_handled.Clear();
			_r.Audit = null;
			_r.Job.Acknowledged.Clear();
			_auditStale = true;
			UpdateAuditLines();
			UpdateBuildState();
		}
	}

	private void ScheduleAudit()
	{
		if (!_closed && !_loading && AuditStarter != null && ((Collection<IListItem>)(object)((ListControl)_files).Items).Count != 0 && (!(_r.Audit != null) || _auditStale))
		{
			_auditTimer.Stop();
			_auditTimer.Start();
		}
	}

	private void FillAudit(AuditReport rep)
	{
		Func<AuditItem, bool> isAcknowledged = (AuditItem i) => _r.Job.Acknowledged.Contains(i.Id) || _r.Job.Acknowledged.Contains(i.Id + ":" + i.Name) || (_handled.IsHandled(i.Id) && i.Status == "WARN");
		_auditList.Fill(rep.Items, _r.Job.Audit.WarnPolicy, isAcknowledged, _handled);
		_auditListQuick.Fill(rep.Items, _r.Job.Audit.WarnPolicy, isAcknowledged, _handled);
		_auditStale = false;
		UpdateAuditLines();
		((TextControl)_status).Text = AuditLineText();
		OnTilesChanged(rep.Tiles);
	}

	private (int blocks, int warns, int checks) AuditCounts()
	{
		IReadOnlyList<AuditItem> readOnlyList = _r.Audit?.Items;
		if (readOnlyList == null)
		{
			return (blocks: 0, warns: 0, checks: 0);
		}
		return (blocks: readOnlyList.Count((AuditItem i) => i.Status == "BLOCK"), warns: readOnlyList.Count((AuditItem i) => i.Status == "WARN"), checks: AuditPlain.CheckCount(readOnlyList.Select((AuditItem i) => i.Id)));
	}

	private string AuditLineText()
	{
		if (AuditRunning)
		{
			if (_auditOp.ProgressText.Length <= 0)
			{
				return Loc.T("audit.line.running");
			}
			return _auditOp.ProgressText;
		}
		if (_r.Audit == null)
		{
			if (((Collection<IListItem>)(object)((ListControl)_files).Items).Count != 0)
			{
				if (_statusPending <= 0)
				{
					return Loc.T("audit.line.none");
				}
				return Loc.T("audit.line.running");
			}
			// files were added but none is usable data: say what they are instead of "add your data" (FixZ)
			if (_lastLines.Count > 0)
			{
				return _lastSummary.Headline;
			}
			return Loc.T("audit.line.nodata");
		}
		var (blocks, warns, checks) = AuditCounts();
		return AuditPlain.Line(blocks, warns, checks, Loc.French);
	}

	private void UpdateAuditLines()
	{
		//IL_008d: Unknown result type (might be due to invalid IL or missing references)
		string text = AuditLineText();
		(int blocks, int warns, int checks) tuple = AuditCounts();
		int item = tuple.blocks;
		int item2 = tuple.warns;
		int num = ((_r.Audit == null) ? Accessibility.Palette.HintText : ((item > 0) ? Accessibility.Palette.Block : ((item2 > 0) ? Accessibility.Palette.Warn : Accessibility.Palette.Pass)));
		((TextControl)_auditText).Text = text;
		((TextControl)_quickAuditText).Text = text;
		Label[] array = (Label[])(object)new Label[2] { _auditDot, _quickDot };
		for (int i = 0; i < array.Length; i++)
		{
			((TextControl)array[i]).TextColor = Color.FromArgb(num);
		}
	}

	private void StartAudit(Action<bool>? then = null)
	{
		if (AuditStarter == null || ((Collection<IListItem>)(object)((ListControl)_files).Items).Count == 0 || _closed)
		{
			then?.Invoke(obj: false);
			return;
		}
		if (then != null)
		{
			_auditWaiters.Add(then);
		}
		if (AuditRunning)
		{
			return;
		}
		if (!Collect())
		{
			FlushAuditWaiters(ok: false);
			return;
		}
		Job job = Job.FromJson(_r.Job.ToJson());
		string key = AsyncKeys.ForAudit(job);
		_ = job.Sources.Count;
		Func<Action<int, int>, Action<double>, CancellationToken, AuditReport?> work;
		try
		{
			work = AuditStarter(job);
		}
		catch (Exception ex) when (((ex is TerraException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			((TextControl)_status).Text = ((ex is TerraException ex2) ? ex2.Msg.ToString() : ex.Message);
			FlushAuditWaiters(ok: false);
			return;
		}
		_auditTimer.Stop();
		StartWork<AuditReport>(_auditOp, key, delegate(AsyncTicket t)
		{
			AsyncTicket t2 = t;
			return work(delegate(int done, int n)
			{
				string text = Loc.F("work.reading", n, Math.Min(n, done + 1), n);
				double f = ((n == 0) ? 0.0 : ((double)done / (double)n));
				Application.Instance.AsyncInvoke((Action)delegate
				{
					if (!_closed && _auditOp.Report(t2, text, f))
					{
						UpdateWorkRow();
					}
				});
			}, delegate(double indexFraction)
			{
				// the first reading of a large JPEG 2000 raster: "Reading the JPEG 2000 index: N %" in the work row; Cancel and Esc end the token that the reading polls
				string indexText = Loc.F("work.jp2index", ((int)(indexFraction * 100.0)).ToString(System.Globalization.CultureInfo.InvariantCulture));
				Application.Instance.AsyncInvoke((Action)delegate
				{
					if (!_closed && _auditOp.Report(t2, indexText, indexFraction))
					{
						UpdateWorkRow();
					}
				});
			}, t2.Token);
			}, delegate(AuditReport rep)
		{
			OnAuditDone(rep, key);
		}, delegate(string msg)
		{
			((TextControl)_status).Text = msg;
			UpdateWorkRow();
			FlushAuditWaiters(ok: false);
		});
		UpdateWorkRow();
	}

	private void OnAuditDone(AuditReport? rep, string key)
	{
		if (rep == null)
		{
			((TextControl)_status).Text = Loc.T("audit.none");
			UpdateWorkRow();
			FlushAuditWaiters(ok: false);
		}
		else if (Collect() && AsyncKeys.ForAudit(_r.Job) != key)
		{
			UpdateWorkRow();
			FlushAuditWaiters(ok: false);
			ScheduleAudit();
		}
		else
		{
			_r.Audit = rep;
			FillAudit(rep);
			UpdateWorkRow();
			FlushAuditWaiters(ok: true);
		}
	}

	private void FlushAuditWaiters(bool ok)
	{
		List<Action<bool>> list = _auditWaiters.ToList();
		_auditWaiters.Clear();
		foreach (Action<bool> item in list)
		{
			item(ok);
		}
	}

	private void CancelAudit(bool say)
	{
		bool auditRunning = AuditRunning;
		_auditTimer.Stop();
		_auditOp.Cancel();
		if (auditRunning || _auditWaiters.Count > 0)
		{
			FlushAuditWaiters(ok: false);
		}
		if (say)
		{
			((TextControl)_status).Text = Loc.T("work.cancelled");
		}
		UpdateWorkRow();
	}

	private void ApplyRowFix(AuditRow r)
	{
		if (!AuditFixes.TryGet(r.Id, out (string, string[]) fix))
		{
			((TextControl)_status).Text = Loc.T("audit.fix.nothing");
		}
		else
		{
			if (!Collect())
			{
				return;
			}
			if (!JobOptions.TryApply(_r.Job, fix.Item2, out string error))
			{
				((TextControl)_status).Text = Loc.F("audit.fix.failed", error);
				return;
			}
			LoadAll(_r.Job);
			_handled.Mark(r.Id);
			_auditList.SetAcknowledged(tick: true, r.Id);
			string said = Loc.F("audit.fix.applied", Loc.T(fix.Item1) + " (" + string.Join(", ", fix.Item2) + ")");
			_auditStale = true;
			StartAudit(delegate(bool ok)
			{
				if (ok)
				{
					((TextControl)_status).Text = said;
				}
				Changed();
			});
		}
	}

	private IEnumerable<string> HandledReportLines()
	{
		HashSet<string> live = new HashSet<string>(from r in _auditRows
			where r.Item.Status != "PASS"
			select r.Id);
		return from l in _handled.ReportLines()
			where live.Any((string id) => l.StartsWith(id + ":", StringComparison.Ordinal))
			select l;
	}

	public void ShowAudit(AuditReport? rep)
	{
		if (!(rep == null))
		{
			_r.Audit = rep;
			FillAudit(rep);
		}
	}

	private Scrollable Page(int screen, params Control?[] items)
	{
		Scrollable val = FormLayout.Scroll((Control)(object)FormLayout.Stack(items));
		_scrolls[screen] = val;
		return val;
	}

	private Expander SectionExp(StepId step, StepSection sec, Func<Control> content, bool expanded)
	{
		Expander val = Exp(sec.Title(Loc.French), expanded, content);
		_sectionStart[(step, sec.Id)] = val;
		return val;
	}

	private Control BuildDataScreen()
	{
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Expected O, but got Unknown
		//IL_0025: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Expected O, but got Unknown
		//IL_0054: Unknown result type (might be due to invalid IL or missing references)
		//IL_005a: Expected O, but got Unknown
		//IL_005a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Expected O, but got Unknown
		//IL_00fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0103: Expected O, but got Unknown
		//IL_0107: Unknown result type (might be due to invalid IL or missing references)
		//IL_012b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0131: Expected O, but got Unknown
		//IL_013f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0145: Expected O, but got Unknown
		//IL_0145: Unknown result type (might be due to invalid IL or missing references)
		//IL_014f: Expected O, but got Unknown
		StepInfo data = WizardModel.Step(StepId.Data);
		TableLayout val = new TableLayout();
		val.Spacing = new Size(10, 0);
		val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[2]
		{
			new TableCell(BuildFilesBlock(), true),
			new TableCell(BuildAreaBlock(), true)
		}));
		TableLayout val2 = val;
		StepSection filesSec = Sec("Files");
		StepSection photosSec = Sec("Photos");
		StepSection checkSec = Sec("Check");
		Expander val3 = SectionExp(StepId.Data, filesSec, () => (Control)(object)FormLayout.Column(SettingsOfSection(filesSec)), expanded: false);
		Expander val4 = SectionExp(StepId.Data, photosSec, () => (Control)(object)FormLayout.Column(BuildPhotosBlock(), SettingsOfSection(photosSec)), expanded: false);
		Expander val5 = SectionExp(StepId.Data, checkSec, () => (Control)(object)FormLayout.Column((Control)Hint("check.hint"), SettingsOfSection(checkSec)), expanded: false);
		Control val6 = BuildExtras();
		Control val7 = BuildExactNumbers();
		val = new TableLayout();
		val.Spacing = new Size(6, 0);
		val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[2]
		{
			new TableCell((Control)(object)Hint("step.data.hint"), true),
			new TableCell((Control)(object)HelpButton("tab.data"), false)
		}));
		TableLayout val8 = val;
		Scrollable obj = Page(1, (Control)val8, (Control)val2, val6, val7, (Control)val4, (Control)val5, (Control)val3);
		((Control)obj).AllowDrop = true;
		((Control)obj).DragEnter += delegate(object? _, DragEventArgs e)
		{
			if (e.Data.ContainsUris)
			{
				e.Effects = (DragEffects)1;
			}
		};
		((Control)obj).DragDrop += delegate(object? _, DragEventArgs e)
		{
			if (e.Data.ContainsUris)
			{
				Uri[] uris = e.Data.Uris;
				foreach (Uri uri in uris)
				{
					if (uri.IsFile)
					{
						AddInput(uri.LocalPath);
					}
				}
			}
		};
		return (Control)(object)obj;
		StepSection Sec(string id)
		{
			string id2 = id;
			return data.Sections.Single((StepSection s) => s.Id == id2);
		}
	}

	private Control BuildModelScreen()
	{
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Expected O, but got Unknown
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Expected O, but got Unknown
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_004d: Expected O, but got Unknown
		//IL_004d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0057: Expected O, but got Unknown
		List<Control> list = new List<Control>();
		TableLayout val = new TableLayout();
		val.Spacing = new Size(6, 0);
		val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[2]
		{
			new TableCell((Control)(object)Hint("step.model.hint"), true),
			new TableCell((Control)(object)HelpButton("tab.surface"), false)
		}));
		list.Add((Control)(object)val);
		List<Control> list2 = list;
		foreach (StepSection section in WizardModel.Step(StepId.Model).Sections)
		{
			StepSection s = section;
			list2.Add((Control)(object)SectionExp(StepId.Model, s, () => (Control)(object)FormLayout.Column((Control)Hint("model.sec." + s.Id.ToLowerInvariant()), SettingsOfSection(s)), s.Id == "Surface"));
		}
		return (Control)(object)Page(2, list2.ToArray());
	}

	private Control BuildBuildScreen()
	{
		//IL_00a5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bf: Expected O, but got Unknown
		//IL_00d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_0101: Expected O, but got Unknown
		//IL_0119: Unknown result type (might be due to invalid IL or missing references)
		//IL_011e: Unknown result type (might be due to invalid IL or missing references)
		//IL_012e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0134: Unknown result type (might be due to invalid IL or missing references)
		//IL_013e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0144: Unknown result type (might be due to invalid IL or missing references)
		//IL_014e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0169: Expected O, but got Unknown
		//IL_0181: Unknown result type (might be due to invalid IL or missing references)
		//IL_0186: Unknown result type (might be due to invalid IL or missing references)
		//IL_0196: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ab: Expected O, but got Unknown
		//IL_0233: Unknown result type (might be due to invalid IL or missing references)
		//IL_023a: Expected O, but got Unknown
		//IL_023e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0262: Unknown result type (might be due to invalid IL or missing references)
		//IL_0268: Expected O, but got Unknown
		//IL_0276: Unknown result type (might be due to invalid IL or missing references)
		//IL_027c: Expected O, but got Unknown
		//IL_027c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0286: Expected O, but got Unknown
		StepInfo stepInfo = WizardModel.Step(StepId.Build);
		StepSection sumSec = stepInfo.Sections.Single((StepSection s) => s.Id == "Summary");
		StepSection outSec = stepInfo.Sections.Single((StepSection s) => s.Id == "Output");
		StepSection perfSec = stepInfo.Sections.Single((StepSection s) => s.Id == "Performance");
		Button refine = new Button
		{
			Text = Loc.T("estimate.refine")
		};
		refine.Click += delegate
		{
			if (Collect() && EstimateRefined != null)
			{
				Job snapshot = Job.FromJson(_r.Job.ToJson());
				Func<Job, string> hook = EstimateRefined;
				((TextControl)_est).Text = Loc.T("estimate.measuring");
				((Control)refine).Enabled = false;
				StartWork(_refineOp, AsyncKeys.ForJob(snapshot), (AsyncTicket t) => hook(snapshot), delegate(string text)
				{
					((TextControl)_est).Text = text;
					((Control)refine).Enabled = true;
				}, delegate(string msg)
				{
					((TextControl)_est).Text = msg;
					((Control)refine).Enabled = true;
				});
			}
		};
		Button reset = new Button
		{
			Text = Loc.T("reset.recommended"),
			ToolTip = Loc.T("reset.tip")
		};
		reset.Click += delegate
		{
			ResetToRecommended();
		};
		_stepBuild = new Button
		{
			Text = Loc.T("build"),
			BackgroundColor = Color.FromArgb(Accessibility.Palette.PrimaryButton),
			TextColor = Color.FromArgb(Accessibility.Palette.PrimaryText),
			Font = SystemFonts.Bold((float?)null, (FontDecoration)0)
		};
		_stepBuild.Click += delegate
		{
			BuildNow();
		};
		_stepPreview = new Button
		{
			Text = Loc.T("preview"),
			ToolTip = Loc.T("preview.tip")
		};
		_stepPreview.Click += delegate
		{
			Finish(WizardAction.Preview);
		};
		((Control)_live).ToolTip = Loc.T("live.preview.tip");
		Expander val = SectionExp(StepId.Build, sumSec, delegate
		{
			//IL_0024: Unknown result type (might be due to invalid IL or missing references)
			//IL_002a: Expected O, but got Unknown
			//IL_002d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0051: Unknown result type (might be due to invalid IL or missing references)
			//IL_0057: Expected O, but got Unknown
			//IL_0060: Unknown result type (might be due to invalid IL or missing references)
			//IL_0066: Expected O, but got Unknown
			//IL_0066: Unknown result type (might be due to invalid IL or missing references)
			//IL_0070: Expected O, but got Unknown
			Control[] obj = new Control[11]
			{
				(Control)Header("build.changed"),
				(Control)_summary,
				default(Control),
				default(Control),
				default(Control),
				default(Control),
				default(Control),
				default(Control),
				default(Control),
				default(Control),
				default(Control)
			};
			TableLayout val7 = new TableLayout();
			val7.Spacing = new Size(6, 0);
			val7.Rows.Add(new TableRow((TableCell[])(object)new TableCell[2]
			{
				new TableCell((Control)(object)_differ, true),
				new TableCell((Control)(object)reset, false)
			}));
			obj[2] = (Control)val7;
			obj[3] = (Control)Header("build.estimate");
			obj[4] = (Control)_est;
			obj[5] = FormLayout.Bar((Control)refine, (Control)_live);
			obj[6] = FormLayout.Bar((Control)_stepBuild, (Control)_stepPreview);
			obj[7] = (Control)_buildReason;
			obj[8] = (Control)_progress;
			obj[9] = (Control)Header("build.verify");
			obj[10] = SettingsOfSection(sumSec);
			TableLayout result2 = FormLayout.Column((Control?[])(object)obj);
			Reg("summary", (Control)(object)_summary);
			Reg("estimate", (Control)(object)_est);
			Reg("build", (Control)(object)_stepBuild);
			Reg("verification", (Control)(object)_progress);
			return (Control)(object)result2;
		}, expanded: true);
		Expander val2 = SectionExp(StepId.Build, outSec, delegate
		{
			Label val5 = Hint("build.export.hint");
			Label val6 = Hint("build.report.hint");
			TableLayout result = FormLayout.Column((Control)val5, (Control)val6, SettingsOfSection(outSec));
			Reg("export", (Control)(object)val5);
			Reg("report", (Control)(object)val6);
			return (Control)(object)result;
		}, expanded: false);
		Expander val3 = SectionExp(StepId.Build, perfSec, () => (Control)(object)FormLayout.Column((Control)Hint("build.perf.hint"), SettingsOfSection(perfSec)), expanded: false);
		Control[] array = new Control[4];
		TableLayout val4 = new TableLayout();
		val4.Spacing = new Size(6, 0);
		val4.Rows.Add(new TableRow((TableCell[])(object)new TableCell[2]
		{
			new TableCell((Control)(object)Hint("step.build.hint"), true),
			new TableCell((Control)(object)HelpButton("tab.build"), false)
		}));
		array[0] = (Control)val4;
		array[1] = (Control)val;
		array[2] = (Control)val2;
		array[3] = (Control)val3;
		return (Control)(object)Page(3, (Control?[])(object)array);
	}

	private void RefreshBuildPage()
	{
		if (Collect())
		{
			IReadOnlyList<ChangedSetting> readOnlyList = WizardModel.ChangedSettings(_r.Job);
			((TextControl)_summary).Text = ((readOnlyList.Count == 0) ? Loc.T("build.nochange") : string.Join("\n", readOnlyList.Select((ChangedSetting c) => c.Describe(Loc.French))));
			((TextControl)_differ).Text = WizardModel.DifferSentence(readOnlyList.Count, Loc.French);
			RefreshEstimate();
			UpdateBuildState();
		}
	}

	private void ResetToRecommended()
	{
		if (Collect())
		{
			int num = WizardModel.ResetToDefaults(_r.Job);
			LoadAll(_r.Job);
			((TextControl)_status).Text = Loc.F("reset.done", num);
			Changed();
			if (_screen == 3)
			{
				RefreshBuildPage();
			}
			RefreshQuick();
		}
	}

	private (bool ok, string reason) BuildGate()
	{
		if (((Collection<IListItem>)(object)((ListControl)_files).Items).Count == 0)
		{
			return (ok: false, reason: Loc.T("reason.nodata"));
		}
		if (_aoi == null)
		{
			return (ok: false, reason: Loc.T(_areaStart.NeedsSite ? "reason.choosesite" : "reason.noarea"));
		}
		if (_r.Audit != null && _auditRows.Any((AuditRow r) => r.Status == "BLOCK"))
		{
			return (ok: false, reason: Loc.T("reason.block"));
		}
		if (_ingestBusy || _statusPending > 0)
		{
			return (ok: false, reason: Loc.T("reason.ingest"));
		}
		if (AuditRunning)
		{
			return (ok: false, reason: Loc.T("reason.checking"));
		}
		if (_screen == 0 && _planOp.IsRunning)
		{
			return (ok: false, reason: Loc.T("reason.calculating"));
		}
		if (_screen == 0)
		{
			string text = QuickBlockReason();
			if (text != null)
			{
				return (ok: false, reason: text);
			}
		}
		return (ok: true, reason: "");
	}

	private string? QuickBlockReason()
	{
		if (_quickPlan == null)
		{
			return null;
		}
		if (QuickPlanFor != null && _quickPlan.Estimate == null)
		{
			return Loc.T("reason.calculating");
		}
		if (_quickPlan.Guard.BlocksBuild)
		{
			return Loc.T("reason.toobig");
		}
		GapAssessment? gaps = _quickPlan.Gaps;
		if ((object)gaps != null && gaps.Blocks)
		{
			return Loc.T("reason.gaps");
		}
		return null;
	}

	private void UpdateBuildState()
	{
		if (_closed || _stepBuild == null)
		{
			return;
		}
		(bool ok, string reason) tuple = BuildGate();
		bool item = tuple.ok;
		string item2 = tuple.reason;
		Button[] array = (Button[])(object)new Button[3] { _buildBtn, _stepBuild, _quickBuild };
		foreach (Button val in array)
		{
			if (val != null)
			{
				((Control)val).Enabled = item;
			}
		}
		array = (Button[])(object)new Button[3] { _previewBtn, _stepPreview, _quickPreview };
		foreach (Button val2 in array)
		{
			if (val2 != null)
			{
				((Control)val2).Enabled = item;
			}
		}
		((TextControl)_buildReason).Text = item2;
		((TextControl)_quickReason).Text = item2;
		((Control)_buildReason).Visible = item2.Length > 0;
		((Control)_quickReason).Visible = item2.Length > 0;
	}

	private void BuildNow()
	{
		//IL_0135: Unknown result type (might be due to invalid IL or missing references)
		//IL_013b: Invalid comparison between Unknown and I4
		var (flag, text) = BuildGate();
		if (!flag)
		{
			((TextControl)_status).Text = text;
		}
		else
		{
			if (!Collect())
			{
				return;
			}
			if (_r.Audit == null || _auditStale)
			{
				((TextControl)_status).Text = Loc.T("audit.before.build");
				StartAudit(delegate(bool ok)
				{
					if (ok)
					{
						BuildNow();
					}
					else if (((TextControl)_status).Text == Loc.T("audit.before.build"))
					{
						((TextControl)_status).Text = Loc.T("audit.none");
					}
				});
				return;
			}
			var (num, num2, _) = AuditCounts();
			if (num > 0)
			{
				((TextControl)_status).Text = Loc.T("reason.block");
				if (_auditExp != null)
				{
					_auditExp.Expanded = true;
				}
				ShowScreen(1);
				return;
			}
			if (num2 > 0 && !_auditRows.Where((AuditRow r) => r.Tickable).All((AuditRow r) => r.Ack == true))
			{
				if ((int)MessageBox.Show((Control)(object)this, Loc.F("audit.confirm", num2), Loc.T("audit.confirm.title"), (MessageBoxButtons)2, (MessageBoxType)3, (MessageBoxDefaultButton)0) != 3)
				{
					if (_auditExp != null)
					{
						_auditExp.Expanded = true;
					}
					ShowScreen(1);
					return;
				}
				_auditList.SetAcknowledged(tick: true);
				if (!Collect())
				{
					return;
				}
			}
			if (_screen != 0 || ApplyQuickPlan())
			{
				Finish(WizardAction.Build);
			}
		}
	}

	private void WireEvents()
	{
		_debounce.Elapsed += delegate
		{
			_debounce.Stop();
			if (!_closed)
			{
				RefreshEstimate();
				RefreshQuick();
				if (_screen == 3)
				{
					RefreshBuildPage();
				}
				if (_live.Checked == true && Collect())
				{
					LivePreview?.Invoke(_r.Job);
				}
			}
		};
		_live.CheckedChanged += delegate
		{
			if (!_closed)
			{
				if (_live.Checked == true)
				{
					if (Collect())
					{
						LivePreview?.Invoke(_r.Job);
					}
				}
				else
				{
					CancelLivePreview?.Invoke();
				}
			}
		};
		_auditTimer.Elapsed += delegate
		{
			_auditTimer.Stop();
			if (!_closed)
			{
				if (_ingestBusy || _statusPending > 0)
				{
					_auditTimer.Start();
				}
				else
				{
					StartAudit();
				}
			}
		};
		_auditStale = false;
	}

	private static Control Card(string number, string title, Control content)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_0043: Expected O, but got Unknown
		//IL_0043: Unknown result type (might be due to invalid IL or missing references)
		//IL_0049: Expected O, but got Unknown
		//IL_004c: Unknown result type (might be due to invalid IL or missing references)
		//IL_005c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0067: Unknown result type (might be due to invalid IL or missing references)
		//IL_006d: Expected O, but got Unknown
		//IL_0070: Unknown result type (might be due to invalid IL or missing references)
		//IL_008a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0090: Expected O, but got Unknown
		//IL_0090: Unknown result type (might be due to invalid IL or missing references)
		//IL_009a: Expected O, but got Unknown
		//IL_00aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b0: Expected O, but got Unknown
		//IL_00b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ba: Expected O, but got Unknown
		Label val = new Label
		{
			Text = number + "   " + title,
			Font = SystemFonts.Bold((float?)Accessibility.Scaled(11f), (FontDecoration)0),
			TextColor = Color.FromArgb(Accessibility.Palette.Navy)
		};
		Panel val2 = new Panel();
		val2.Padding = new Padding(10);
		((Control)val2).BackgroundColor = Color.FromArgb(Accessibility.Palette.PanelBackground);
		TableLayout val3 = new TableLayout();
		val3.Spacing = new Size(6, 6);
		val3.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell((Control)(object)val, true)
		}));
		val3.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell(content, true)
		}));
		val2.Content = (Control)(object)val3;
		return (Control)(object)val2;
	}

	private Control BuildQuickScreen()
	{
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_002a: Expected O, but got Unknown
		//IL_002a: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_003f: Unknown result type (might be due to invalid IL or missing references)
		//IL_004f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0066: Expected O, but got Unknown
		//IL_00b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00de: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ef: Expected O, but got Unknown
		//IL_0101: Unknown result type (might be due to invalid IL or missing references)
		//IL_0106: Unknown result type (might be due to invalid IL or missing references)
		//IL_0118: Expected O, but got Unknown
		//IL_012b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0130: Unknown result type (might be due to invalid IL or missing references)
		//IL_0142: Expected O, but got Unknown
		//IL_0156: Unknown result type (might be due to invalid IL or missing references)
		//IL_015b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0170: Expected O, but got Unknown
		//IL_0187: Unknown result type (might be due to invalid IL or missing references)
		//IL_018e: Expected O, but got Unknown
		//IL_0192: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b8: Expected O, but got Unknown
		//IL_01c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c7: Expected O, but got Unknown
		//IL_01d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d6: Expected O, but got Unknown
		//IL_01db: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e1: Expected O, but got Unknown
		//IL_01e1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01eb: Expected O, but got Unknown
		//IL_027f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0284: Unknown result type (might be due to invalid IL or missing references)
		//IL_0294: Unknown result type (might be due to invalid IL or missing references)
		//IL_02aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_02bc: Expected O, but got Unknown
		//IL_02cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e6: Expected O, but got Unknown
		//IL_02f9: Unknown result type (might be due to invalid IL or missing references)
		//IL_02fe: Unknown result type (might be due to invalid IL or missing references)
		//IL_030e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0320: Expected O, but got Unknown
		//IL_03d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_03da: Unknown result type (might be due to invalid IL or missing references)
		//IL_03e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_03f4: Expected O, but got Unknown
		//IL_0474: Unknown result type (might be due to invalid IL or missing references)
		//IL_0479: Unknown result type (might be due to invalid IL or missing references)
		//IL_048b: Unknown result type (might be due to invalid IL or missing references)
		//IL_04a3: Expected O, but got Unknown
		//IL_05b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_05ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_05ca: Unknown result type (might be due to invalid IL or missing references)
		//IL_05df: Expected O, but got Unknown
		//IL_0629: Unknown result type (might be due to invalid IL or missing references)
		//IL_062e: Unknown result type (might be due to invalid IL or missing references)
		//IL_063e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0655: Expected O, but got Unknown
		//IL_06d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_06d8: Expected O, but got Unknown
		//IL_06dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_06fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0702: Expected O, but got Unknown
		//IL_070b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0711: Expected O, but got Unknown
		//IL_0711: Unknown result type (might be due to invalid IL or missing references)
		//IL_071b: Expected O, but got Unknown
		//IL_075d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0764: Expected O, but got Unknown
		//IL_0768: Unknown result type (might be due to invalid IL or missing references)
		//IL_078c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0792: Expected O, but got Unknown
		//IL_07a0: Unknown result type (might be due to invalid IL or missing references)
		//IL_07a6: Expected O, but got Unknown
		//IL_07a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_07b0: Expected O, but got Unknown
		//IL_07ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_07f3: Unknown result type (might be due to invalid IL or missing references)
		//IL_0803: Unknown result type (might be due to invalid IL or missing references)
		//IL_081e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0824: Unknown result type (might be due to invalid IL or missing references)
		//IL_082e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0834: Unknown result type (might be due to invalid IL or missing references)
		//IL_083e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0846: Unknown result type (might be due to invalid IL or missing references)
		//IL_0855: Expected O, but got Unknown
		//IL_087e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0883: Unknown result type (might be due to invalid IL or missing references)
		//IL_0893: Unknown result type (might be due to invalid IL or missing references)
		//IL_08a8: Expected O, but got Unknown
		//IL_08bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_08c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_08d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_08e6: Expected O, but got Unknown
		//IL_08f9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0900: Expected O, but got Unknown
		//IL_0904: Unknown result type (might be due to invalid IL or missing references)
		//IL_093b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0941: Expected O, but got Unknown
		//IL_0946: Unknown result type (might be due to invalid IL or missing references)
		//IL_094c: Expected O, but got Unknown
		//IL_0955: Unknown result type (might be due to invalid IL or missing references)
		//IL_095b: Expected O, but got Unknown
		//IL_0964: Unknown result type (might be due to invalid IL or missing references)
		//IL_096a: Expected O, but got Unknown
		//IL_096a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0974: Expected O, but got Unknown
		//IL_0978: Unknown result type (might be due to invalid IL or missing references)
		//IL_097f: Expected O, but got Unknown
		//IL_0983: Unknown result type (might be due to invalid IL or missing references)
		//IL_099f: Unknown result type (might be due to invalid IL or missing references)
		//IL_09a5: Expected O, but got Unknown
		//IL_09a5: Unknown result type (might be due to invalid IL or missing references)
		//IL_09aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_09b6: Expected O, but got Unknown
		//IL_09c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_09ce: Expected O, but got Unknown
		//IL_09ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_09d8: Expected O, but got Unknown
		Label val = new Label
		{
			Text = FirstRun.Explain(Loc.French),
			Wrap = (WrapMode)1
		};
		Button val2 = new Button
		{
			Text = Loc.T("firstrun.try"),
			ToolTip = Loc.T("firstrun.tip"),
			Font = SystemFonts.Bold((float?)null, (FontDecoration)0)
		};
		val2.Click += delegate
		{
			Finish(WizardAction.Tutorial);
		};
		_firstRunCard = Card("*", Loc.T("firstrun.title"), (Control)(object)FormLayout.Column((Control)val, FormLayout.Bar((Control)val2)));
		Button val3 = new Button
		{
			Text = Loc.T("add.folder.short"),
			Font = SystemFonts.Bold((float?)null, (FontDecoration)0),
			ToolTip = Loc.T("add.folder")
		};
		val3.Click += delegate
		{
			AddFolderDialog();
		};
		Button val4 = new Button
		{
			Text = Loc.T("add.files")
		};
		val4.Click += delegate
		{
			AddFilesDialog();
		};
		Button val5 = new Button
		{
			Text = Loc.T("audit.review")
		};
		val5.Click += delegate
		{
			if (_quickAuditExp != null)
			{
				_quickAuditExp.Expanded = !_quickAuditExp.Expanded;
			}
		};
		Button accept = new Button
		{
			Text = Loc.T("audit.accept.quick")
		};
		accept.Click += delegate
		{
			if (_auditRows.Any((AuditRow r) => r.Status == "BLOCK"))
			{
				((TextControl)_status).Text = Loc.T("audit.accept.block");
			}
			else
			{
				_auditList.SetAcknowledged(tick: true);
				_auditListQuick.SetAcknowledged(tick: true);
				Collect();
				UpdateBuildState();
			}
		};
		TableLayout val6 = new TableLayout();
		val6.Spacing = new Size(6, 0);
		val6.Rows.Add(new TableRow((TableCell[])(object)new TableCell[4]
		{
			new TableCell((Control)(object)_quickDot, false),
			new TableCell((Control)(object)_quickAuditText, true),
			new TableCell((Control)(object)_quickCancel, false),
			new TableCell((Control)(object)val5, false)
		}));
		TableLayout val7 = val6;
		_quickAuditExp = Exp(Loc.T("audit.details"), expanded: false, () => (Control)(object)FormLayout.Column(FormLayout.Bar((Control)accept), (Control)_auditListQuick), bold: false);
		_dataListQuick.ShowHead = false;
		WireDataList(_dataListQuick);
		WireDataList(_dataListData);
		Control val8 = Card("1", Loc.T("quick.card.data"), (Control)(object)FormLayout.Column(FormLayout.Bar((Control)val3, (Control)val4), (Control)MakeFindDataBlock(), (Control)_quickSummary, (Control)_dataListQuick, (Control)val7, (Control)_quickAuditExp));
		Reg("quick-data", (Control)(object)_quickSummary);
		ConfigureMap(_mapQuick);
		Button val9 = new Button
		{
			Text = Loc.T("quick.site.outline"),
			Font = SystemFonts.Bold((float?)null, (FontDecoration)0),
			ToolTip = Loc.T("quick.site.tip")
		};
		val9.Click += delegate
		{
			Finish(WizardAction.PickArea);
		};
		Button val10 = new Button
		{
			Text = Loc.T("area.whole.button")
		};
		val10.Click += delegate
		{
			UseWholeData();
			SetAreaMode(AreaChoice.WholeData);
		};
		Button val11 = new Button
		{
			Text = Loc.T("quick.draw.area"),
			ToolTip = Loc.T("area.draw.hint")
		};
		val11.Click += delegate
		{
			((TextControl)_status).Text = Loc.T("area.draw.hint");
			((Control)_mapQuick).Focus();
		};
		Control val12 = Card("2", Loc.T("quick.card.area"), (Control)(object)FormLayout.Column((Control)_quickSite, (Control)_mapQuick, FormLayout.Bar((Control)val9, (Control)val10, (Control)val11), (Control)_quickAreaSize, (Control)_quickAreaWarn));
		Reg("quick-area", (Control)(object)_mapQuick);
		string[] array = new string[2] { "quick.goal.surface", "quick.goal.solid" };
		foreach (string key in array)
		{
			((Collection<IListItem>)(object)_goalRadio.Items).Add((IListItem)new ListItem
			{
				Text = Loc.T(key),
				Key = key
			});
		}
		_goalRadio.SelectedIndex = 0;
		((TextControl)_contours).Text = Loc.T("quick.goal.contours");
		((TextControl)_photosChk).Text = Loc.T("quick.goal.photos");
		((Control)_photosChk).ToolTip = Loc.T("quick.goal.photos.tip");
		DetailLevel[] array2 = new DetailLevel[3]
		{
			DetailLevel.Fast,
			DetailLevel.Balanced,
			DetailLevel.Exact
		};
		for (int i = 0; i < array2.Length; i++)
		{
			DetailLevel l = array2[i];
			((Collection<IListItem>)(object)_detailRadio.Items).Add((IListItem)new ListItem
			{
				Text = QuickWording.LevelName(l, Loc.French),
				Key = l.ToString()
			});
		}
		_detailRadio.SelectedIndex = 1;
		((Control)_detailRadio).ToolTip = Loc.T("quick.detail.tip");
		_goalRadio.SelectedIndexChanged += delegate
		{
			QuickEdited();
		};
		_detailRadio.SelectedIndexChanged += delegate
		{
			QuickEdited();
		};
		_contours.CheckedChanged += delegate
		{
			QuickEdited();
		};
		_photosChk.CheckedChanged += delegate
		{
			QuickEdited();
		};
		_guardSmaller.Click += delegate
		{
			GuardSmallerArea();
		};
		_guardLower.Click += delegate
		{
			GuardLowerDetail();
		};
		((TextControl)_gapSmaller).Text = Loc.T("quick.gap.smaller");
		((TextControl)_gapKeep).Text = Loc.T("quick.gap.keep");
		_gapSmaller.Click += delegate
		{
			GapSmallerArea();
		};
		_gapKeep.Click += delegate
		{
			GapKeepHoles();
		};
		_quickResetBtn = new Button
		{
			Text = Loc.T("reset.recommended"),
			ToolTip = Loc.T("reset.tip")
		};
		_quickResetBtn.Click += delegate
		{
			ResetToRecommended();
		};
		string title = Loc.T("quick.card.what");
		Control[] obj = new Control[13]
		{
			(Control)_goalRadio,
			(Control)_contours,
			(Control)_photosChk,
			(Control)new Label
			{
				Text = Loc.T("quick.detail.label"),
				Font = SystemFonts.Bold((float?)null, (FontDecoration)0)
			},
			(Control)_detailRadio,
			(Control)_quickAccuracy,
			(Control)_quickScope,
			(Control)_quickNotes,
			(Control)_guardLine,
			FormLayout.Bar((Control)_guardSmaller, (Control)_guardLower),
			(Control)_gapLine,
			FormLayout.Bar((Control)_gapSmaller, (Control)_gapKeep),
			default(Control)
		};
		val6 = new TableLayout();
		val6.Spacing = new Size(6, 0);
		val6.Rows.Add(new TableRow((TableCell[])(object)new TableCell[2]
		{
			new TableCell((Control)(object)_quickDiffer, true),
			new TableCell((Control)(object)_quickResetBtn, false)
		}));
		obj[12] = (Control)val6;
		Control val13 = Card("3", title, (Control)(object)FormLayout.Column((Control?[])(object)obj));
		Reg("quick-goal", (Control)(object)_goalRadio);
		Reg("quick-detail", (Control)(object)_detailRadio);
		Reg("quick-estimate", (Control)(object)_quickAccuracy);
		val6 = new TableLayout();
		val6.Spacing = new Size(6, 0);
		val6.Rows.Add(new TableRow((TableCell[])(object)new TableCell[2]
		{
			new TableCell((Control)(object)Hint("quick.hint"), true),
			new TableCell((Control)(object)HelpButton("wizard"), false)
		}));
		TableLayout val14 = val6;
		Scrollable val15 = FormLayout.Scroll((Control)(object)FormLayout.Stack((Control)val14, _firstRunCard, val8, val12, val13));
		_scrolls[0] = val15;
		_quickBuild = new Button
		{
			Text = Loc.T("build"),
			Font = SystemFonts.Bold((float?)Accessibility.Scaled(12f), (FontDecoration)0),
			BackgroundColor = Color.FromArgb(Accessibility.Palette.PrimaryButton),
			TextColor = Color.FromArgb(Accessibility.Palette.PrimaryText),
			MinimumSize = new Size(150, 36)
		};
		_quickBuild.Click += delegate
		{
			BuildNow();
		};
		Reg("quick-build", (Control)(object)_quickBuild);
		_quickPreview = new Button
		{
			Text = Loc.T("quick.preview"),
			ToolTip = Loc.T("quick.preview.tip")
		};
		_quickPreview.Click += delegate
		{
			ToggleQuickPreview();
		};
		Button val16 = new Button
		{
			Text = Loc.T("quick.customize"),
			ToolTip = Loc.T("quick.customize.tip")
		};
		val16.Click += delegate
		{
			if (_level == WizardLevel.Beginner)
			{
				_level = WizardLevel.Standard;
				ApplyLevel();
				LevelChanged?.Invoke(_level);
			}
			ShowScreen(1);
		};
		val6 = new TableLayout();
		val6.Spacing = new Size(8, 4);
		val6.Rows.Add(new TableRow((TableCell[])(object)new TableCell[4]
		{
			new TableCell((Control)(object)FormLayout.Column((Control)_quickReason, (Control)_previewCaption), true),
			new TableCell((Control)(object)val16, false),
			new TableCell((Control)(object)_quickPreview, false),
			new TableCell((Control)(object)_quickBuild, false)
		}));
		TableLayout val17 = val6;
		val6 = new TableLayout();
		val6.Spacing = new Size(4, 6);
		val6.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell((Control)(object)val15, true)
		})
		{
			ScaleHeight = true
		});
		val6.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell((Control)(object)val17, true)
		}));
		return (Control)(object)val6;
	}

	private void QuickEdited()
	{
		if (!_quickSync && !_loading)
		{
			_quickTouched = true;
			RefreshQuick();
		}
	}

	private QuickChoices QuickChoicesNow()
	{
		QuickGoals goals = QuickDefaults.Goals(_goalRadio.SelectedIndex == 1, _contours.Checked == true, _photosChk.Checked == true && ((Collection<IListItem>)(object)((ListControl)_photos).Items).Count > 0);
		return new QuickChoices(goals, _detailRadio.SelectedIndex switch
		{
			0 => DetailLevel.Fast, 
			2 => DetailLevel.Exact, 
			_ => DetailLevel.Balanced, 
		});
	}

	private void RefreshFirstRun()
	{
		if (_firstRunCard != null)
		{
			_firstRunCard.Visible = ((Collection<IListItem>)(object)((ListControl)_files).Items).Count == 0 && ((Collection<IListItem>)(object)((ListControl)_photos).Items).Count == 0 && _aoi == null;
		}
	}

	private void RefreshQuick(bool force = false)
	{
		if (_closed || _quickBuild == null)
		{
			return;
		}
		((Control)_photosChk).Enabled = ((Collection<IListItem>)(object)((ListControl)_photos).Items).Count > 0;
		if (((Collection<IListItem>)(object)((ListControl)_photos).Items).Count == 0 && _photosChk.Checked == true)
		{
			_quickSync = true;
			try
			{
				_photosChk.Checked = false;
			}
			finally
			{
				_quickSync = false;
			}
		}
		RefreshFindData();
		IReadOnlyList<ChangedSetting> readOnlyList = WizardModel.ChangedSettings(_r.Job);
		((TextControl)_quickDiffer).Text = WizardModel.DifferSentence(readOnlyList.Count, Loc.French);
		((Control)_quickResetBtn).Enabled = readOnlyList.Count > 0;
		UpdateBuildState();
		Label guardLine = _guardLine;
		Button guardSmaller = _guardSmaller;
		bool flag2 = (((Control)_guardLower).Visible = false);
		bool visible = (((Control)guardSmaller).Visible = flag2);
		((Control)guardLine).Visible = visible;
		Label gapLine = _gapLine;
		Button gapSmaller = _gapSmaller;
		flag2 = (((Control)_gapKeep).Visible = false);
		visible = (((Control)gapSmaller).Visible = flag2);
		((Control)gapLine).Visible = visible;
		((TextControl)_quickScope).Text = "";
		if (_aoi == null || ((Collection<IListItem>)(object)((ListControl)_files).Items).Count == 0)
		{
			((TextControl)_quickAccuracy).Text = Loc.T((((Collection<IListItem>)(object)((ListControl)_files).Items).Count == 0) ? "quick.acc.nodata" : "quick.acc.noarea");
			((TextControl)_quickNotes).Text = "";
			_quickPlan = null;
			_planOp.Cancel();
		}
		else
		{
			if (!Collect())
			{
				return;
			}
			QuickChoices choices = QuickChoicesNow();
			Job snap = Job.FromJson(_r.Job.ToJson());
			Func<Job, QuickChoices, (QuickPlan? plan, string problem)> hook = QuickPlanFor;
			AuditReport audit = _r.Audit;
			string text = AsyncKeys.ForPlan(snap, choices.ToString() + "#" + (audit != null));
			if (!force && _planOp.IsFresh(text))
			{
				_planOp.TryGetResult(out (QuickPlan, string) result);
				ShowPlan(result.Item1, result.Item2, choices);
			}
			else if (force || !_planOp.IsRunning || !(_planOp.Key == text))
			{
				((TextControl)_quickAccuracy).Text = Loc.T("quick.acc.calculating");
				((TextControl)_quickNotes).Text = "";
				_quickPlan = null;
				StartWork<(QuickPlan, string)>(_planOp, text, (AsyncTicket t) => ComputePlan(hook, audit, snap, choices), delegate((QuickPlan plan, string problem) r)
				{
					ShowPlan(r.plan, r.problem, choices);
				}, delegate(string msg)
				{
					((TextControl)_quickAccuracy).Text = msg;
					UpdateBuildState();
				});
				UpdateBuildState();
			}
		}
	}

	private static (QuickPlan? plan, string problem) ComputePlan(Func<Job, QuickChoices, (QuickPlan? plan, string problem)>? hook, AuditReport? audit, Job snap, QuickChoices choices)
	{
		QuickPlan quickPlan = null;
		string item = "";
		try
		{
			if (hook != null)
			{
				(quickPlan, item) = hook(snap, choices);
			}
			if (quickPlan == null && audit != null)
			{
				quickPlan = QuickPlanner.PlanFromAudit(audit, snap, choices);
			}
		}
		catch (Exception ex) when (((ex is TerraException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			item = ((ex is TerraException ex2) ? ex2.Msg.ToString() : ex.Message);
			quickPlan = null;
		}
		return (plan: quickPlan, problem: item);
	}

	private void ShowPlan(QuickPlan? plan, string problem, QuickChoices choices)
	{
		//IL_0263: Unknown result type (might be due to invalid IL or missing references)
		if (!choices.Equals(QuickChoicesNow()))
		{
			RefreshQuick();
			return;
		}
		if (plan != null && !_quickTouched)
		{
			QuickChoices quickChoices = QuickDefaults.For(plan.Facts);
			if (quickChoices.Contours != choices.Contours || quickChoices.Photos != choices.Photos)
			{
				_quickSync = true;
				try
				{
					_contours.Checked = quickChoices.Contours;
					_photosChk.Checked = quickChoices.Photos && ((Collection<IListItem>)(object)((ListControl)_photos).Items).Count > 0;
				}
				finally
				{
					_quickSync = false;
				}
				RefreshQuick();
				return;
			}
		}
		_quickPlan = plan;
		if (plan == null)
		{
			((TextControl)_quickAccuracy).Text = ((problem.Length > 0) ? problem : Loc.T("quick.acc.reading"));
			((TextControl)_quickNotes).Text = "";
			UpdateBuildState();
			return;
		}
		((TextControl)_quickAccuracy).Text = plan.Accuracy(Loc.French) + ((plan.Estimate == null) ? ("  " + Loc.T("quick.acc.reading")) : "");
		((TextControl)_quickNotes).Text = string.Join(" ", plan.Recommendation.Notes.Select((QuickNote n) => n.Text(Loc.French)));
		((TextControl)_quickScope).Text = ((plan.Estimate == null) ? "" : plan.Scope(AreaStarts.IsWholeData(_aoi, _tiles), Loc.French));
		GapAssessment gaps = plan.Gaps;
		if ((object)gaps != null && gaps.Action == GapAction.Block)
		{
			((TextControl)_gapLine).Text = gaps.Note.Text(Loc.French);
			((Control)_gapLine).Visible = true;
			((Control)_gapKeep).Visible = true;
			((Control)_gapSmaller).Visible = gaps.SuggestedArea != null;
		}
		if (plan.Guard.Level != 0)
		{
			((TextControl)_guardLine).Text = plan.Guard.Text(Loc.French);
			((TextControl)_guardLine).TextColor = Color.FromArgb((plan.Guard.Level == GuardLevel.Red) ? Accessibility.Palette.Block : Accessibility.Palette.Warn);
			((Control)_guardLine).Visible = true;
			foreach (GuardFix fix in plan.Guard.Fixes)
			{
				Button obj = ((fix.Kind == GuardFixKind.SmallerArea) ? _guardSmaller : _guardLower);
				((TextControl)obj).Text = fix.Label(Loc.French);
				((Control)obj).Visible = true;
			}
			((Control)_guardSmaller).Tag = plan.Guard.Fixes.FirstOrDefault((GuardFix f) => f.Kind == GuardFixKind.SmallerArea);
			((Control)_guardLower).Tag = plan.Guard.Fixes.FirstOrDefault((GuardFix f) => f.Kind == GuardFixKind.LowerDetail);
			((Control)_guardLower).Visible = ((Control)_guardLower).Tag != null;
		}
		UpdateBuildState();
	}

	private void GuardSmallerArea()
	{
		if (_aoi != null && ((Control)_guardSmaller).Tag is GuardFix guardFix)
		{
			GridInfo gridInfo = (from t in _tiles
				where t.LoadError == null
				select t.Grid).FirstOrDefault();
			double step = ((gridInfo.Step > 0.0) ? gridInfo.Step : 0.5);
			Aoi aoi = TooBigGuard.ShrinkArea(_aoi, guardFix.AreaFraction, (gridInfo.Step > 0.0) ? gridInfo.X0 : _aoi.XMin, (gridInfo.Step > 0.0) ? gridInfo.Y0 : _aoi.YMin, step);
			SetAoi(aoi);
			SetAreaMode(AreaChoice.Draw);
			((Control)_mapQuick).Focus();
			((TextControl)_status).Text = Loc.T("guard.smaller.done");
		}
	}

	private void GapSmallerArea()
	{
		Aoi aoi = _quickPlan?.Gaps?.SuggestedArea;
		if (aoi == null)
		{
			((TextControl)_status).Text = Loc.T("quick.gap.smaller.none");
			return;
		}
		SetAoi(aoi);
		SetAreaMode(AreaChoice.Draw);
		((Control)_mapQuick).Focus();
		((TextControl)_status).Text = Loc.T("quick.gap.smaller.done");
	}

	private void GapKeepHoles()
	{
		_quickSync = true;
		try
		{
			_detailRadio.SelectedIndex = 2;
			if (_goalRadio.SelectedIndex == 1)
			{
				_goalRadio.SelectedIndex = 0;
			}
		}
		finally
		{
			_quickSync = false;
		}
		_quickTouched = true;
		RefreshQuick();
		((TextControl)_status).Text = Loc.T("quick.gap.keep.done");
	}

	private void GuardLowerDetail()
	{
		if (((Control)_guardLower).Tag is GuardFix guardFix)
		{
			_quickSync = true;
			try
			{
				_detailRadio.SelectedIndex = ((guardFix.NewDetail != 0) ? ((guardFix.NewDetail == DetailLevel.Balanced) ? 1 : 2) : 0);
			}
			finally
			{
				_quickSync = false;
			}
			_quickTouched = true;
			RefreshQuick();
			((TextControl)_status).Text = Loc.T("guard.lower.done");
		}
	}

	private bool ApplyQuickPlan()
	{
		if (_quickPlan == null)
		{
			return true;
		}
		if (!_quickPlan.Choices.Equals(QuickChoicesNow()))
		{
			RefreshQuick();
			((TextControl)_status).Text = Loc.T("reason.calculating");
			return false;
		}
		if (!_quickPlan.CanBuild)
		{
			((TextControl)_status).Text = QuickBlockReason() ?? Loc.T("reason.toobig");
			return false;
		}
		try
		{
			_quickPlan.Recommendation.ApplyTo(_r.Job);
		}
		catch (TerraException ex)
		{
			((TextControl)_status).Text = ex.Msg.ToString();
			return false;
		}
		LoadAll(_r.Job);
		return true;
	}

	private void ToggleQuickPreview()
	{
		if (_previewOn)
		{
			CancelLivePreview?.Invoke();
			_previewOn = false;
			((Control)_previewCaption).Visible = false;
			((TextControl)_quickPreview).Text = Loc.T("quick.preview");
		}
		else
		{
			if (!Collect())
			{
				return;
			}
			if (_quickPlan == null)
			{
				((TextControl)_status).Text = Loc.T("reason.calculating");
				return;
			}
			Job job = Job.FromJson(_r.Job.ToJson());
			try
			{
				_quickPlan?.Recommendation.ApplyTo(job);
			}
			catch (TerraException ex)
			{
				((TextControl)_status).Text = ex.Msg.ToString();
				return;
			}
			LivePreview?.Invoke(job);
			_previewOn = true;
			((TextControl)_previewCaption).Text = Loc.T("quick.preview.caption");
			((Control)_previewCaption).Visible = true;
			((TextControl)_quickPreview).Text = Loc.T("quick.preview.hide");
		}
	}
}
