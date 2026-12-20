using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Figures;
using Xunit;

namespace Terra.Tests.Figures;

internal static class Kit
{
	public static readonly FigureActivity[] AllActivities = Enum.GetValues(typeof(FigureActivity)).Cast<FigureActivity>().ToArray();

	public static readonly double[] Ages = { 0.5, 1.5, 3, 6, 10, 14, 18, 25, 45, 70, 90 };

	public static FigurePersonOptions Person(double age = 35, FigureSex sex = FigureSex.Male, FigureActivity act = FigureActivity.Stand, double phase = 0.3, double intensity = 0.5)
	{
		return new FigurePersonOptions { Age = age, Sex = sex, Activity = act, Phase = phase, Intensity = intensity };
	}

	public static string RepoRoot()
	{
		string dir = AppContext.BaseDirectory;
		while (dir != null && !File.Exists(Path.Combine(dir, "Terrain.sln")))
		{
			dir = Path.GetDirectoryName(dir);
		}
		Assert.NotNull(dir);
		return dir;
	}

	public static string Source(string relative) => File.ReadAllText(Path.Combine(RepoRoot(), relative.Replace('/', Path.DirectorySeparatorChar)));

	/// <summary>Welds vertices by position inside a shell and counts, for every edge, how many triangles use it.</summary>
	public static (int edges, int open, int overShared, int degenerate) Topology(FigureMesh m, int shell)
	{
		ShellInfo s = m.Shells[shell];
		Dictionary<(long, long, long), int> weld = new Dictionary<(long, long, long), int>();
		Func<int, int> id = v =>
		{
			V3 p = m.Vertex(v);
			(long, long, long) k = ((long)Math.Round(p.X * 1e6), (long)Math.Round(p.Y * 1e6), (long)Math.Round(p.Z * 1e6));
			if (!weld.TryGetValue(k, out int w))
			{
				w = weld.Count;
				weld[k] = w;
			}
			return w;
		};
		Dictionary<(int, int), int> edges = new Dictionary<(int, int), int>();
		int degenerate = 0;
		for (int t = s.FirstTriangle; t < s.FirstTriangle + s.TriangleCount; t++)
		{
			int a = id(m.Triangles[t * 3]), b = id(m.Triangles[t * 3 + 1]), c = id(m.Triangles[t * 3 + 2]);
			if (a == b || b == c || a == c || m.TriangleArea(t) < 1e-11)
			{
				degenerate++;
				continue;
			}
			foreach ((int, int) e in new[] { (a, b), (b, c), (c, a) })
			{
				// directed edge: a closed consistently oriented surface uses each directed edge once and its reverse once
				edges.TryGetValue(e, out int n);
				edges[e] = n + 1;
			}
		}
		int open = 0, over = 0;
		foreach (KeyValuePair<(int, int), int> kv in edges)
		{
			edges.TryGetValue((kv.Key.Item2, kv.Key.Item1), out int rev);
			if (rev != kv.Value)
			{
				open++;
			}
			if (kv.Value > 1)
			{
				over++;
			}
		}
		return (edges.Count, open, over, degenerate);
	}

	// segment mass fractions of the body (Dempster / Winter) used for the centre of mass
	public static V3 CentreOfMass(PersonFigure f)
	{
		WorldPose w = f.World;
		HumanBody b = f.Body;
		V3 sum = V3.Zero;
		double total = 0;
		Action<V3, double> add = (p, m) => { sum = sum + p * m; total += m; };
		add((w.Pos[b.Pelvis] + w.Pos[b.Neck]) * 0.5, 0.497);
		add(w.Pos[b.Head] + w.Rot[b.Head].Rotate(new V3(0, 0, 0.45 * f.Body.D.HeadHeight)), 0.081);
		for (int s = 0; s < 2; s++)
		{
			add(V3.Lerp(w.Pos[b.Shoulder[s]], w.Pos[b.Elbow[s]], 0.436), 0.028);
			add(V3.Lerp(w.Pos[b.Elbow[s]], w.Pos[b.Wrist[s]], 0.430), 0.016);
			add(V3.Lerp(w.Pos[b.Wrist[s]], w.Marker("Fingertip" + (s == 0 ? "R" : "L")), 0.5), 0.006);
			add(V3.Lerp(w.Pos[b.Hip[s]], w.Pos[b.Knee[s]], 0.433), 0.100);
			add(V3.Lerp(w.Pos[b.Knee[s]], w.Pos[b.Ankle[s]], 0.433), 0.0465);
			add((w.Marker("FootBottom" + (s == 0 ? "R" : "L")) + w.Marker("ToeTip" + (s == 0 ? "R" : "L"))) * 0.5, 0.0145);
		}
		return sum / total;
	}

	/// <summary>Distance from a point to the convex hull of the points in the plan (0 when inside).</summary>
	public static double DistanceToHull(IList<V3> pts, V3 p)
	{
		List<(double x, double y)> h = Hull(pts.Select(q => (q.X, q.Y)).ToList());
		if (h.Count == 0)
		{
			return double.MaxValue;
		}
		if (h.Count == 1)
		{
			return Math.Sqrt((p.X - h[0].x) * (p.X - h[0].x) + (p.Y - h[0].y) * (p.Y - h[0].y));
		}
		bool inside = true;
		double best = double.MaxValue;
		for (int i = 0; i < h.Count; i++)
		{
			(double x, double y) a = h[i], b = h[(i + 1) % h.Count];
			double cross = (b.x - a.x) * (p.Y - a.y) - (b.y - a.y) * (p.X - a.x);
			if (cross < 0)
			{
				inside = false;
			}
			double dx = b.x - a.x, dy = b.y - a.y;
			double l2 = dx * dx + dy * dy;
			double t = l2 < 1e-12 ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.x) * dx + (p.Y - a.y) * dy) / l2));
			double px = a.x + t * dx - p.X, py = a.y + t * dy - p.Y;
			best = Math.Min(best, Math.Sqrt(px * px + py * py));
		}
		return inside ? 0 : best;
	}

	private static List<(double x, double y)> Hull(List<(double x, double y)> pts)
	{
		pts = pts.Distinct().OrderBy(p => p.x).ThenBy(p => p.y).ToList();
		if (pts.Count <= 2)
		{
			return pts;
		}
		Func<(double x, double y), (double x, double y), (double x, double y), double> cross = (o, a, b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
		List<(double x, double y)> lower = new List<(double x, double y)>();
		foreach (var p in pts)
		{
			while (lower.Count >= 2 && cross(lower[lower.Count - 2], lower[lower.Count - 1], p) <= 0)
			{
				lower.RemoveAt(lower.Count - 1);
			}
			lower.Add(p);
		}
		List<(double x, double y)> upper = new List<(double x, double y)>();
		for (int i = pts.Count - 1; i >= 0; i--)
		{
			var p = pts[i];
			while (upper.Count >= 2 && cross(upper[upper.Count - 2], upper[upper.Count - 1], p) <= 0)
			{
				upper.RemoveAt(upper.Count - 1);
			}
			upper.Add(p);
		}
		lower.RemoveAt(lower.Count - 1);
		upper.RemoveAt(upper.Count - 1);
		lower.AddRange(upper);
		return lower;
	}
}
