using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;
using Terra.Render;

namespace Terra.UI;

/// <summary>What the live window asks the host for: the scene as it is now (camera, sun, exposure), and a place to save the picture.</summary>
public interface ILiveSource
{
	/// <summary>Called on the UI thread about five times a second: the scene as it is now. <paramref name="localOverride"/> is the time of day the person moved the slider to (null: the time of the settings); <paramref name="targetSamples"/> the quality chosen in the window.</summary>
	LiveInput Poll(DateTime? localOverride, int targetSamples);

	/// <summary>The clock time of the sun now (for the slider).</summary>
	DateTime LocalNow { get; }

	/// <summary>Saves the picture as a PNG next to the model and returns the path.</summary>
	string Save(byte[] srgb8, int width, int height);
}

/// <summary>The scene of one poll of the live window.</summary>
public sealed class LiveInput
{
	public RenderScene Scene { get; set; }

	public QualityPlan Plan { get; set; }

	/// <summary>Raised by the host whenever the geometry, a material or a tree of the document changes.</summary>
	public long Revision { get; set; }
}

/// <summary>How the live window was left.</summary>
public enum LiveResult
{
	Exit,
	Back
}

/// <summary>
/// The live picture of the active Rhino view (ADD6): a window beside Rhino that renders the view with the Terra path tracer, a little at a time: a grainy picture at once, then sharper as samples are added; moving the view or changing the sun or the time starts it again;
/// changing the exposure only redraws it. Escape, Back and Exit close it. This is progressive CPU rendering and says so in the window, not a real-time GPU engine. All decisions (when to restart, how many samples, in what order) are taken by Terra.Render.ProgressiveSession.
/// </summary>
public sealed class LiveRenderWindow : Form
{
	private readonly ILiveSource _source;
	private readonly ImageView _view = new ImageView();

	/// <summary>The bitmap that the view shows now; the one it replaces is disposed (QC-8 m9: each pass left a native bitmap behind).</summary>
	private Bitmap _shown;
	private readonly Label _status = new Label { Wrap = WrapMode.Word };
	private readonly Label _hint = new Label { Wrap = WrapMode.Word };
	private readonly Label _timeLabel = new Label();
	private readonly Button _pause = new Button();
	private readonly Button _save = new Button();
	private readonly Button _back = new Button();
	private readonly Button _exit = new Button();
	private readonly DropDown _quality = new DropDown();
	private readonly Slider _time = new Slider { MinValue = 0, MaxValue = 1439 };
	private readonly UITimer _timer = new UITimer { Interval = 0.2 };
	private readonly object _sync = new object();
	private readonly CancellationTokenSource _closing = new CancellationTokenSource();
	private CancellationTokenSource _pass = new CancellationTokenSource();
	private volatile ProgressiveSession _session;
	private LiveInput _pending;
	private volatile bool _paused;
	private DateTime? _localOverride;
	private volatile ProgressiveFrame _last;
	private bool _syncingSlider;
	private readonly int[] _targets = { 16, 64, 256 };

	public LiveResult Result { get; private set; } = LiveResult.Exit;

	public LiveRenderWindow(ILiveSource source)
	{
		_source = source;
		Title = Loc.T("live.title");
		Resizable = true;
		Padding = new Padding(8);
		RectangleF area = Screen.PrimaryScreen.WorkingArea;
		WindowPlacement.Rect r = WindowPlacement.Compute(null, area.X, area.Y, area.Width, area.Height, 560, 420, 980, 700);
		MinimumSize = new Size(r.MinWidth, r.MinHeight);
		Size = new Size(r.Width, r.Height);
		Location = new Point(r.X, r.Y);
		_pause.Text = Loc.T("live.pause");
		_save.Text = Loc.T("live.save");
		_back.Text = Loc.T("live.back");
		_exit.Text = Loc.T("live.exit");
		_hint.Text = Loc.T("live.hint");
		_hint.TextColor = Color.FromArgb(Accessibility.Palette.HintText);
		foreach (string key in new[] { "live.q.draft", "live.q.good", "live.q.best" })
		{
			_quality.Items.Add(Loc.T(key));
		}
		_quality.SelectedIndex = 1;
		_quality.ToolTip = Loc.T("live.quality.tip");
		_time.ToolTip = Loc.T("live.time.tip");
		DateTime now = source.LocalNow;
		_syncingSlider = true;
		_time.Value = now.Hour * 60 + now.Minute;
		_syncingSlider = false;
		UpdateTimeLabel(now);
		_time.ValueChanged += delegate
		{
			if (_syncingSlider)
			{
				return;
			}
			int m = _time.Value;
			DateTime d = _source.LocalNow.Date.AddMinutes(m);
			_localOverride = d;
			UpdateTimeLabel(d);
		};
		_pause.Click += delegate
		{
			_paused = !_paused;
			_pause.Text = Loc.T(_paused ? "live.resume" : "live.pause");
		};
		_save.Click += delegate { SavePicture(); };
		_back.Click += delegate
		{
			Result = LiveResult.Back;
			Close();
		};
		_exit.Click += delegate
		{
			Result = LiveResult.Exit;
			Close();
		};
		KeyDown += delegate(object sender, KeyEventArgs e)
		{
			if (e.Key == Keys.Escape)
			{
				e.Handled = true;
				Result = LiveResult.Exit;
				Close();
			}
		};
		_view.Size = new Size(320, 180);
		Scrollable scroll = new Scrollable { Content = _view, ExpandContentWidth = true, ExpandContentHeight = true };
		StackLayout bar = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 8 };
		bar.Items.Add(new StackLayoutItem(_pause));
		bar.Items.Add(new StackLayoutItem(_save));
		bar.Items.Add(new StackLayoutItem(new Label { Text = Loc.T("live.quality") }));
		bar.Items.Add(new StackLayoutItem(_quality));
		bar.Items.Add(new StackLayoutItem(new Label { Text = Loc.T("live.time") }));
		bar.Items.Add(new StackLayoutItem(_time, true));
		bar.Items.Add(new StackLayoutItem(_timeLabel));
		StackLayout buttons = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 8 };
		buttons.Items.Add(new StackLayoutItem(_back));
		buttons.Items.Add(new StackLayoutItem(_exit));
		TableLayout layout = new TableLayout { Spacing = new Size(4, 6) };
		layout.Rows.Add(new TableRow(new TableCell(_hint, true)));
		layout.Rows.Add(new TableRow(new TableCell(bar, true)));
		layout.Rows.Add(new TableRow(new TableCell(scroll, true)) { ScaleHeight = true });
		layout.Rows.Add(new TableRow(new TableCell(_status, true)));
		layout.Rows.Add(new TableRow(new TableCell(buttons, false)));
		Content = layout;
		_timer.Elapsed += delegate { OnTick(); };
		Shown += delegate
		{
			_timer.Start();
			Task.Run(WorkLoop);
		};
		Closed += delegate
		{
			_timer.Stop();
			_closing.Cancel();
			lock (_sync)
			{
				_pass.Cancel();
			}
			_view.Image = null;
			_shown?.Dispose();
			_shown = null;
		};
	}

	private void UpdateTimeLabel(DateTime d)
	{
		_timeLabel.Text = d.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
	}

	private int Target => _targets[Math.Max(0, Math.Min(_targets.Length - 1, _quality.SelectedIndex))];

	/// <summary>On the UI thread: ask the host for the scene as it is now; the worker applies it between passes.</summary>
	private void OnTick()
	{
		try
		{
			LiveInput input = _source.Poll(_localOverride, Target);
			if (input == null)
			{
				return;
			}
			lock (_sync)
			{
				_pending = input;
				// a pass in progress is of the old view: stop it so that the new one starts at once
				if (_session != null && ProgressiveRules.Compare(_session.State, ProgressiveState.Of(input.Scene, input.Plan, input.Revision)) >= ProgressiveChange.Resample)
				{
					_pass.Cancel();
				}
			}
		}
		catch (Exception ex) when (!(ex is OutOfMemoryException))
		{
			// the document is busy or changed under the read: ask again at the next tick; a failure that is not "busy" is said in the window, not lost in the timer
			if (!(ex is InvalidOperationException))
			{
				_status.Text = Loc.F("live.failed", ex.Message);
			}
		}
		ProgressiveFrame f = _last;
		if (f != null)
		{
			_status.Text = Loc.F(f.Finished ? "live.status.done" : (f.Preview ? "live.status.preview" : "live.status"), f.Samples, f.TargetSamples, f.PassSeconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
		}
	}

	private void WorkLoop()
	{
		while (!_closing.IsCancellationRequested)
		{
			LiveInput input;
			CancellationToken token;
			lock (_sync)
			{
				input = _pending;
				_pending = null;
				if (_pass.IsCancellationRequested)
				{
					_pass = new CancellationTokenSource();
				}
				token = _pass.Token;
			}
			try
			{
				if (input != null)
				{
					if (_session == null)
					{
						_session = new ProgressiveSession(input.Scene, input.Plan, 1, 0, 0.25, input.Revision);
					}
					else
					{
						_session.Update(input.Scene, input.Plan, input.Revision);
					}
				}
				if (_session == null || _paused || _session.Finished)
				{
					Thread.Sleep(60);
					continue;
				}
				ProgressiveFrame frame = _session.Step(token);
				_last = frame;
				Application.Instance.AsyncInvoke(delegate { Show(frame); });
			}
			catch (OperationCanceledException)
			{
				// the view moved or the window closed: the next loop starts the new picture
			}
			catch (Exception ex)
			{
				// any other failure of a pass (a null in a half-built scene, an out-of-range index) must not end the worker without a word: the window says so and waits (QC10-08)
				_paused = true;
				string text = ex.Message;
				Application.Instance.AsyncInvoke(delegate { _status.Text = Loc.F("live.failed", text); });
			}
		}
	}

	private void Show(ProgressiveFrame f)
	{
		if (_closing.IsCancellationRequested)
		{
			// the window was closed after this frame was queued: nothing to draw on
			return;
		}
		Bitmap bmp = new Bitmap(f.Width, f.Height, PixelFormat.Format24bppRgb);
		using (BitmapData data = bmp.Lock())
		{
			// the byte order and the row order of a bitmap are the platform's (QC10-06): read from what Eto translates, never assumed
			int argb(byte r, byte g, byte b) => unchecked((int)(0xFF000000u | ((uint)r << 16) | ((uint)g << 8) | b));
			if (ChannelOrder.TryFromTranslated(data.TranslateArgbToData(argb(255, 0, 0)), data.TranslateArgbToData(argb(0, 255, 0)), data.TranslateArgbToData(argb(0, 0, 255)), data.TranslateArgbToData(argb(0, 0, 0)), data.BytesPerPixel, out ChannelOrder order))
			{
				byte[] raw = new byte[(long)data.ScanWidth * f.Height];
				FrameBytes.Fill(f.Srgb8, f.Width, f.Height, order, data.ScanWidth, data.Flipped, raw);
				Marshal.Copy(raw, 0, data.Data, raw.Length);
			}
			else
			{
				for (int y = 0; y < f.Height; y++)
				{
					for (int x = 0; x < f.Width; x++)
					{
						int i = (y * f.Width + x) * 3;
						data.SetPixel(x, y, Color.FromArgb(f.Srgb8[i], f.Srgb8[i + 1], f.Srgb8[i + 2]));
					}
				}
			}
		}
		Bitmap old = _shown;
		_shown = bmp;
		_view.Image = bmp;
		_view.Size = new Size(f.Width, f.Height);
		old?.Dispose();
	}

	private void SavePicture()
	{
		// the last picture the worker finished: the session itself belongs to the worker thread (QC10-08)
		ProgressiveFrame f = _last;
		if (f == null)
		{
			return;
		}
		string path = _source.Save(f.Srgb8, f.Width, f.Height);
		_status.Text = Loc.F("live.saved", path);
	}
}
