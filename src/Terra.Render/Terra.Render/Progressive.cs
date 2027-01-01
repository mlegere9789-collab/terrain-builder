using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;

namespace Terra.Render;

/// <summary>What a change of the view, the light or the scene asks of a progressive picture.</summary>
public enum ProgressiveChange
{
	/// <summary>Nothing changed: keep adding samples.</summary>
	None = 0,
	/// <summary>Only how the light is shown changed (exposure, tone curve): the samples are kept and shown differently.</summary>
	DisplayOnly = 1,
	/// <summary>The camera, the sun or the sky, the size or the bounces changed: the samples are thrown away and counted again from the first.</summary>
	Resample = 2,
	/// <summary>The geometry or the materials changed: the acceleration structure is built again, then the samples are counted again.</summary>
	RebuildScene = 3
}

/// <summary>Everything that decides whether the samples of a progressive picture are still valid. Plain text and numbers, so that two states compare exactly.</summary>
public sealed class ProgressiveState
{
	public string Camera { get; set; } = "";

	public string Sky { get; set; } = "";

	public double ExposureEv { get; set; }

	public ToneMapKind ToneMap { get; set; }

	/// <summary>White balance, bloom and vignette: they only change how the samples are shown.</summary>
	public string Effects { get; set; } = "";

	public int Width { get; set; }

	public int Height { get; set; }

	public int MaxBounces { get; set; }

	/// <summary>A number the caller raises whenever the geometry, a material or a tree changes.</summary>
	public long SceneRevision { get; set; }

	public static ProgressiveState Of(RenderScene scene, QualityPlan plan, long sceneRevision)
	{
		return new ProgressiveState
		{
			Camera = Fingerprint(scene.Camera),
			Sky = Fingerprint(scene.Sky) + "|" + scene.SunDirection.X.ToString("R", CultureInfo.InvariantCulture) + "," + scene.SunDirection.Y.ToString("R", CultureInfo.InvariantCulture) + "," + scene.SunDirection.Z.ToString("R", CultureInfo.InvariantCulture),
			ExposureEv = scene.ExposureEv,
			ToneMap = ToneMapKind.Filmic,
			Effects = Fingerprint(scene.Effects),
			Width = plan.Width,
			Height = plan.Height,
			MaxBounces = plan.MaxBounces,
			SceneRevision = sceneRevision
		};
	}

	/// <summary>The public numbers, flags and names of an object, as text in a fixed order (V3 values as x, y, z).</summary>
	public static string Fingerprint(object o)
	{
		StringBuilder sb = new StringBuilder();
		foreach (PropertyInfo p in o.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).OrderBy(p => p.Name, StringComparer.Ordinal))
		{
			if (!p.CanRead || p.GetIndexParameters().Length > 0)
			{
				continue;
			}
			object v = p.GetValue(o);
			sb.Append(p.Name).Append('=');
			if (v is double d)
			{
				sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
			}
			else if (v is V3 v3)
			{
				sb.Append(v3.X.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(v3.Y.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(v3.Z.ToString("R", CultureInfo.InvariantCulture));
			}
			else if (v == null || v is string || v is bool || v is int || v is long || v.GetType().IsEnum)
			{
				sb.Append(Convert.ToString(v, CultureInfo.InvariantCulture));
			}
			sb.Append(';');
		}
		return sb.ToString();
	}
}

/// <summary>The rules of a progressive picture, as one table: what restarts, what only redraws, what keeps going.</summary>
public static class ProgressiveRules
{
	public static ProgressiveChange Compare(ProgressiveState before, ProgressiveState now)
	{
		if (before == null)
		{
			return ProgressiveChange.RebuildScene;
		}
		if (before.SceneRevision != now.SceneRevision)
		{
			return ProgressiveChange.RebuildScene;
		}
		if (before.Camera != now.Camera || before.Sky != now.Sky || before.Width != now.Width || before.Height != now.Height || before.MaxBounces != now.MaxBounces)
		{
			return ProgressiveChange.Resample;
		}
		if (before.ExposureEv != now.ExposureEv || before.ToneMap != now.ToneMap || before.Effects != now.Effects)
		{
			return ProgressiveChange.DisplayOnly;
		}
		return ProgressiveChange.None;
	}
}

/// <summary>When and how much a progressive picture is rendered.</summary>
public static class ProgressivePlan
{
	/// <summary>
	/// Samples of each pass: 1, 1, 2, 4, 8, ... doubling until a pass is <paramref name="maxPass"/> samples, then that size, until the total is reached exactly. The first passes are quick so that something shows at once;
	/// the later ones are long enough to be worth the cost of a pass.
	/// </summary>
	public static int[] Schedule(int totalSamples, int maxPass = 16)
	{
		// QC-8 m11: a pass size of 0 or less made every pass empty and the loop never ended
		maxPass = Math.Max(1, maxPass);
		List<int> list = new List<int>();
		int done = 0;
		int next = 1;
		int step = 0;
		while (done < totalSamples)
		{
			int k = Math.Min(next, Math.Min(maxPass, totalSamples - done));
			list.Add(k);
			done += k;
			step++;
			if (step >= 2)
			{
				next = Math.Min(maxPass, next * 2);
			}
		}
		return list.ToArray();
	}

	/// <summary>The reduction factors of the first passes (4, 2, then 1): a quarter-size picture shows in a fraction of a second, then a half-size one, then the full size starts to accumulate. Only factors that leave at least <paramref name="minSide"/> pixels on the short side are used.</summary>
	public static int[] ScaleLadder(int width, int height, int minSide = 160)
	{
		List<int> list = new List<int>();
		foreach (int f in new[] { 4, 2 })
		{
			if (Math.Min(width, height) / f >= minSide)
			{
				list.Add(f);
			}
		}
		list.Add(1);
		return list.ToArray();
	}

	/// <summary>The size of a pass at a reduction factor (never below 8 pixels).</summary>
	public static void ScaledSize(int width, int height, int factor, out int w, out int h)
	{
		w = Math.Max(8, (width + factor - 1) / factor);
		h = Math.Max(8, (height + factor - 1) / factor);
	}

	/// <summary>Samples of the next pass so that it takes about <paramref name="targetSeconds"/>, from the last pass (never fewer than 1, never more than 4 times the last, never beyond what is left).</summary>
	public static int NextPassSamples(int samplesLeft, double lastPassSeconds, int lastPassSamples, double targetSeconds)
	{
		if (samplesLeft <= 0)
		{
			return 0;
		}
		if (lastPassSamples <= 0 || lastPassSeconds <= 0.0 || double.IsNaN(lastPassSeconds))
		{
			return Math.Min(1, samplesLeft);
		}
		double perSample = lastPassSeconds / lastPassSamples;
		int k = (int)Math.Floor(targetSeconds / perSample);
		k = Math.Max(1, Math.Min(k, lastPassSamples * 4));
		return Math.Min(k, samplesLeft);
	}
}

/// <summary>The order in which the blocks of a picture are shown while it is drawn: from the middle out, so that what the person looks at appears first.</summary>
public static class TileOrder
{
	public static int[] CenterOut(int tilesX, int tilesY)
	{
		if (tilesX < 1 || tilesY < 1)
		{
			return new int[0];
		}
		double cx = (tilesX - 1) / 2.0, cy = (tilesY - 1) / 2.0;
		return Enumerable.Range(0, tilesX * tilesY).OrderBy(i =>
		{
			double dx = i % tilesX - cx, dy = i / tilesX - cy;
			return dx * dx + dy * dy;
		}).ThenBy(i => i / tilesX).ThenBy(i => i % tilesX).ToArray();
	}
}

/// <summary>One shown frame of a progressive picture.</summary>
public sealed class ProgressiveFrame
{
	public int Width { get; set; }

	public int Height { get; set; }

	/// <summary>Display bytes, RGB, top row first (a reduced pass is repeated up to the full size).</summary>
	public byte[] Srgb8 { get; set; }

	/// <summary>Samples per pixel at full size so far.</summary>
	public int Samples { get; set; }

	public int TargetSamples { get; set; }

	/// <summary>True while the picture is still a reduced preview.</summary>
	public bool Preview { get; set; }

	public bool Finished { get; set; }

	public double PassSeconds { get; set; }

	public double Fraction => TargetSamples <= 0 ? 0.0 : Math.Min(1.0, (double)Samples / TargetSamples);
}

/// <summary>
/// A picture that improves while the person looks at it: quick, grainy passes first, more samples added to the same picture until the target is reached; a change of the view or the light starts it again, a change of exposure only redraws it.
/// Headless: the caller (the Rhino window, a test, the command line) supplies the scene, calls <see cref="Step"/> and shows the frame. This is progressive CPU rendering, not a real-time GPU engine.
/// </summary>
public sealed class ProgressiveSession
{
	private RenderScene _scene;
	private QualityPlan _plan;
	private volatile ProgressiveState _state;
	private LodResult _lod;
	private RtScene _rt;
	private readonly int _seed;
	private readonly int _threads;
	private readonly double _targetPassSeconds;
	private int[] _ladder;
	private int _ladderIndex;
	private float[] _sum;
	private int _samplesFull;
	private int _passIndex;
	private double _lastSeconds;
	private int _lastSamples;
	private float[] _previewRad;
	private int _previewW, _previewH;
	private double _exposureScale = 1.0;
	private ToneMapKind _tone = ToneMapKind.Filmic;

	/// <summary>How many times the acceleration structure was built (a test of the rules).</summary>
	public int Rebuilds { get; private set; }

	public int SamplesDone => _samplesFull;

	public int TargetSamples { get; private set; }

	public bool Finished => _samplesFull >= TargetSamples;

	/// <summary>What the samples so far were made for (compare it with a new state to know what a change asks).</summary>
	public ProgressiveState State => _state;

	public ProgressiveSession(RenderScene scene, QualityPlan plan, int seed = 1, int threads = 0, double targetPassSeconds = 0.25, long sceneRevision = 0)
	{
		_seed = seed;
		_threads = threads;
		_targetPassSeconds = targetPassSeconds;
		Apply(scene, plan, sceneRevision, ProgressiveChange.RebuildScene);
	}

	private void Apply(RenderScene scene, QualityPlan plan, long revision, ProgressiveChange change)
	{
		_scene = scene;
		_plan = plan;
		_state = ProgressiveState.Of(scene, plan, revision);
		TargetSamples = plan.Samples;
		if (change == ProgressiveChange.RebuildScene)
		{
			_lod = LodPlanner.Plan(scene, plan.TriangleBudget);
			_rt = RtScene.Build(_lod.Scene, CancellationToken.None);
			Rebuilds++;
		}
		else if (change == ProgressiveChange.Resample)
		{
			// the geometry is the same: the planned scene takes the new camera and sky, the structure stays
			_lod.Scene.Camera = scene.Camera.Clone();
			_lod.Scene.Sky = scene.Sky.Clone();
			_lod.Scene.SunDirection = scene.SunDirection;
			_lod.Scene.ExposureEv = scene.ExposureEv;
			_lod.Scene.Effects = scene.Effects;
		}
		if (change >= ProgressiveChange.Resample)
		{
			_ladder = ProgressivePlan.ScaleLadder(plan.Width, plan.Height);
			_ladderIndex = 0;
			_sum = null;
			_samplesFull = 0;
			_passIndex = 0;
			_lastSeconds = 0.0;
			_lastSamples = 0;
			_previewRad = null;
		}
	}

	/// <summary>Tells the session what the scene is now. Returns what the change asked of it (see <see cref="ProgressiveRules"/>).</summary>
	public ProgressiveChange Update(RenderScene scene, QualityPlan plan, long sceneRevision)
	{
		ProgressiveState now = ProgressiveState.Of(scene, plan, sceneRevision);
		ProgressiveChange change = ProgressiveRules.Compare(_state, now);
		if (change == ProgressiveChange.None)
		{
			return change;
		}
		if (change == ProgressiveChange.DisplayOnly)
		{
			_exposureScale *= Math.Pow(2.0, now.ExposureEv - _state.ExposureEv);
			_state = now;
			_scene.ExposureEv = scene.ExposureEv;
			_lod.Scene.ExposureEv = scene.ExposureEv;
			_scene.Effects = scene.Effects;
			_lod.Scene.Effects = scene.Effects;
			return change;
		}
		Apply(scene, plan, sceneRevision, change);
		return change;
	}

	/// <summary>Renders the next pass and returns the picture so far. Throws OperationCanceledException (and changes nothing) when cancelled before the pass is complete.</summary>
	public ProgressiveFrame Step(CancellationToken cancel)
	{
		cancel.ThrowIfCancellationRequested();
		if (Finished)
		{
			return Frame(0.0, false);
		}
		int factor = _ladderIndex < _ladder.Length ? _ladder[_ladderIndex] : 1;
		bool previewPass = factor > 1;
		int w, h;
		ProgressivePlan.ScaledSize(_plan.Width, _plan.Height, factor, out w, out h);
		int k = previewPass ? 1 : ProgressivePlan.NextPassSamples(TargetSamples - _samplesFull, _lastSeconds, _lastSamples, _targetPassSeconds);
		if (!previewPass && _lastSamples == 0)
		{
			k = Math.Min(1, TargetSamples - _samplesFull);
		}
		RenderSettings rs = _plan.ToSettings(_seed + 7919 * _passIndex, _threads);
		rs.Width = w;
		rs.Height = h;
		rs.Samples = k;
		rs.Denoise = false;
		rs.ExposureEv = 0.0;
		SkyModel sky = _lod.Scene.BuildSky();
		System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
		RenderResult r = PathTracer.Render(_lod.Scene, _rt, sky, rs, cancel, null);
		double seconds = sw.Elapsed.TotalSeconds;
		cancel.ThrowIfCancellationRequested();
		_passIndex++;
		_exposureScale = r.ExposureScale;
		_tone = r.ToneMap;
		if (previewPass)
		{
			_previewRad = r.Radiance;
			_previewW = w;
			_previewH = h;
			_ladderIndex++;
		}
		else
		{
			if (_sum == null)
			{
				_sum = new float[_plan.Width * _plan.Height * 3];
			}
			for (int i = 0; i < _sum.Length; i++)
			{
				_sum[i] += r.Radiance[i] * k;
			}
			_samplesFull += k;
			_lastSeconds = seconds;
			_lastSamples = k;
			_ladderIndex = _ladder.Length;
		}
		return Frame(seconds, previewPass);
	}

	private ProgressiveFrame Frame(double seconds, bool preview)
	{
		ProgressiveFrame f = new ProgressiveFrame { Width = _plan.Width, Height = _plan.Height, Samples = _samplesFull, TargetSamples = TargetSamples, Preview = _samplesFull == 0, Finished = Finished, PassSeconds = seconds };
		float[] shown;
		if (_samplesFull > 0)
		{
			shown = new float[_sum.Length];
			float inv = 1.0f / _samplesFull;
			for (int i = 0; i < shown.Length; i++)
			{
				shown[i] = _sum[i] * inv;
			}
		}
		else if (_previewRad != null)
		{
			shown = new float[_plan.Width * _plan.Height * 3];
			for (int y = 0; y < _plan.Height; y++)
			{
				int sy = Math.Min(_previewH - 1, y * _previewH / _plan.Height);
				for (int x = 0; x < _plan.Width; x++)
				{
					int sx = Math.Min(_previewW - 1, x * _previewW / _plan.Width);
					int s = (sy * _previewW + sx) * 3, d = (y * _plan.Width + x) * 3;
					shown[d] = _previewRad[s];
					shown[d + 1] = _previewRad[s + 1];
					shown[d + 2] = _previewRad[s + 2];
				}
			}
		}
		else
		{
			shown = new float[_plan.Width * _plan.Height * 3];
		}
		RenderResult look = new RenderResult { Width = _plan.Width, Height = _plan.Height, Radiance = shown, ExposureScale = _exposureScale, ToneMap = _tone, Effects = _lod.Scene.Effects };
		f.Srgb8 = look.ToSrgb8();
		return f;
	}

	/// <summary>The picture as it is now, without rendering.</summary>
	public ProgressiveFrame Current()
	{
		return Frame(0.0, false);
	}
}
