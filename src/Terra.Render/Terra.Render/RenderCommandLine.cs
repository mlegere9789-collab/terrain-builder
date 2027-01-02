using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Terra.Core;

namespace Terra.Render;

/// <summary>
/// The `terra render` command line: image, animate, export and modes. Kept in the library (like `terra materials`) so that it is tested; the CLI project only forwards its arguments.
/// The scene is the built-in demo or a city file; the place and the moment are typed (any latitude, any longitude, any time zone).
/// </summary>
public static partial class RenderCommandLine
{
	public const string UsageKey = "render.cli.usage";

	private sealed class Args
	{
		public string Command = "";
		public SourceKind Source = SourceKind.Demo;
		public string CityFile = "";
		/// <summary>The place is never assumed: latitude and longitude start as "not given" and must come from --lat/--lon, --place or the coordinate system of a city file.</summary>
		public PlaceRequest Place = new PlaceRequest { Latitude = double.NaN, Longitude = double.NaN, ElevationM = 0.0, TimeZone = "", Local = new DateTime(2026, 6, 21, 15, 0, 0) };
		public bool LatTyped;
		public bool LonTyped;
		public QualityPreset Quality = QualityPreset.Good;
		public int Width = 1280;
		public int Height;
		public double Aspect = 16.0 / 9.0;
		public ViewKind View = ViewKind.Aerial;
		public double Azimuth = 215.0;
		public int Seed = 1;
		public int Threads;
		public double Exposure;
		public double Aperture;
		public double Focus;
		public ToneMapKind ToneMap = ToneMapKind.Filmic;
		public readonly PictureEffects Effects = new PictureEffects();
		public bool Snow = true;
		public string Out = "";
		public string Hdr = "";
		/// <summary>Empty until --format is given: then the extension of --out decides (scene.glb writes a GLB), and glTF is the default only when the extension says nothing.</summary>
		public string Format = "";
		public bool Lod;
		public int Frames = 24;
		public double Fps = 24.0;
		public AnimationKind Kind = AnimationKind.Turntable;
		public bool French;
		public string Glb = "";
		// panorama, batch, walkthrough (RenderCommandLine.Outputs.cs)
		public string Cube = "";
		public int Face;
		public V3? Eye;
		public bool AspectTyped;
		public string Views = "";
		public string PathFile = "";
		public bool Stereo;
		/// <summary>Eye distance in metres; null until --ipd is given.</summary>
		public double? Ipd;
	}

	private static string T(string key, params object[] a)
	{
		string s = Localization.T(key);
		for (int i = 0; i < a.Length; i++)
		{
			s = s.Replace("{" + i.ToString(CultureInfo.InvariantCulture) + "}", Convert.ToString(a[i], CultureInfo.InvariantCulture));
		}
		return Plurals.Resolve(s, Localization.French);
	}

	/// <summary>A number written with the invariant format, in the number format of the language of the run ("47.37" is "47,37" in French).</summary>
	private static string Num(string invariantNumber)
	{
		return Localization.French ? FrFormat.FromInvariantNumber(invariantNumber) : invariantNumber;
	}

	private static double D(string s, string name)
	{
		double v;
		if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || !Rm.Finite(v))
		{
			throw new ArgumentException(T("render.cli.notNumber", name, s));
		}
		return v;
	}

	/// <summary>Reads a number and refuses it when it is outside the range (E1225).</summary>
	private static double Ranged(string s, string name, double low, double high)
	{
		double v = D(s, name);
		if (v < low || v > high)
		{
			throw new TerraException(RenderOptionMessages.E1225(name, v, low, high));
		}
		return v;
	}

	private static int I(string s, string name)
	{
		int v;
		if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
		{
			throw new ArgumentException(T("render.cli.notNumber", name, s));
		}
		return v;
	}

	private static T Enum2<T>(string s, string what) where T : struct
	{
		T v;
		if (!Enum.TryParse(s, true, out v) || !Enum.IsDefined(typeof(T), v))
		{
			throw new TerraException(RenderMessages.E1082(s, what, string.Join(", ", Enum.GetNames(typeof(T)).Select(x => x.ToLowerInvariant()))));
		}
		return v;
	}

	private static Args Parse(string[] a)
	{
		Args r = new Args();
		for (int i = 0; i < a.Length; i++)
		{
			string o = a[i];
			string Next()
			{
				if (i + 1 >= a.Length)
				{
					throw new ArgumentException(T("render.cli.needsValue", o));
				}
				return a[++i];
			}
			switch (o)
			{
				case "render":
					break;
				case "image":
				case "export":
				case "animate":
				case "modes":
				case "panorama":
				case "batch":
				case "walkthrough":
					r.Command = o;
					break;
				case "--cube":
					r.Cube = Next();
					break;
				case "--face":
					r.Face = I(Next(), o);
					break;
				case "--eye":
					{
						string[] p = Next().Split(',');
						if (p.Length != 3)
						{
							throw new ArgumentException(T("render.cli.notNumber", o, a[i]));
						}
						r.Eye = new V3(D(p[0], o), D(p[1], o), D(p[2], o));
						break;
					}
				case "--views":
					r.Views = Next();
					break;
				case "--path":
					r.PathFile = Next();
					break;
				case "--demo":
					r.Source = SourceKind.Demo;
					break;
				case "--city":
					r.Source = SourceKind.City;
					r.CityFile = Next();
					break;
				case "--lat":
					r.Place.Latitude = D(Next(), o);
					r.LatTyped = true;
					break;
				case "--lon":
					r.Place.Longitude = D(Next(), o);
					r.LonTyped = true;
					break;
				case "--place":
					{
						string v = Next();
						Terra.Geodesy.LocationFix fix = Terra.Geodesy.LocationParser.Parse(v);
						r.Place.Latitude = fix.Lat;
						r.Place.Longitude = fix.Lon;
						r.LatTyped = true;
						r.LonTyped = true;
						break;
					}
				case "--elev":
					r.Place.ElevationM = Ranged(Next(), o, -500.0, 9000.0);
					break;
				case "--tz":
					r.Place.TimeZone = Next();
					break;
				case "--north":
					r.Place.NorthAngleDeg = Ranged(Next(), o, -360.0, 360.0);
					r.Place.NorthTyped = true;
					break;
				case "--date":
					{
						string v = Next();
						DateTime day;
						if (!DateTime.TryParseExact(v, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day))
						{
							throw new TerraException(Terra.Sun.SunMessages.E1105("Sun.Date", v));
						}
						r.Place.Local = day.Date + r.Place.Local.TimeOfDay;
						break;
					}
				case "--time":
					{
						string v = Next();
						DateTime t;
						if (!DateTime.TryParseExact(v, "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out t))
						{
							throw new TerraException(Terra.Sun.SunMessages.E1105("Sun.Time", v));
						}
						r.Place.Local = r.Place.Local.Date + t.TimeOfDay;
						break;
					}
				case "--turbidity":
					r.Place.Turbidity = Ranged(Next(), o, 1.7, 10.0);
					break;
				case "--cloud":
					r.Place.CloudCover = Ranged(Next(), o, 0.0, 1.0);
					break;
				case "--albedo":
					r.Place.GroundAlbedo = Ranged(Next(), o, 0.0, 1.0);
					break;
				case "--moon":
					r.Place.Moon = true;
					break;
				case "--quality":
					r.Quality = Enum2<QualityPreset>(Next(), "quality");
					break;
				case "--width":
					r.Width = I(Next(), o);
					break;
				case "--height":
					r.Height = I(Next(), o);
					break;
				case "--aspect":
					{
						string v = Next();
						r.AspectTyped = true;
						string[] p = v.Split(':');
						r.Aspect = p.Length == 2 ? D(p[0], o) / Math.Max(1E-12, Math.Abs(D(p[1], o))) : D(v, o);
						if (!(r.Aspect >= 0.05 && r.Aspect <= 20.0))
						{
							throw new TerraException(RenderOptionMessages.E1225(o, r.Aspect, 0.05, 20.0));
						}
						break;
					}
				case "--view":
					r.View = Enum2<ViewKind>(Next(), "view");
					break;
				case "--azimuth":
					r.Azimuth = Ranged(Next(), o, -360.0, 360.0);
					break;
				case "--seed":
					r.Seed = I(Next(), o);
					break;
				case "--threads":
					r.Threads = I(Next(), o);
					break;
				case "--exposure":
					r.Exposure = Ranged(Next(), o, -8.0, 8.0);
					break;
				case "--aperture":
					r.Aperture = Ranged(Next(), o, 0.0, 10.0);
					break;
				case "--focus":
					r.Focus = Ranged(Next(), o, 0.0, 100000.0);
					break;
				case "--tonemap":
					r.ToneMap = Enum2<ToneMapKind>(Next(), "tone curve");
					break;
				case "--white-balance":
					r.Effects.WhiteBalanceK = Ranged(Next(), o, 2000.0, 15000.0);
					break;
				case "--bloom":
					r.Effects.Bloom = Ranged(Next(), o, 0.0, 1.0);
					break;
				case "--vignette":
					r.Effects.Vignette = Ranged(Next(), o, 0.0, 1.0);
					break;
				case "--stereo":
					r.Stereo = true;
					break;
				case "--ipd":
					r.Ipd = Ranged(Next(), o, 0.0, StereoRig.MaxEyeDistanceM);
					break;
				case "--flare":
					r.Effects.Flare = true;
					break;
				case "--fog":
					r.Place.FogVisibilityM = Ranged(Next(), o, 0.0, 1000000.0);
					break;
				case "--clouds":
					r.Place.Clouds = Ranged(Next(), o, 0.0, 1.0);
					break;
				case "--snow":
					r.Snow = Next().ToLowerInvariant() != "off";
					break;
				case "--out":
					r.Out = Next();
					break;
				case "--hdr":
					r.Hdr = Next();
					break;
				case "--format":
					r.Format = Next().ToLowerInvariant();
					break;
				case "--lod":
					{
						// "--lod" alone switches the simplification on; "--lod 0" / "--lod off" switches it off (QC-8 m7: "--lod 0" answered "Unknown option 0.")
						r.Lod = true;
						if (i + 1 < a.Length && !a[i + 1].StartsWith("-", StringComparison.Ordinal) && a[i + 1].Length <= 5)
						{
							string v = a[i + 1].ToLowerInvariant();
							if (v == "0" || v == "off" || v == "no" || v == "false" || v == "non")
							{
								r.Lod = false;
								i++;
							}
							else if (v == "1" || v == "on" || v == "yes" || v == "true" || v == "oui")
							{
								i++;
							}
						}
						break;
					}
				case "--frames":
					r.Frames = I(Next(), o);
					break;
				case "--fps":
					r.Fps = D(Next(), o);
					break;
				case "--kind":
					r.Kind = Enum2<AnimationKind>(Next(), "kind");
					break;
				case "--glb":
					r.Glb = Next();
					break;
				case "--lang":
					r.French = Next().ToLowerInvariant() == "fr";
					break;
				case "--french":
					r.French = true;
					break;
				default:
					throw new ArgumentException(T("render.cli.unknown", o));
			}
		}
		r.Place.CloudSeed = r.Seed;
		return r;
	}

	private static void ApplyPicture(Args a, RenderScene scene)
	{
		scene.ExposureEv = a.Exposure;
		scene.Camera.LensRadius = a.Aperture;
		scene.Camera.FocusDistance = a.Focus;
		scene.Effects = a.Effects.Clone();
	}

	/// <summary>Checks what was typed about the place before anything is built: ranges, the time zone name, and that a place exists (never assumed).</summary>
	private static void CheckPlace(Args a)
	{
		if (a.LatTyped != a.LonTyped)
		{
			throw new TerraException(RenderInputMessages.E1152(a.LatTyped ? "--lon" : "--lat"));
		}
		if (a.LatTyped && !(Math.Abs(a.Place.Latitude) <= 90.0))
		{
			throw new TerraException(RenderInputMessages.E1154("--lat", a.Place.Latitude));
		}
		if (a.LonTyped && !(Math.Abs(a.Place.Longitude) <= 180.0))
		{
			throw new TerraException(RenderInputMessages.E1154("--lon", a.Place.Longitude));
		}
		if (!string.IsNullOrWhiteSpace(a.Place.TimeZone) && Terra.Sun.TimeZoneDb.Find(a.Place.TimeZone.Trim()) == null)
		{
			throw new TerraException(RenderInputMessages.E1153(a.Place.TimeZone.Trim()));
		}
		a.Place.TimeZone = (a.Place.TimeZone ?? "").Trim();
	}

	private static bool HasMoon(RenderScene scene)
	{
		return scene.Sky != null && scene.Sky.Moon && scene.Place != null;
	}

	private static void PrintPlace(RenderScene scene, TextWriter o)
	{
		if (scene.Place == null)
		{
			return;
		}
		ScenePlace p = scene.Place;
		o.WriteLine(T("render.cli.placeUsed", Num(Rm.Inv(p.Latitude, "0.####")), Num(Rm.Inv(p.Longitude, "0.####")), T("render.cli.basis." + (p.Basis == "model" ? "model" : "typed")), p.TimeZone, p.Local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)));
		if (HasMoon(scene))
		{
			o.WriteLine(T("render.cli.moon", Rm.Inv(p.MoonAzimuthDeg, "0"), Num(Rm.Inv(p.MoonElevationDeg, "0.#")), Rm.Inv(p.MoonIlluminatedFraction * 100.0, "0")));
		}
	}

	public static int Run(string[] args, TextWriter output, TextWriter error)
	{
		bool french = args.Contains("--french") || (args.Contains("--lang") && args.Length > Array.IndexOf(args, "--lang") + 1 && args[Array.IndexOf(args, "--lang") + 1] == "fr");
		bool before = Localization.French;
		Localization.French = french;
		try
		{
			Args a = Parse(args);
			if (a.Command.Length > 0 && a.Command != "modes")
			{
				CheckPlace(a);
			}
			string refused = a.Command.Length > 0 ? RefusedLens(a) : null;
			if (refused != null)
			{
				error.WriteLine(T(refused));
				return 2;
			}
			switch (a.Command)
			{
				case "modes":
					return Modes(a, output);
				case "image":
					return Image(a, output, error);
				case "export":
					return Export(a, output, error);
				case "animate":
					return Animate(a, output, error);
				case "panorama":
					return Panorama(a, output, error);
				case "batch":
					return Batch(a, output, error);
				case "walkthrough":
					return Walkthrough(a, output, error);
				default:
					error.WriteLine(T(UsageKey));
					error.WriteLine(T("render.out.usage"));
					error.WriteLine(T("render.stereo.usage"));
					return 2;
			}
		}
		catch (CameraFileException ex)
		{
			error.WriteLine(T(ex.Key, ex.Values));
			return 2;
		}
		catch (ArgumentException ex)
		{
			error.WriteLine(ex.Message);
			return 2;
		}
		catch (TerraException ex)
		{
			error.WriteLine(ex.Msg.ToString());
			return 3;
		}
		finally
		{
			Localization.French = before;
		}
	}

	private static string Phrase(double seconds)
	{
		RenderEstimator.Describe(seconds, out string unit, out double v);
		return T("render.time." + unit, Num(Rm.Inv(v, "0.#")));
	}

	private static int Modes(Args a, TextWriter o)
	{
		o.WriteLine(T("render.cli.presets"));
		foreach (QualityPreset p in Enum.GetValues(typeof(QualityPreset)))
		{
			QualityPlan q = QualityPlan.Create(p, a.Width, (int)Math.Round(a.Width / a.Aspect));
			double sec = RenderEstimator.Estimate(300000, q, a.Threads);
			o.WriteLine(p.ToString().ToLowerInvariant() + "\t" + T("render.preset." + p) + "\t" + q.Width.ToString(CultureInfo.InvariantCulture) + "x" + q.Height.ToString(CultureInfo.InvariantCulture) + ", " + q.Samples.ToString(CultureInfo.InvariantCulture) + " " + T("render.cli.samples") + "\t" + T("render.cli.estimate", Phrase(sec)));
		}
		o.WriteLine(T("render.cli.views"));
		foreach (ViewKind v in Enum.GetValues(typeof(ViewKind)))
		{
			o.WriteLine(v.ToString().ToLowerInvariant() + "\t" + T("render.view." + v));
		}
		o.WriteLine(T("render.cli.formats"));
		foreach (string f in SceneExporter.Formats)
		{
			o.WriteLine(f + "\t" + T("render.format." + f));
		}
		o.WriteLine(T("render.cli.kinds"));
		foreach (AnimationKind k in Enum.GetValues(typeof(AnimationKind)))
		{
			o.WriteLine(k.ToString().ToLowerInvariant() + "\t" + T("render.kind." + k));
		}
		return 0;
	}

	private static QualityPlan PlanOf(Args a)
	{
		int h = a.Height > 0 ? a.Height : (int)Math.Round(a.Width / a.Aspect);
		return QualityPlan.Create(a.Quality, a.Width, h);
	}

	private static RenderScene SceneOf(Args a, QualityPlan plan, List<Msg> messages)
	{
		if (a.Source == SourceKind.City && !File.Exists(a.CityFile))
		{
			throw new TerraException(RenderMessages.E1094(a.CityFile));
		}
		RequirePlace(a);
		return SceneSource.Build(a.Source, a.CityFile, a.Place, plan, a.View, a.Azimuth, a.Snow, a.Seed, messages);
	}

	/// <summary>The demo scene has no coordinate system to take a place from: without --lat and --lon (or --place) the command refuses instead of choosing a place.</summary>
	private static void RequirePlace(Args a)
	{
		if (!a.LatTyped && a.Source != SourceKind.City)
		{
			throw new TerraException(RenderInputMessages.E1152("--lat, --lon, --place"));
		}
	}

	private static void Print(IEnumerable<Msg> msgs, TextWriter w)
	{
		foreach (Msg m in msgs)
		{
			w.WriteLine(m.ToString());
		}
	}

	private static int Image(Args a, TextWriter o, TextWriter e)
	{
		if (a.Out.Length == 0)
		{
			e.WriteLine(T("render.cli.needOut"));
			return 2;
		}
		QualityPlan plan = PlanOf(a);
		List<Msg> msgs = new List<Msg>();
		Msg bad = RenderPipeline.CheckPlan(plan) ?? RenderMemory.Check(plan, a.Hdr.Length > 0);
		if (bad != null)
		{
			e.WriteLine(bad.ToString());
			return 3;
		}
		RenderScene scene = SceneOf(a, plan, msgs);
		ApplyPicture(a, scene);
		if (scene.Place == null)
		{
			// the place could not be used (not typed, and not found from the model): say that, not that the scene is empty
			Print(msgs, e);
			if (!msgs.Any(m => m.Code == "E1152" || m.Code == "E1104" || m.Code == "E1108"))
			{
				e.WriteLine(RenderInputMessages.E1152(a.CityFile).ToString());
			}
			return 3;
		}
		if (scene.Instances.Count == 0)
		{
			Print(msgs, e);
			e.WriteLine(RenderMessages.E1080().ToString());
			return 3;
		}
		PrintPlace(scene, o);
		o.WriteLine(T("render.cli.estimate", Phrase((a.Stereo ? 2.0 : 1.0) * RenderEstimator.Estimate(scene.TriangleCount, plan, a.Threads))));
		o.WriteLine(T("render.cli.memory", RenderMemory.Describe(RenderMemory.Bytes(plan, a.Hdr.Length > 0), Localization.French)));
		if (a.Stereo)
		{
			Print(msgs, o);
			return StereoShot(scene, scene.Camera, plan, a, scene.Camera.Kind == CameraKind.Panorama, a.Out, a.Hdr, a.ToneMap, o, e);
		}
		ImageOutcome r = RenderPipeline.RenderImage(scene, plan, a.Seed, a.Threads, CancellationToken.None, null, a.ToneMap);
		msgs.AddRange(r.Messages);
		Print(msgs, o);
		if (!r.Ok)
		{
			return 3;
		}
		Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(a.Out)));
		File.WriteAllBytes(a.Out, r.Result.ToPng());
		o.WriteLine(T("render.cli.wrote", a.Out));
		if (a.Hdr.Length > 0)
		{
			File.WriteAllBytes(a.Hdr, r.Result.ToRadianceHdr());
			o.WriteLine(T("render.cli.wrote", a.Hdr));
		}
		return 0;
	}

	private static int Export(Args a, TextWriter o, TextWriter e)
	{
		if (a.Out.Length == 0)
		{
			e.WriteLine(T("render.cli.needOut"));
			return 2;
		}
		QualityPlan plan = PlanOf(a);
		List<Msg> msgs = new List<Msg>();
		RenderScene scene = SceneOf(a, plan, msgs);
		PrintPlace(scene, o);
		string format = SceneExporter.ChooseFormat(a.Format, a.Out, out bool fromExtension);
		if (fromExtension)
		{
			msgs.Add(RenderMessages.I1170(format, Path.GetExtension(a.Out)));
		}
		SceneExporter.Result r = SceneExporter.Export(scene, format, a.Out, a.Lod, plan.TriangleBudget);
		msgs.AddRange(r.Messages);
		Print(msgs, o);
		if (!r.Ok)
		{
			return 3;
		}
		foreach (string f in r.Files)
		{
			o.WriteLine(T("render.cli.wrote", f));
		}
		return 0;
	}

	private static int Animate(Args a, TextWriter o, TextWriter e)
	{
		if (a.Out.Length == 0)
		{
			e.WriteLine(T("render.cli.needOut"));
			return 2;
		}
		QualityPlan plan = PlanOf(a);
		List<Msg> msgs = new List<Msg>();
		AnimationPlan ap;
		List<Msg> dayMsgs = new List<Msg>();
		switch (a.Kind)
		{
			case AnimationKind.Year:
				ap = AnimationPlanner.Year(a.Place.Local, a.Frames, a.Fps);
				break;
			case AnimationKind.Day:
				ap = AnimationPlanner.Day(a.Place, a.Frames, a.Fps, out dayMsgs);
				break;
			default:
				ap = AnimationPlanner.Turntable(a.Frames, a.Fps);
				break;
		}
		msgs.AddRange(dayMsgs);
		RenderScene firstPlace = null;
		Func<FramePlan, RenderScene> make = f =>
		{
			PlaceRequest pr = a.Place.Clone();
			if (a.Kind != AnimationKind.Turntable)
			{
				pr.Local = f.Local;
			}
			RenderScene s = SceneSource.Build(a.Source, a.CityFile, pr, plan, a.View, a.Azimuth, a.Snow, a.Seed, msgs);
			ApplyPicture(a, s);
			if (firstPlace == null && s.Place != null)
			{
				firstPlace = s;
				PrintPlace(s, o);
			}
			return s;
		};
		if (a.Source == SourceKind.City && !File.Exists(a.CityFile))
		{
			throw new TerraException(RenderMessages.E1094(a.CityFile));
		}
		RequirePlace(a);
		PlaceRequest start = a.Place.Clone();
		if (a.Kind != AnimationKind.Turntable)
		{
			start.Local = ap.Items[0].Local;
		}
		AnimationOutcome r = AnimationRunner.Run(ap, make, start, plan, a.Out, a.Seed, a.Threads, CancellationToken.None, p => o.WriteLine(T("render.cli.frame", p.Frame, p.Frames)), a.ToneMap);
		msgs.AddRange(r.Messages);
		Print(msgs, o);
		if (a.Glb.Length > 0 && r.FramesDone > 0)
		{
			RenderScene s0 = make(ap.Items[0]);
			GltfOptions go = new GltfOptions { Binary = true, AnimationName = a.Kind.ToString() };
			AnimationPlanner.ToKeys(s0, ap, start, go.CameraPath, go.SunPath);
			foreach (string f in GltfWriter.Write(s0, a.Glb, go))
			{
				o.WriteLine(T("render.cli.wrote", f));
			}
		}
		return r.FramesDone > 0 ? 0 : 3;
	}
}
