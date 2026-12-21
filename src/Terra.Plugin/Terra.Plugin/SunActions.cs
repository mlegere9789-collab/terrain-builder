using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Core;
using Terra.RhinoBuild;
using Terra.RhinoSun;
using Terra.Sun;
using Terra.UI;
using IoPath = System.IO.Path;

namespace Terra.Plugin;

/// <summary>The work of the sun commands. Every decision is taken by Terra.Sun; this class reads the document, calls it and writes the results (compile-only shell around headless, tested code).</summary>
internal static class SunActions
{
	private const int MaxTriangles = 3000000;

	private static void Say(string text)
	{
		RhinoApp.WriteLine(text);
	}

	private static void Say(IEnumerable<Msg> msgs)
	{
		foreach (Msg m in msgs)
		{
			Say(m.ToString());
		}
	}

	public static string OutputFolder(RhinoDoc doc)
	{
		string baseDir = !string.IsNullOrEmpty(doc.Path) ? IoPath.GetDirectoryName(doc.Path) : IoPath.Combine(IoPath.GetTempPath(), "TerrainBuilder");
		string dir = IoPath.Combine(baseDir, "TerrainBuilder-sun");
		Directory.CreateDirectory(dir);
		return dir;
	}

	private static string Slug(SunSite s)
	{
		return s.Observer.Latitude.ToString("0.##", CultureInfo.InvariantCulture) + "_" + s.Observer.Longitude.ToString("0.##", CultureInfo.InvariantCulture);
	}

	/// <summary>Reads the site and the typed values; prints problems and returns false when the study cannot go on.</summary>
	public static bool Prepare(RhinoDoc doc, SunOptions o, out SunSite site, out SunInput.Parsed parsed)
	{
		site = SunSiteResolver.Resolve(RhinoSunSite.Read(doc, o));
		Say(site.Messages);
		parsed = null;
		if (!site.Ok)
		{
			Say(site.Error.ToString());
			return false;
		}
		parsed = SunInput.Read(o, DateTime.Today);
		if (!parsed.Ok)
		{
			Say(parsed.Error.ToString());
			return false;
		}
		return true;
	}

	public static Result Run(RhinoDoc doc, SunAction action, SunOptions o)
	{
		if (action == SunAction.Restore)
		{
			bool restored = RhinoSunApply.Restore(doc);
			Say(Loc.T(restored ? "sun.cmd.restored" : "sun.cmd.nothingToRestore"));
			return restored ? Result.Success : Result.Nothing;
		}
		if (!Prepare(doc, o, out SunSite site, out SunInput.Parsed parsed))
		{
			return Result.Failure;
		}
		uint undo = UndoRecord.Begin(doc, "cmd.undo.sun");
		try
		{
			switch (action)
			{
				case SunAction.SetSun: return SetSun(doc, o, site, parsed);
				case SunAction.Path: return PathDiagram(doc, o, site, parsed);
				case SunAction.Shadows: return Shadows(doc, o, site, parsed);
				case SunAction.Hours: return Hours(doc, o, site, parsed);
				default: return Series(doc, o, site, parsed);
			}
		}
		finally
		{
			doc.EndUndoRecord(undo);
		}
	}

	private static bool French => Loc.French;

	private static Result SetSun(RhinoDoc doc, SunOptions o, SunSite site, SunInput.Parsed parsed)
	{
		DateTime local = parsed.Date.AddMinutes(parsed.TimeMinutes);
		if (site.Zone.Classify(local, out _) == LocalTimeKind.Gap)
		{
			Say(Loc.T("sun.cmd.gap"));
		}
		long unix = site.Zone.ToUnix(local);
		SunPosition pos = Solar.At(site.Observer, unix);
		SunDay day = SunEvents.ForDay(site.Observer, site.Zone, parsed.Date);
		Say(SunReport.Position(site, site.Zone.ToLocal(unix), pos, French));
		Say(SunReport.Day(day, French));
		if (day.State == SunDayState.PolarDay)
		{
			Say(SunMessages.I1102(parsed.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToString());
		}
		else if (day.State == SunDayState.PolarNight)
		{
			Say(SunMessages.I1103(parsed.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToString());
		}
		foreach (string line in SunReport.Twilight(day, French))
		{
			Say("  " + line);
		}
		if (o.ApplyToRhinoSun)
		{
			bool ok = RhinoSunApply.Apply(doc, SunHostValues.For(site, unix));
			Say(Loc.T(ok ? "sun.cmd.applied" : "sun.cmd.noSun"));
		}
		return Result.Success;
	}

	private static Result PathDiagram(RhinoDoc doc, SunOptions o, SunSite site, SunInput.Parsed parsed)
	{
		List<RhinoObject> objs = Targets(doc);
		List<TriMesh> meshes = RhinoSunGeometry.Collect(doc, objs, out _);
		Vec3 min, max;
		Bounds(meshes, out min, out max);
		bool any = meshes.Count > 0;
		double diag = any ? (max - min).Length : 10.0 / Math.Max(1e-9, RhinoSunUnits.MetresPerUnit(doc));
		Vec3 center = any ? new Vec3(0.5 * (min.X + max.X), 0.5 * (min.Y + max.Y), o.PathStyle == SunPathStyle.Dome ? 0.5 * (min.Z + max.Z) : min.Z) : new Vec3(0, 0, 0);
		double radius = Math.Max(diag * 0.75, 1e-6);
		int year = parsed.Date.Year;
		SunPathModel model = SunPath.Build(site.Observer, site.Zone, year, null, 7);
		SkyProjection proj = (SkyProjection)Enum.Parse(typeof(SkyProjection), o.Projection.ToString());
		SunResultGeometry.SunPathLines(model, site.Frame, center, radius, o.PathStyle == SunPathStyle.Dome, proj, o.HourLines, French, out List<ResultLine> lines, out List<ResultLabel> labels);
		RhinoSunResults.DeletePrevious(doc, RhinoSunResults.KindPath);
		string study = "path " + year.ToString(CultureInfo.InvariantCulture) + " " + Slug(site);
		RhinoSunResults.AddLines(doc, lines, RhinoSunResults.KindPath, study);
		RhinoSunResults.AddLabels(doc, labels, radius * 0.03, "Path", RhinoSunResults.KindPath, Color.FromArgb(40, 50, 70));
		string svg = IoPath.Combine(OutputFolder(doc), "sun-path_" + Slug(site) + "_" + year.ToString(CultureInfo.InvariantCulture) + ".svg");
		File.WriteAllText(svg, SunPathSvg.Render(model, new SunPathSvg.Options { Projection = proj, French = French, ShowHourLines = o.HourLines, ModelFrame = site.Frame, Title = null }), new UTF8Encoding(false));
		Say(Loc.F("sun.cmd.pathDone", lines.Count, svg));
		return Result.Success;
	}

	private static List<RhinoObject> Targets(RhinoDoc doc)
	{
		List<RhinoObject> sel = doc.Objects.GetSelectedObjects(false, false).Where(IsGeometry).ToList();
		return sel.Count > 0 ? sel : RhinoSunGeometry.Visible(doc).Where(IsGeometry).ToList();
	}

	private static bool IsGeometry(RhinoObject o)
	{
		ObjectType t = o.ObjectType;
		return t == ObjectType.Mesh || t == ObjectType.Brep || t == ObjectType.Extrusion || t == ObjectType.Surface || t == ObjectType.SubD || t == ObjectType.InstanceReference;
	}

	private static void Bounds(IReadOnlyList<TriMesh> meshes, out Vec3 min, out Vec3 max)
	{
		double[] mn = { double.MaxValue, double.MaxValue, double.MaxValue }, mx = { double.MinValue, double.MinValue, double.MinValue };
		foreach (TriMesh m in meshes)
		{
			for (int i = 0; i < m.VertexCount; i++)
			{
				for (int k = 0; k < 3; k++)
				{
					mn[k] = Math.Min(mn[k], m.Vertices[3 * i + k]);
					mx[k] = Math.Max(mx[k], m.Vertices[3 * i + k]);
				}
			}
		}
		min = meshes.Count == 0 ? new Vec3(0, 0, 0) : new Vec3(mn[0], mn[1], mn[2]);
		max = meshes.Count == 0 ? new Vec3(0, 0, 0) : new Vec3(mx[0], mx[1], mx[2]);
	}

	private static bool Casters(RhinoDoc doc, out List<TriMesh> casters, out List<TriMesh> terrain)
	{
		List<RhinoObject> all = RhinoSunGeometry.Visible(doc).Where(IsGeometry).ToList();
		casters = RhinoSunGeometry.Collect(doc, all, out _);
		var terrainIds = new HashSet<string>(all.Where(x => x.Attributes.GetUserString("Terra.Kind") == "terrain").Select(x => x.Id.ToString()));
		terrain = casters.Where(m => terrainIds.Contains(m.Tag)).ToList();
		int tri = casters.Sum(m => m.TriangleCount);
		if (casters.Count == 0)
		{
			Say(SunMessages.E1109().ToString());
			return false;
		}
		if (tri > MaxTriangles)
		{
			Say(Loc.F("sun.cmd.tooBig", tri.ToString("N0", CultureInfo.InvariantCulture), MaxTriangles.ToString("N0", CultureInfo.InvariantCulture)));
			return false;
		}
		return true;
	}

	private sealed class ShadowWork
	{
		public ShadowScene Scene;
		public GroundSurface Ground;
		public ShadowMap Map;
		public List<float[]> Lit = new List<float[]>();
	}

	private static Result Shadows(RhinoDoc doc, SunOptions o, SunSite site, SunInput.Parsed parsed)
	{
		if (!Casters(doc, out List<TriMesh> casters, out List<TriMesh> terrain))
		{
			return Result.Failure;
		}
		DateTime local = parsed.Date.AddMinutes(parsed.TimeMinutes);
		long unix = site.Zone.ToUnix(local);
		SunPosition pos = Solar.At(site.Observer, unix);
		Say(SunReport.Position(site, site.Zone.ToLocal(unix), pos, French));
		if (pos.ElevationGeometric <= 0.0)
		{
			Say(Loc.T("sun.cmd.night"));
			return Result.Nothing;
		}
		Vec3 dir = site.Frame.SunDirection(pos);
		double units = RhinoSunUnits.MetresPerUnit(doc);
		SceneStats stats = RhinoSunGeometry.Stats(casters, new TriMesh[0], SurfaceKind.All);
		double cell = SunPlanner.CellFor(stats, o);
		int ss = Math.Max(1, Math.Min(6, o.Supersample));
		// the selected objects also get their faces shaded: lit, in shadow or turned away from the sun
		List<TriMesh> shaded = RhinoSunGeometry.Collect(doc, doc.Objects.GetSelectedObjects(false, false).Where(IsGeometry).ToList(), out _);
		if (shaded.Sum(m => m.TriangleCount) > 600000)
		{
			shaded.Clear();
		}
		var inputs = new { casters, terrain, dir, cell, ss, shaded };
		ShadowWork work = SunWork.Run(Loc.T("sun.cmd.working"), (progress, token) =>
		{
			var w = new ShadowWork { Scene = new ShadowScene(inputs.casters) };
			w.Ground = inputs.terrain.Count > 0 ? GroundSurface.Terrain(inputs.terrain) : GroundSurface.Plane(w.Scene.Min.Z);
			double h = w.Scene.Max.Z - w.Scene.Min.Z;
			double reach = Math.Min(w.Scene.Diagonal * 2.0, h / Math.Tan(Math.Max(2.0, Math.Asin(Math.Max(0.0, inputs.dir.Z)) * 180.0 / Math.PI) * Math.PI / 180.0));
			double margin = reach + inputs.cell * 2;
			progress.Report(0.05);
			w.Map = ShadowMap.Compute(w.Scene, w.Ground, w.Scene.Min.X - margin, w.Scene.Min.Y - margin, w.Scene.Max.X + margin, w.Scene.Max.Y + margin, inputs.cell, inputs.dir, inputs.ss, token);
			progress.Report(0.8);
			foreach (TriMesh m in inputs.shaded)
			{
				token.ThrowIfCancellationRequested();
				w.Lit.Add(FaceShading.LitFractions(w.Scene, m, inputs.dir, 3));
			}
			return w;
		}, out bool cancelled);
		if (cancelled || work == null)
		{
			Say(Loc.T("sun.cmd.cancelled"));
			return Result.Cancel;
		}
		RhinoSunResults.DeletePrevious(doc, RhinoSunResults.KindShadow);
		string study = "shadow " + local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " " + Slug(site);
		IReadOnlyList<double[]> outlines = SunResultGeometry.ShadowOutlines3D(work.Map, work.Ground);
		RhinoSunResults.AddOutlines(doc, outlines, study);
		ShadowMap map = work.Map;
		if ((long)map.Nx * map.Ny <= 1500000L)
		{
			SunResultGeometry.ShadowPatches(map, work.Ground, 0.05, 0.03, out double[] v, out int[] t, out byte[] rgb);
			if (t.Length > 0)
			{
				RhinoSunResults.AddColoredMesh(doc, v, t, rgb, "Shadow", "Shadow " + local.ToString("HH:mm", CultureInfo.InvariantCulture), RhinoSunResults.KindShadow, study, Color.FromArgb(60, 70, 120));
			}
		}
		for (int i = 0; i < shaded.Count; i++)
		{
			FaceShading.Unweld(shaded[i], work.Lit[i], dir, 0.35, 205, 205, 205, out double[] v, out int[] t, out byte[] rgb, work.Scene.Diagonal * 1e-4);
			RhinoSunResults.AddColoredMesh(doc, v, t, rgb, "Shadow view", "Shadow view " + (i + 1).ToString(CultureInfo.InvariantCulture), RhinoSunResults.KindShadow, study, Color.FromArgb(205, 205, 205));
		}
		Say(SunReport.Shadow(map, units, French));
		Say(Loc.F("sun.cmd.shadowDone", outlines.Count));
		if (shaded.Count > 0)
		{
			Say(Loc.F("sun.cmd.shadeDone", shaded.Count));
		}
		if (o.ApplyToRhinoSun)
		{
			RhinoSunApply.Apply(doc, SunHostValues.For(site, unix));
		}
		return Result.Success;
	}

	private sealed class HoursWork
	{
		public List<SamplePoint> Samples;
		public SunSchedule Schedule;
		public SunHoursResult Result;
	}

	private static Result Hours(RhinoDoc doc, SunOptions o, SunSite site, SunInput.Parsed parsed)
	{
		if (!Casters(doc, out List<TriMesh> casters, out List<TriMesh> terrain))
		{
			return Result.Failure;
		}
		// the receivers: the selected objects, else every visible object that is not terrain
		List<RhinoObject> sel = doc.Objects.GetSelectedObjects(false, false).Where(IsGeometry).ToList();
		List<TriMesh> receivers = sel.Count > 0 ? RhinoSunGeometry.Collect(doc, sel, out _) : casters.Where(m => !terrain.Contains(m)).ToList();
		if (receivers.Count == 0)
		{
			receivers = casters;
		}
		SurfaceKind kind = (SurfaceKind)Enum.Parse(typeof(SurfaceKind), o.Surfaces.ToString());
		SceneStats stats = RhinoSunGeometry.Stats(casters, receivers, kind);
		StudyPlan plan = SunPlanner.Plan(stats, o, site, parsed);
		Say(plan.Messages);
		Say(Loc.F("sun.cmd.plan", plan.EstimatedSamples.ToString("N0", CultureInfo.InvariantCulture), plan.Steps.ToString("N0", CultureInfo.InvariantCulture), plan.Days.ToString("N0", CultureInfo.InvariantCulture), plan.StepMinutes.ToString("0.#", CultureInfo.InvariantCulture)));
		var inputs = new { casters, receivers, plan, kind };
		HoursWork work = SunWork.Run(Loc.T("sun.cmd.working"), (progress, token) =>
		{
			var w = new HoursWork { Samples = new List<SamplePoint>() };
			for (int i = 0; i < inputs.receivers.Count; i++)
			{
				token.ThrowIfCancellationRequested();
				w.Samples.AddRange(Sampler.OnMesh(inputs.receivers[i], inputs.plan.SampleSpacing, inputs.kind, i));
			}
			progress.Report(0.02);
			if (w.Samples.Count == 0)
			{
				return w;
			}
			w.Schedule = SunSchedule.Build(inputs.plan.Study);
			var scene = new ShadowScene(inputs.casters);
			w.Result = SunStudy.Run(scene, w.Samples, w.Schedule, progress, token);
			return w;
		}, out bool cancelled);
		if (cancelled || work == null)
		{
			Say(Loc.T("sun.cmd.cancelled"));
			return Result.Cancel;
		}
		if (work.Samples.Count == 0)
		{
			Say(Loc.T("sun.cmd.noFaces"));
			return Result.Nothing;
		}
		List<SamplePoint> samples = work.Samples;
		SunSchedule schedule = work.Schedule;
		SunHoursResult result = work.Result;
		double units = RhinoSunUnits.MetresPerUnit(doc);
		Say(SunReport.Hours(result, samples, French));
		foreach (string line in SunReport.HoursClasses(result, samples, units, French))
		{
			Say("  " + line);
		}
		result.Summary(samples, out _, out _, out double max);
		double top = SunColors.NiceMax(max);
		double[][] perTri = SunResultGeometry.HoursPerTriangle(receivers, samples, result.Hours);
		RhinoSunResults.DeletePrevious(doc, RhinoSunResults.KindHours);
		RhinoSunResults.DeletePrevious(doc, RhinoSunResults.KindLegend);
		string study = "hours " + parsed.FirstDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".." + parsed.LastDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " " + Slug(site);
		for (int i = 0; i < receivers.Count; i++)
		{
			SunResultGeometry.HoursMesh(receivers[i], perTri[i], top, out double[] v, out int[] t, out byte[] rgb, out _);
			if (t.Length > 0)
			{
				RhinoSunResults.AddColoredMesh(doc, v, t, rgb, "Hours", "Sun hours " + (i + 1).ToString(CultureInfo.InvariantCulture), RhinoSunResults.KindHours, study, Color.FromArgb(200, 120, 40));
			}
		}
		Vec3 mn, mx;
		Bounds(receivers, out mn, out mx);
		double size = Math.Max((mx - mn).Length * 0.02, 1e-6);
		RhinoSunResults.AddLegend(doc, SunColors.Classes(max, 6), SunText.T("sun.unit.hours", French), new Point3d(mx.X + size * 3, mx.Y, mn.Z), size, top, SunText.T("sun.legend.title", French));
		string folder = OutputFolder(doc);
		string csv = IoPath.Combine(folder, "sun-hours_" + Slug(site) + "_" + parsed.FirstDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".csv");
		File.WriteAllText(csv, SunReport.DailyCsv(result, schedule, French), new UTF8Encoding(false));
		Say(Loc.F("sun.cmd.hoursDone", csv));
		return Result.Success;
	}

	private static Result Series(RhinoDoc doc, SunOptions o, SunSite site, SunInput.Parsed parsed)
	{
		var req = new SeriesRequest
		{
			Observer = site.Observer,
			Zone = site.Zone,
			Frame = site.Frame,
			Kind = (SeriesKind)Enum.Parse(typeof(SeriesKind), o.SeriesKind.ToString()),
			Date = parsed.Date,
			Year = parsed.Date.Year,
			Count = o.SeriesCount,
			Minutes = o.SeriesMinutes,
			Times = parsed.SeriesTimes,
		};
		IReadOnlyList<LightShot> shots = LightSeries.Plan(req);
		if (shots.Count == 0)
		{
			Say(Loc.T("sun.cmd.noPictures"));
			return Result.Nothing;
		}
		foreach (LightShot s in shots.Where(x => x.NoteKey.Length > 0).Take(1))
		{
			Say(SunText.T(s.NoteKey, French));
		}
		string folder = IoPath.Combine(OutputFolder(doc), "series_" + parsed.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "_" + o.SeriesKind + "_" + DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture));
		Directory.CreateDirectory(folder);
		bool hadPrevious = RhinoSunApply.CanRestore(doc);
		var files = new List<string>();
		// the pictures by the Terra path tracer when the person chose it: no Rhino renderer is needed
		SeriesTerra terra = null;
		if (o.SeriesRenderer == SunSeriesRenderer.Terra)
		{
			terra = SeriesTerra.Begin(doc, o, site, shots[0].Local, out string terraProblem);
			if (terra == null)
			{
				Say(terraProblem);
				return Result.Failure;
			}
			Say(Loc.F("sun.cmd.seriesTerra", terra.Samples));
		}
		Say(Loc.F("sun.cmd.seriesStart", shots.Count, folder));
		bool escaped = false;
		EventHandler onEsc = (s, e) => escaped = true;
		RhinoApp.EscapeKeyPressed += onEsc;
		try
		{
			foreach (LightShot shot in shots)
			{
				if (escaped)
				{
					break;
				}
				RhinoApp.SetCommandPrompt(shot.Counter(French));
				Say(shot.Caption(French));
				RhinoSunApply.Apply(doc, SunHostValues.For(site, shot.UnixSeconds));
				RhinoApp.Wait();
				string path = IoPath.Combine(folder, shot.FileName());
				if (terra != null)
				{
					bool made = terra.Make(shot.Local, path, out string why);
					if (!made)
					{
						Say(Loc.F("sun.cmd.seriesTerraFailed", shot.Index, why ?? ""));
						files.Add("");
					}
					else
					{
						files.Add(shot.FileName());
					}
					continue;
				}
				bool ok = RhinoSunSeries.MakePicture(doc, path, o.ImageWidth, o.ImageHeight, SeriesCapture.Render, out SeriesCapture used, out bool needsScriptRunner);
				if (!ok)
				{
					Say(Loc.F("sun.cmd.pictureFailed", shot.Index));
					files.Add("");
				}
				else
				{
					files.Add(shot.FileName());
					if (used != SeriesCapture.Render)
					{
						Say(Loc.T(needsScriptRunner ? "sun.cmd.viewportNotRender" : "sun.cmd.viewportUsed"));
					}
				}
			}
		}
		finally
		{
			RhinoApp.EscapeKeyPressed -= onEsc;
			RhinoApp.SetCommandPrompt("");
			if (!hadPrevious)
			{
				RhinoSunApply.Restore(doc);
			}
		}
		bool fr = French;
		File.WriteAllText(IoPath.Combine(folder, "series.json"), LightSeries.ManifestJson(shots, req, files, fr), new UTF8Encoding(false));
		File.WriteAllText(IoPath.Combine(folder, "series.csv"), LightSeries.ManifestCsv(shots, fr), new UTF8Encoding(false));
		string sheet = IoPath.Combine(folder, "contact-sheet.html");
		File.WriteAllText(sheet, LightSeries.ContactSheetHtml(shots, fr, SunText.F("sun.series.title", fr, site.Observer.ToString(), parsed.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))), new UTF8Encoding(false));
		Say(Loc.F(escaped ? "sun.cmd.seriesStopped" : "sun.cmd.seriesDone", files.Count(f => f.Length > 0), shots.Count, folder));
		return escaped ? Result.Cancel : Result.Success;
	}
}
