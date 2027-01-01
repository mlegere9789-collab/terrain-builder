using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Terra.Render;

/// <summary>A place of the camera: where it is, what it looks at and its vertical field of view.</summary>
public sealed class Waypoint
{
	public V3 Eye { get; set; }

	public V3 Target { get; set; }

	public double FovDeg { get; set; } = 60.0;
}

/// <summary>A named view of a batch: either a ready-made view with an azimuth, or a camera typed as eye and target.</summary>
public sealed class NamedView
{
	public string Name { get; set; }

	/// <summary>Null for a typed camera.</summary>
	public ViewKind? Preset { get; set; }

	public double? AzimuthDeg { get; set; }

	public Waypoint Camera { get; set; }
}

/// <summary>Why a views file or a path file cannot be used: a string-table key and its values.</summary>
public sealed class CameraFileException : Exception
{
	public string Key { get; }

	public object[] Values { get; }

	public CameraFileException(string key, params object[] values) : base(key)
	{
		Key = key;
		Values = values;
	}
}

/// <summary>Reading of the views file of a batch and of the waypoint file of a walkthrough, and the smooth path through the waypoints. Coordinates are scene metres, Z up.</summary>
public static class CameraPath
{
	/// <summary>Reads {"views":[{"name":"a","view":"street","azimuth":90}, {"name":"b","eye":[x,y,z],"target":[x,y,z],"fov":50}]}.</summary>
	public static List<NamedView> ReadViews(string json)
	{
		List<NamedView> list = new List<NamedView>();
		HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (JsonElement e in Items(json, "views"))
		{
			string name = e.TryGetProperty("name", out JsonElement n) && n.ValueKind == JsonValueKind.String ? n.GetString().Trim() : "";
			// the name becomes a file name: letters, digits, space, "-" and "_" only, so it can never leave the output folder
			if (name.Length == 0 || name.Length > 80 || !name.All(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_') || !names.Add(name))
			{
				throw new CameraFileException("render.out.badName", name);
			}
			NamedView v = new NamedView { Name = name };
			if (e.TryGetProperty("view", out JsonElement p))
			{
				string s = p.ValueKind == JsonValueKind.String ? p.GetString() : p.ToString();
				if (!Enum.TryParse(s, true, out ViewKind k) || !Enum.IsDefined(typeof(ViewKind), k))
				{
					throw new CameraFileException("render.out.badView", name);
				}
				v.Preset = k;
				if (e.TryGetProperty("azimuth", out JsonElement az))
				{
					v.AzimuthDeg = Number(az, name);
				}
			}
			else
			{
				v.Camera = Point(e, name);
			}
			list.Add(v);
		}
		return list;
	}

	/// <summary>Reads {"waypoints":[{"eye":[x,y,z],"target":[x,y,z],"fov":60}, ...]}; at least two.</summary>
	public static List<Waypoint> ReadPath(string json)
	{
		List<Waypoint> list = Items(json, "waypoints").Select((e, i) => Point(e, (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture))).ToList();
		if (list.Count < 2)
		{
			throw new CameraFileException("render.out.twoWaypoints");
		}
		return list;
	}

	private static List<JsonElement> Items(string json, string key)
	{
		try
		{
			using JsonDocument d = JsonDocument.Parse(json);
			if (d.RootElement.ValueKind == JsonValueKind.Object && d.RootElement.TryGetProperty(key, out JsonElement a) && a.ValueKind == JsonValueKind.Array
				&& a.GetArrayLength() > 0 && a.EnumerateArray().All(x => x.ValueKind == JsonValueKind.Object))
			{
				return a.EnumerateArray().Select(x => x.Clone()).ToList();
			}
		}
		catch (JsonException ex)
		{
			throw new CameraFileException("render.out.badFile", ex.Message);
		}
		throw new CameraFileException("render.out.badFile", "\"" + key + "\": [ {...} ]");
	}

	private static double Number(JsonElement e, string who)
	{
		if (e.ValueKind != JsonValueKind.Number || !e.TryGetDouble(out double v) || !Rm.Finite(v))
		{
			throw new CameraFileException("render.out.badCamera", who);
		}
		return v;
	}

	private static V3 Vector(JsonElement e, string key, string who)
	{
		if (!e.TryGetProperty(key, out JsonElement a) || a.ValueKind != JsonValueKind.Array || a.GetArrayLength() != 3)
		{
			throw new CameraFileException("render.out.badCamera", who);
		}
		return new V3(Number(a[0], who), Number(a[1], who), Number(a[2], who));
	}

	private static Waypoint Point(JsonElement e, string who)
	{
		Waypoint w = new Waypoint { Eye = Vector(e, "eye", who), Target = Vector(e, "target", who) };
		if (e.TryGetProperty("fov", out JsonElement f))
		{
			w.FovDeg = Number(f, who);
		}
		RenderCamera c = new RenderCamera { Eye = w.Eye, Target = w.Target, FovDeg = w.FovDeg };
		if (c.Problem() != null)
		{
			throw new CameraFileException("render.out.badCamera", who);
		}
		return w;
	}

	/// <summary>
	/// The frame at which each waypoint is reached: the first is frame 0, the last is the last frame, the others are spread by the distance travelled by the camera
	/// (so the speed is about even), and never two on one frame. Needs at least as many frames as waypoints.
	/// </summary>
	public static int[] WaypointFrames(IList<Waypoint> w, int frames)
	{
		int n = w.Count;
		if (frames < n)
		{
			throw new CameraFileException("render.out.fewFrames", frames, n);
		}
		double[] at = new double[n];
		for (int i = 1; i < n; i++)
		{
			at[i] = at[i - 1] + Math.Max(1e-6, Math.Max((w[i].Eye - w[i - 1].Eye).Length, (w[i].Target - w[i - 1].Target).Length * 0.25));
		}
		int[] k = new int[n];
		for (int i = 1; i < n; i++)
		{
			int ideal = (int)Math.Round(at[i] / at[n - 1] * (frames - 1));
			k[i] = Math.Min(Math.Max(ideal, k[i - 1] + 1), frames - n + i);
		}
		return k;
	}

	/// <summary>The cameras of all frames: a centripetal Catmull-Rom curve (no loops or cusps) through the eyes and the targets; the field of view changes evenly.</summary>
	public static List<Waypoint> Frames(IList<Waypoint> w, int frames)
	{
		int[] k = WaypointFrames(w, frames);
		List<Waypoint> r = new List<Waypoint>(frames);
		int s = 0;
		for (int i = 0; i < frames; i++)
		{
			while (s < w.Count - 2 && i >= k[s + 1])
			{
				s++;
			}
			double t = (i - k[s]) / (double)(k[s + 1] - k[s]);
			r.Add(new Waypoint
			{
				Eye = Spline(w, s, t, x => x.Eye),
				Target = Spline(w, s, t, x => x.Target),
				FovDeg = w[s].FovDeg + (w[s + 1].FovDeg - w[s].FovDeg) * t,
			});
		}
		return r;
	}

	private static V3 Spline(IList<Waypoint> w, int s, double t, Func<Waypoint, V3> pick)
	{
		V3 p1 = pick(w[s]), p2 = pick(w[s + 1]);
		if (t <= 0.0)
		{
			return p1;
		}
		if (t >= 1.0)
		{
			return p2;
		}
		// past the ends the curve is continued by mirroring the neighbouring point
		V3 p0 = s > 0 ? pick(w[s - 1]) : p1 * 2.0 - p2;
		V3 p3 = s + 2 < w.Count ? pick(w[s + 2]) : p2 * 2.0 - p1;
		double t1 = Knot(p0, p1), t2 = t1 + Knot(p1, p2), t3 = t2 + Knot(p2, p3);
		double u = t1 + (t2 - t1) * t;
		V3 a1 = Mix(p0, p1, 0.0, t1, u), a2 = Mix(p1, p2, t1, t2, u), a3 = Mix(p2, p3, t2, t3, u);
		V3 b1 = Mix(a1, a2, 0.0, t2, u), b2 = Mix(a2, a3, t1, t3, u);
		return Mix(b1, b2, t1, t2, u);
	}

	private static double Knot(V3 a, V3 b)
	{
		return Math.Max(1e-6, Math.Sqrt((b - a).Length));
	}

	private static V3 Mix(V3 a, V3 b, double ta, double tb, double u)
	{
		return a * ((tb - u) / (tb - ta)) + b * ((u - ta) / (tb - ta));
	}
}
