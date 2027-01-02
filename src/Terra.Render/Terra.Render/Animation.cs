using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Terra.Core;
using Terra.Sun;

namespace Terra.Render;

/// <summary>What moves in an animation.</summary>
public enum AnimationKind
{
	/// <summary>The camera circles the scene once.</summary>
	Turntable,
	/// <summary>One picture per few days over a year at the same clock time: sun height, trees, grass and snow follow the seasons.</summary>
	Year,
	/// <summary>The sun crosses the sky from before sunrise to after sunset: moving shadows and changing light.</summary>
	Day,
}

/// <summary>One picture of an animation.</summary>
public sealed class FramePlan
{
	public int Index { get; set; }

	public double Seconds { get; set; }

	public double AngleDeg { get; set; }

	public DateTime Local { get; set; }
}

public sealed class AnimationPlan
{
	public AnimationKind Kind { get; set; }

	public int Frames { get; set; }

	public double FramesPerSecond { get; set; } = 24.0;

	public List<FramePlan> Items { get; } = new List<FramePlan>();

	/// <summary>True when only camera, sun and sky change between pictures, so the acceleration structure is built once.</summary>
	public bool GeometryStatic { get; set; }

	public double DurationSeconds => Frames / FramesPerSecond;
}

public static class AnimationPlanner
{
	public const int MaxFrames = 1200;

	/// <summary>The kinds with their names in both languages for the dialog.</summary>
	public static readonly string[] KindNames = Enum.GetNames(typeof(AnimationKind));

	public static AnimationPlan Turntable(int frames, double fps, double startAngleDeg = 0.0)
	{
		AnimationPlan p = new AnimationPlan { Kind = AnimationKind.Turntable, Frames = Clamp(frames), FramesPerSecond = fps, GeometryStatic = true };
		for (int i = 0; i < p.Frames; i++)
		{
			p.Items.Add(new FramePlan { Index = i, Seconds = i / fps, AngleDeg = startAngleDeg + 360.0 * i / p.Frames });
		}
		return p;
	}

	/// <summary>Pictures spread over a whole year starting on the given date, at the clock time of the start.</summary>
	public static AnimationPlan Year(DateTime start, int frames, double fps)
	{
		AnimationPlan p = new AnimationPlan { Kind = AnimationKind.Year, Frames = Clamp(frames), FramesPerSecond = fps };
		for (int i = 0; i < p.Frames; i++)
		{
			DateTime d = start.AddDays(Math.Round(365.0 * i / p.Frames));
			p.Items.Add(new FramePlan { Index = i, Seconds = i / fps, Local = d });
		}
		return p;
	}

	/// <summary>Pictures from half an hour before sunrise to half an hour after sunset on the date of the place (a polar day or night uses the whole day).</summary>
	public static AnimationPlan Day(PlaceRequest place, int frames, double fps, out List<Msg> messages)
	{
		messages = new List<Msg>();
		AnimationPlan p = new AnimationPlan { Kind = AnimationKind.Day, Frames = Clamp(frames), FramesPerSecond = fps, GeometryStatic = true };
		SunPlacing site = SunPlacing.Compute(place);
		DateTime from = place.Local.Date.AddHours(5), to = place.Local.Date.AddHours(21);
		if (site.Ok)
		{
			SunDay day = SunEvents.ForDay(site.Site.Observer, site.Site.Zone, place.Local.Date);
			SunEvent rise = day.Sunrise, set = day.Sunset;
			if (rise != null && set != null)
			{
				from = rise.Local.AddMinutes(-30);
				to = set.Local.AddMinutes(30);
			}
			else
			{
				from = place.Local.Date;
				to = place.Local.Date.AddHours(23.99);
			}
		}
		double total = (to - from).TotalMinutes;
		for (int i = 0; i < p.Frames; i++)
		{
			double f = p.Frames == 1 ? 0.5 : i / (double)(p.Frames - 1);
			p.Items.Add(new FramePlan { Index = i, Seconds = i / fps, Local = from.AddMinutes(total * f) });
		}
		return p;
	}

	private static int Clamp(int frames)
	{
		return Math.Max(1, Math.Min(MaxFrames, frames));
	}

	/// <summary>Camera and sun keys of the plan for a glTF or USD animation. For a year or a day the sun path follows the real sun of the place; the camera is the scene camera.</summary>
	public static void ToKeys(RenderScene scene, AnimationPlan plan, PlaceRequest place, List<CameraKey> cameras, List<SunKey> suns)
	{
		foreach (FramePlan f in plan.Items)
		{
			if (plan.Kind == AnimationKind.Turntable)
			{
				cameras.Add(new CameraKey { Seconds = f.Seconds, Camera = CameraPlanner.Orbit(scene.Camera, f.AngleDeg) });
			}
			else
			{
				PlaceRequest pr = place.Clone();
				pr.Local = f.Local;
				SunPlacing sp = SunPlacing.Compute(pr);
				if (sp.Ok)
				{
					suns.Add(new SunKey { Seconds = f.Seconds, Direction = sp.Direction });
				}
			}
		}
	}
}

/// <summary>What the animation runner reports for each picture.</summary>
public struct AnimationProgress
{
	public int Frame;

	public int Frames;

	public double Fraction;

	public double ElapsedSeconds;

	public double RemainingSeconds;
}

public sealed class AnimationOutcome
{
	public List<string> Files { get; } = new List<string>();

	public int FramesDone { get; set; }

	public bool Cancelled { get; set; }

	public double Seconds { get; set; }

	public List<Msg> Messages { get; } = new List<Msg>();
}

/// <summary>Renders the pictures of an animation into a folder, then packs them into an animated PNG and a CSV list. The scene of each picture comes from a callback so that seasons can rebuild trees and snow.</summary>
public static class AnimationRunner
{
	public static AnimationOutcome Run(AnimationPlan plan, Func<FramePlan, RenderScene> sceneFor, PlaceRequest place, QualityPlan quality, string folder, int seed, int threads, CancellationToken cancel, Action<AnimationProgress> progress, ToneMapKind toneMap = ToneMapKind.Filmic)
	{
		AnimationOutcome o = new AnimationOutcome();
		Msg bad = RenderPipeline.CheckPlan(quality);
		if (bad != null)
		{
			o.Messages.Add(bad);
			return o;
		}
		try
		{
			Directory.CreateDirectory(folder);
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			o.Messages.Add(RenderMessages.E1094(ex.Message));
			return o;
		}
		System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
		List<byte[]> pngs = new List<byte[]>();
		StringBuilder csv = new StringBuilder("frame,seconds,local time,sun azimuth,sun elevation,angle,file\n");
		RenderScene baseScene = null;
		RtScene rt = null;
		LodResult lod = null;
		RenderSettings rs = quality.ToSettings(seed, threads);
		rs.ToneMap = toneMap;
		for (int i = 0; i < plan.Items.Count; i++)
		{
			if (cancel.IsCancellationRequested)
			{
				o.Cancelled = true;
				break;
			}
			FramePlan f = plan.Items[i];
			RenderScene rsScene;
			SkyModel sky;
			try
			{
				if (plan.GeometryStatic && baseScene != null)
				{
					rsScene = baseScene.ShallowCopy();
					if (plan.Kind == AnimationKind.Turntable)
					{
						rsScene.Camera = CameraPlanner.Orbit(baseScene.Camera, f.AngleDeg);
					}
					else
					{
						PlaceRequest pr = place.Clone();
						pr.Local = f.Local;
						SunPlacing.Apply(rsScene, pr);
					}
				}
				else
				{
					RenderScene scene = sceneFor(f);
					Msg m = RenderPipeline.CheckScene(scene, o.Messages);
					if (m != null)
					{
						o.Messages.Add(m);
						return o;
					}
					lod = LodPlanner.Plan(scene, quality.TriangleBudget);
					rt = RtScene.Build(lod.Scene, cancel);
					baseScene = lod.Scene;
					rsScene = lod.Scene;
					if (i == 0 && lod.BudgetForced)
					{
						o.Messages.Add(RenderMessages.W1085(lod.TrianglesBefore, lod.TrianglesAfter));
					}
				}
				sky = rsScene.BuildSky();
				RenderResult r = PathTracer.Render(rsScene, rt, sky, rs, cancel, null);

				if (rsScene.Effects?.Flare == true)
				{
					r.Effects.Sun = LensFlare.Locate(rsScene, rt, sky, r.Width, r.Height);
				}
				string name = "frame_" + (i + 1).ToString("0000", CultureInfo.InvariantCulture) + ".png";
				byte[] png = r.ToPng();
				File.WriteAllBytes(Path.Combine(folder, name), png);
				o.Files.Add(Path.Combine(folder, name));
				pngs.Add(png);
				csv.Append(i + 1).Append(',').Append(Rm.Inv(f.Seconds, "0.###")).Append(',').Append(f.Local == default(DateTime) ? "" : f.Local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append(',').Append(Rm.Inv(rsScene.Place.SunAzimuthDeg, "0.##")).Append(',').Append(Rm.Inv(rsScene.Place.SunElevationDeg, "0.##")).Append(',').Append(Rm.Inv(f.AngleDeg, "0.##")).Append(',').Append(name).Append('\n');
				o.FramesDone = i + 1;
			}
			catch (OperationCanceledException)
			{
				o.Cancelled = true;
				break;
			}
			if (progress != null)
			{
				double el = clock.Elapsed.TotalSeconds;
				double fr = (i + 1) / (double)plan.Items.Count;
				progress(new AnimationProgress { Frame = i + 1, Frames = plan.Items.Count, Fraction = fr, ElapsedSeconds = el, RemainingSeconds = el * (1.0 - fr) / fr });
			}
		}
		if (o.FramesDone > 0)
		{
			string list = Path.Combine(folder, "frames.csv");
			File.WriteAllText(list, csv.ToString(), new UTF8Encoding(false));
			o.Files.Add(list);
			if (pngs.Count >= 2)
			{
				string apng = Path.Combine(folder, "animation.png");
				File.WriteAllBytes(apng, Apng.Pack(pngs, plan.FramesPerSecond));
				o.Files.Add(apng);
			}
		}
		o.Seconds = clock.Elapsed.TotalSeconds;
		if (o.Cancelled)
		{
			o.Messages.Add(RenderMessages.I1092());
		}
		else
		{
			o.Messages.Add(RenderMessages.I1095(o.FramesDone, folder));
		}
		return o;
	}
}

/// <summary>Packs PNG pictures of the same size into an animated PNG (APNG), which browsers and most viewers play.</summary>
public static class Apng
{
	private static uint Crc(byte[] b, int off, int len)
	{
		return ZipStore.Crc32(Slice(b, off, len));
	}

	private static byte[] Slice(byte[] b, int off, int len)
	{
		byte[] r = new byte[len];
		Buffer.BlockCopy(b, off, r, 0, len);
		return r;
	}

	private static void BE(List<byte> o, uint v)
	{
		o.Add((byte)(v >> 24));
		o.Add((byte)(v >> 16));
		o.Add((byte)(v >> 8));
		o.Add((byte)v);
	}

	private static void Chunk(List<byte> o, string type, byte[] data)
	{
		BE(o, (uint)data.Length);
		byte[] td = new byte[4 + data.Length];
		for (int i = 0; i < 4; i++)
		{
			td[i] = (byte)type[i];
		}
		Buffer.BlockCopy(data, 0, td, 4, data.Length);
		o.AddRange(td);
		BE(o, ZipStore.Crc32(td));
	}

	private static List<KeyValuePair<string, byte[]>> Chunks(byte[] png)
	{
		List<KeyValuePair<string, byte[]>> l = new List<KeyValuePair<string, byte[]>>();
		int p = 8;
		while (p + 8 <= png.Length)
		{
			int len = (int)((uint)png[p] << 24 | (uint)png[p + 1] << 16 | (uint)png[p + 2] << 8 | png[p + 3]);
			string type = Encoding.ASCII.GetString(png, p + 4, 4);
			l.Add(new KeyValuePair<string, byte[]>(type, Slice(png, p + 8, len)));
			p += 12 + len;
		}
		return l;
	}

	/// <summary>Frames are shown for 1/fps seconds each and the animation loops forever.</summary>
	public static byte[] Pack(IList<byte[]> pngs, double fps)
	{
		List<byte> o = new List<byte>();
		o.AddRange(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
		List<KeyValuePair<string, byte[]>> first = Chunks(pngs[0]);
		byte[] ihdr = first[0].Value;
		uint w = (uint)(ihdr[0] << 24 | ihdr[1] << 16 | ihdr[2] << 8 | ihdr[3]);
		uint h = (uint)(ihdr[4] << 24 | ihdr[5] << 16 | ihdr[6] << 8 | ihdr[7]);
		Chunk(o, "IHDR", ihdr);
		List<byte> actl = new List<byte>();
		BE(actl, (uint)pngs.Count);
		BE(actl, 0);
		Chunk(o, "acTL", actl.ToArray());
		uint seq = 0;
		int delayDen = 1000;
		int delayNum = (int)Math.Max(1, Math.Round(1000.0 / Math.Max(0.1, fps)));
		for (int f = 0; f < pngs.Count; f++)
		{
			List<byte> fc = new List<byte>();
			BE(fc, seq++);
			BE(fc, w);
			BE(fc, h);
			BE(fc, 0);
			BE(fc, 0);
			fc.Add((byte)(delayNum >> 8));
			fc.Add((byte)delayNum);
			fc.Add((byte)(delayDen >> 8));
			fc.Add((byte)delayDen);
			fc.Add(0);
			fc.Add(0);
			Chunk(o, "fcTL", fc.ToArray());
			foreach (KeyValuePair<string, byte[]> c in Chunks(pngs[f]))
			{
				if (c.Key != "IDAT")
				{
					continue;
				}
				if (f == 0)
				{
					Chunk(o, "IDAT", c.Value);
				}
				else
				{
					List<byte> fd = new List<byte>();
					BE(fd, seq++);
					fd.AddRange(c.Value);
					Chunk(o, "fdAT", fd.ToArray());
				}
			}
		}
		Chunk(o, "IEND", new byte[0]);
		return o.ToArray();
	}
}
