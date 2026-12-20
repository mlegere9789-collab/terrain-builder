using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Sun;

/// <summary>A polyline of the result with a label and what it stands for.</summary>
public sealed class ResultLine
{
	/// <summary>"day", "hour", "horizon", "ring" or "spoke".</summary>
	public string Kind { get; }
	public string Label { get; }
	/// <summary>True for the solstices and equinoxes.</summary>
	public bool Special { get; }
	/// <summary>x, y, z triples.</summary>
	public double[] Points { get; }
	/// <summary>For day curves, the declination used to colour them.</summary>
	public double Declination { get; }

	public ResultLine(string kind, string label, bool special, double[] points, double declination = 0.0)
	{
		Kind = kind;
		Label = label;
		Special = special;
		Points = points;
		Declination = declination;
	}
}

/// <summary>A text label of the result at a point.</summary>
public sealed class ResultLabel
{
	public string Text { get; }
	public double X { get; }
	public double Y { get; }
	public double Z { get; }

	public ResultLabel(string text, double x, double y, double z)
	{
		Text = text;
		X = x;
		Y = y;
		Z = z;
	}
}

/// <summary>Geometry of the results as plain numbers, ready for a CAD shell to turn into curves, meshes and text.</summary>
public static class SunResultGeometry
{
	/// <summary>The sun path diagram as lines and labels, either as a flat chart in the plane z = centre.Z (north of the model up) or as a dome of radius R. The chart is centred on the given point.</summary>
	public static void SunPathLines(SunPathModel m, SunFrame frame, Vec3 center, double radius, bool dome, SkyProjection projection, bool hourLines, bool french, out List<ResultLine> lines, out List<ResultLabel> labels)
	{
		lines = new List<ResultLine>();
		labels = new List<ResultLabel>();
		Func<double, double, Vec3> at = (az, el) =>
		{
			if (dome)
			{
				return center + frame.Direction(az, Math.Max(0.0, el)) * radius;
			}
			SunPath.Project(projection, az, el, out double x, out double y);
			return center + (frame.East * x + frame.North * y) * radius;
		};
		// the horizon, elevation rings and the four directions
		var ring = new List<double>();
		for (int i = 0; i <= 120; i++)
		{
			Vec3 p = at(i * 3.0, 0.0);
			ring.Add(p.X);
			ring.Add(p.Y);
			ring.Add(p.Z);
		}
		lines.Add(new ResultLine("horizon", "0", false, ring.ToArray()));
		foreach (int el in new[] { 30, 60 })
		{
			var r = new List<double>();
			for (int i = 0; i <= 120; i++)
			{
				Vec3 p = at(i * 3.0, el);
				r.Add(p.X);
				r.Add(p.Y);
				r.Add(p.Z);
			}
			lines.Add(new ResultLine("ring", el.ToString(CultureInfo.InvariantCulture), false, r.ToArray()));
		}
		string[] dirs = { "N", "E", "S", "W" };
		for (int k = 0; k < 4; k++)
		{
			Vec3 a = at(k * 90.0, dome ? 0.0 : 90.0), b = at(k * 90.0, 0.0);
			lines.Add(new ResultLine("spoke", dirs[k], false, new[] { a.X, a.Y, a.Z, b.X, b.Y, b.Z }));
			Vec3 t = dome ? center + frame.Direction(k * 90.0, 0.0) * (radius * 1.06) : center + (frame.East * Math.Sin(k * Math.PI / 2) + frame.North * Math.Cos(k * Math.PI / 2)) * (radius * 1.08);
			labels.Add(new ResultLabel(SunText.T("sun.dir." + dirs[k], french), t.X, t.Y, t.Z));
		}
		foreach (SunPathCurve c in m.Days)
		{
			double decl = Solar.At(m.Observer, m.Zone.ToUnix(c.Date.AddHours(12))).Declination;
			string label = c.Date.Day.ToString(CultureInfo.InvariantCulture) + " " + SunText.Month(c.Date.Month, french);
			foreach (double[] piece in c.Pieces)
			{
				var pts = new List<double>();
				for (int i = 0; i + 1 < piece.Length; i += 2)
				{
					Vec3 p = at(piece[i], piece[i + 1]);
					pts.Add(p.X);
					pts.Add(p.Y);
					pts.Add(p.Z);
				}
				if (pts.Count >= 6)
				{
					lines.Add(new ResultLine("day", label, c.IsSpecial, pts.ToArray(), decl));
				}
			}
			if (c.IsSpecial)
			{
				SunPathMark top = m.Marks.Where(x => x.Date == c.Date).OrderByDescending(x => x.Elevation).FirstOrDefault();
				if (top != null)
				{
					Vec3 p = at(top.Azimuth, top.Elevation);
					labels.Add(new ResultLabel(label, p.X, p.Y, p.Z));
				}
			}
		}
		if (hourLines)
		{
			foreach (SunPathCurve c in m.Hours)
			{
				foreach (double[] piece in c.Pieces)
				{
					var pts = new List<double>();
					for (int i = 0; i + 1 < piece.Length; i += 2)
					{
						Vec3 p = at(piece[i], piece[i + 1]);
						pts.Add(p.X);
						pts.Add(p.Y);
						pts.Add(p.Z);
					}
					if (pts.Count >= 6)
					{
						lines.Add(new ResultLine("hour", c.Hour.ToString("00", CultureInfo.InvariantCulture) + "h", false, pts.ToArray()));
						int best = 0;
						for (int i = 1; 2 * i + 1 < piece.Length; i++)
						{
							if (piece[2 * i + 1] > piece[2 * best + 1])
							{
								best = i;
							}
						}
						Vec3 lp = at(piece[2 * best], piece[2 * best + 1]);
						labels.Add(new ResultLabel(c.Hour.ToString("00", CultureInfo.InvariantCulture) + "h", lp.X, lp.Y, lp.Z));
					}
				}
			}
		}
	}

	/// <summary>The outlines of the shadow as 3D polylines lying on the ground surface, lifted by a fraction of the cell size so they do not sink into it. Closed: the first point is repeated at the end.</summary>
	public static IReadOnlyList<double[]> ShadowOutlines3D(ShadowMap map, GroundSurface ground, double threshold = 0.5, double liftCells = 0.05)
	{
		var res = new List<double[]>();
		foreach (double[] xy in map.ShadowOutlines(threshold))
		{
			var p = new List<double>();
			for (int i = 0; i + 1 < xy.Length; i += 2)
			{
				ground.TryHeight(xy[i], xy[i + 1], out double z, out _);
				p.Add(xy[i]);
				p.Add(xy[i + 1]);
				p.Add(z + liftCells * map.Cell);
			}
			if (p.Count >= 3 && (p[0] != p[p.Count - 3] || p[1] != p[p.Count - 2]))
			{
				p.Add(p[0]);
				p.Add(p[1]);
				p.Add(p[2]);
			}
			res.Add(p.ToArray());
		}
		return res;
	}

	/// <summary>A coloured mesh of the cells that are at least partly in shadow: darker blue the less light they get. Vertices are not shared. Cells below <paramref name="minShadow"/> shadow are left out.</summary>
	public static void ShadowPatches(ShadowMap map, GroundSurface ground, double minShadow, double liftCells, out double[] vertices, out int[] triangles, out byte[] rgb)
	{
		var v = new List<double>();
		var t = new List<int>();
		var c = new List<byte>();
		for (int iy = 0; iy < map.Ny; iy++)
		{
			for (int ix = 0; ix < map.Nx; ix++)
			{
				int i = iy * map.Nx + ix;
				if (!map.Valid[i])
				{
					continue;
				}
				double shadow = 1.0 - map.Lit[i];
				if (shadow < minShadow)
				{
					continue;
				}
				double x0 = map.X0 + ix * map.Cell, y0 = map.Y0 + iy * map.Cell, x1 = x0 + map.Cell, y1 = y0 + map.Cell;
				int baseIndex = v.Count / 3;
				double[][] corner = { new[] { x0, y0 }, new[] { x1, y0 }, new[] { x1, y1 }, new[] { x0, y1 } };
				foreach (double[] q in corner)
				{
					ground.TryHeight(Math.Min(Math.Max(q[0], map.X0), map.X0 + map.Nx * map.Cell), Math.Min(Math.Max(q[1], map.Y0), map.Y0 + map.Ny * map.Cell), out double z, out _);
					v.Add(q[0]);
					v.Add(q[1]);
					v.Add(z + liftCells * map.Cell);
					byte r = (byte)Math.Round(60 - 40 * shadow), g = (byte)Math.Round(70 - 40 * shadow), b = (byte)Math.Round(120 - 50 * shadow);
					c.Add(r);
					c.Add(g);
					c.Add(b);
				}
				t.Add(baseIndex);
				t.Add(baseIndex + 1);
				t.Add(baseIndex + 2);
				t.Add(baseIndex);
				t.Add(baseIndex + 2);
				t.Add(baseIndex + 3);
			}
		}
		vertices = v.ToArray();
		triangles = t.ToArray();
		rgb = c.ToArray();
	}

	/// <summary>Per-triangle mean sun hours of the sampled faces, area weighted; triangles with no sample are NaN. One array per input mesh.</summary>
	public static double[][] HoursPerTriangle(IReadOnlyList<TriMesh> meshes, IReadOnlyList<SamplePoint> samples, double[] hours)
	{
		var sum = new double[meshes.Count][];
		var wsum = new double[meshes.Count][];
		for (int m = 0; m < meshes.Count; m++)
		{
			sum[m] = new double[meshes[m].TriangleCount];
			wsum[m] = new double[meshes[m].TriangleCount];
		}
		for (int i = 0; i < samples.Count; i++)
		{
			SamplePoint s = samples[i];
			sum[s.Mesh][s.Triangle] += hours[i] * s.Area;
			wsum[s.Mesh][s.Triangle] += s.Area;
		}
		var res = new double[meshes.Count][];
		for (int m = 0; m < meshes.Count; m++)
		{
			res[m] = new double[sum[m].Length];
			for (int t = 0; t < res[m].Length; t++)
			{
				res[m][t] = wsum[m][t] > 0 ? sum[m][t] / wsum[m][t] : double.NaN;
			}
		}
		return res;
	}

	/// <summary>Coloured unwelded copy of the measured triangles of a mesh: colour from the hours by the SunColors ramp scaled to <paramref name="scaleMax"/>.</summary>
	public static void HoursMesh(TriMesh mesh, double[] hoursPerTriangle, double scaleMax, out double[] vertices, out int[] triangles, out byte[] rgb, out int[] sourceTriangle)
	{
		var v = new List<double>();
		var t = new List<int>();
		var c = new List<byte>();
		var src = new List<int>();
		for (int i = 0; i < mesh.TriangleCount; i++)
		{
			double h = hoursPerTriangle[i];
			if (double.IsNaN(h))
			{
				continue;
			}
			SunColors.Ramp(scaleMax > 0 ? h / scaleMax : 0.0, out byte r, out byte g, out byte b);
			mesh.Corners(i, out Vec3 a, out Vec3 bb, out Vec3 cc);
			Vec3[] p = { a, bb, cc };
			for (int k = 0; k < 3; k++)
			{
				t.Add(v.Count / 3);
				v.Add(p[k].X);
				v.Add(p[k].Y);
				v.Add(p[k].Z);
				c.Add(r);
				c.Add(g);
				c.Add(b);
			}
			src.Add(i);
		}
		vertices = v.ToArray();
		triangles = t.ToArray();
		rgb = c.ToArray();
		sourceTriangle = src.ToArray();
	}
}
