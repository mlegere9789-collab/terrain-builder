using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Terra.Sun;

/// <summary>Which faces of a mesh are sampled.</summary>
public enum SurfaceKind
{
	/// <summary>Near-vertical faces (the vertical component of the normal is within +-0.35).</summary>
	Facades,
	/// <summary>Faces that look up (normal z above 0.35): roofs, terraces, ground.</summary>
	Upward,
	/// <summary>Every face, whatever its orientation.</summary>
	All,
}

/// <summary>A point on a surface with its outward normal and the area it stands for.</summary>
public sealed class SamplePoint
{
	public Vec3 Position { get; }
	public Vec3 Normal { get; }
	/// <summary>Area in square model units.</summary>
	public double Area { get; }
	/// <summary>Index of the mesh the point lies on (as given to the sampler).</summary>
	public int Mesh { get; }
	/// <summary>Triangle of that mesh.</summary>
	public int Triangle { get; }

	internal SamplePoint(Vec3 p, Vec3 n, double area, int mesh, int tri)
	{
		Position = p;
		Normal = n;
		Area = area;
		Mesh = mesh;
		Triangle = tri;
	}
}

/// <summary>Generates sample points on triangle meshes at a target spacing.</summary>
public static class Sampler
{
	public const double FacadeLimit = 0.35;

	public static bool Accepts(SurfaceKind kind, Vec3 normal)
	{
		switch (kind)
		{
			case SurfaceKind.Facades: return Math.Abs(normal.Z) <= FacadeLimit;
			case SurfaceKind.Upward: return normal.Z > FacadeLimit;
			default: return true;
		}
	}

	/// <summary>Sample points at the centres of the sub-triangles of a regular subdivision of every accepted triangle: about one point per spacing x spacing of area, never fewer than one per triangle, at most 4096 per triangle.</summary>
	public static List<SamplePoint> OnMesh(TriMesh mesh, double spacing, SurfaceKind kind, int meshIndex = 0)
	{
		if (!(spacing > 0.0) || double.IsInfinity(spacing))
		{
			throw new ArgumentOutOfRangeException("spacing");
		}
		var res = new List<SamplePoint>();
		for (int t = 0; t < mesh.TriangleCount; t++)
		{
			mesh.Corners(t, out Vec3 a, out Vec3 b, out Vec3 c);
			Vec3 cross = Vec3.Cross(b - a, c - a);
			double area = 0.5 * cross.Length;
			if (area <= 0.0)
			{
				continue;
			}
			Vec3 n = cross.Unit();
			if (!Accepts(kind, n))
			{
				continue;
			}
			int m = (int)Math.Ceiling(Math.Sqrt(area) / spacing - 1e-9);
			m = Math.Max(1, Math.Min(64, m));
			double w = area / (m * m);
			// sub-triangles of row i (0..m-1): "up" triangles (i, j) and "down" triangles between them
			for (int i = 0; i < m; i++)
			{
				for (int j = 0; j < m - i; j++)
				{
					res.Add(new SamplePoint(Bary(a, b, c, m, i, j, false), n, w, meshIndex, t));
					if (j < m - i - 1)
					{
						res.Add(new SamplePoint(Bary(a, b, c, m, i, j, true), n, w, meshIndex, t));
					}
				}
			}
		}
		return res;
	}

	private static Vec3 Bary(Vec3 a, Vec3 b, Vec3 c, int m, int i, int j, bool down)
	{
		// lattice coordinates u (along a->b) and v (along a->c) of the sub-triangle centroid
		double u = (j + (down ? 2.0 / 3.0 : 1.0 / 3.0)) / m, v = (i + (down ? 2.0 / 3.0 : 1.0 / 3.0)) / m;
		return a + (b - a) * u + (c - a) * v;
	}
}

/// <summary>One position of the Sun in a study, as a model direction with the time it stands for.</summary>
public readonly struct SunStep
{
	public double UnixSeconds { get; }
	public Vec3 Direction { get; }
	/// <summary>Hours of the day this step represents.</summary>
	public double Hours { get; }
	/// <summary>Index of the study day.</summary>
	public int Day { get; }

	public SunStep(double unix, Vec3 dir, double hours, int day)
	{
		UnixSeconds = unix;
		Direction = dir;
		Hours = hours;
		Day = day;
	}
}

/// <summary>What to compute: which days, how finely, where, and the orientation of north in the model.</summary>
public sealed class SunStudyOptions
{
	public Observer Observer { get; set; }
	public ZoneInfo Zone { get; set; }
	public DateTime FirstDate { get; set; }
	public DateTime LastDate { get; set; }
	/// <summary>Use every n-th day (1 = all).</summary>
	public int DayStride { get; set; } = 1;
	/// <summary>Time step in minutes; steps inside a day are spread evenly so that the sum is exactly the length of the sunny window.</summary>
	public double StepMinutes { get; set; } = 10.0;
	/// <summary>The Sun counts only above this geometric elevation, in degrees.</summary>
	public double MinElevationDeg { get; set; } = 0.0;
	public SunFrame Frame { get; set; }
	/// <summary>Daily window of local clock hours to count, for example 9 to 17; both 0 and 24 mean the whole day.</summary>
	public double FromHour { get; set; } = 0.0;
	public double ToHour { get; set; } = 24.0;

	public void Validate()
	{
		if (Observer == null) throw new ArgumentException("observer");
		if (Zone == null) throw new ArgumentException("zone");
		if (LastDate < FirstDate) throw new ArgumentException("the last date is before the first");
		if (DayStride < 1) throw new ArgumentException("day stride");
		if (!(StepMinutes >= 0.5) || StepMinutes > 240.0) throw new ArgumentException("step must be between 0.5 and 240 minutes");
		if (!(MinElevationDeg > -20.0 && MinElevationDeg < 89.0)) throw new ArgumentException("minimum elevation");
		if (!(FromHour >= 0.0 && ToHour <= 24.0 && ToHour > FromHour)) throw new ArgumentException("hour window");
		if ((LastDate - FirstDate).TotalDays > 3660) throw new ArgumentException("more than ten years");
	}
}

/// <summary>The schedule of Sun positions of a study.</summary>
public sealed class SunSchedule
{
	public IReadOnlyList<SunStep> Steps { get; }
	/// <summary>Civil dates of the study days, in order.</summary>
	public IReadOnlyList<DateTime> Days { get; }
	/// <summary>Hours of sun above the limit on each day (within the hour window).</summary>
	public IReadOnlyList<double> SunnyHoursPerDay { get; }

	internal SunSchedule(List<SunStep> steps, List<DateTime> days, List<double> sunny)
	{
		Steps = steps;
		Days = days;
		SunnyHoursPerDay = sunny;
	}

	/// <summary>Builds the schedule: for each day the intervals above the elevation limit (found exactly), cut to the hour window, divided into steps of at most StepMinutes.</summary>
	public static SunSchedule Build(SunStudyOptions o)
	{
		o.Validate();
		var steps = new List<SunStep>();
		var days = new List<DateTime>();
		var sunny = new List<double>();
		double stepSec = o.StepMinutes * 60.0;
		int di = 0;
		for (DateTime d = o.FirstDate.Date; d <= o.LastDate.Date; d = d.AddDays(o.DayStride))
		{
			o.Zone.DayRange(d, out long start, out long end);
			if (end <= start)
			{
				continue; // a day that does not exist in the calendar of the zone
			}
			double winStart = start, winEnd = end;
			if (o.FromHour > 0.0 || o.ToHour < 24.0)
			{
				winStart = o.Zone.ToUnix(d.AddHours(o.FromHour));
				winEnd = o.ToHour >= 24.0 ? end : o.Zone.ToUnix(d.AddHours(o.ToHour));
				winStart = Math.Max(winStart, start);
				winEnd = Math.Min(winEnd, end);
			}
			double dt = DeltaT.ForDate(SunTime.FromUnix((start + end) / 2));
			var intervals = Intervals(o, start, end, dt);
			double total = 0.0;
			foreach (var iv in intervals)
			{
				double a = Math.Max(iv.Item1, winStart), b = Math.Min(iv.Item2, winEnd);
				if (b <= a)
				{
					continue;
				}
				int n = Math.Max(1, (int)Math.Ceiling((b - a) / stepSec - 1e-9));
				double h = (b - a) / n;
				for (int k = 0; k < n; k++)
				{
					double t = a + (k + 0.5) * h;
					SunPosition p = Solar.At(o.Observer, t, dt);
					steps.Add(new SunStep(t, o.Frame.SunDirection(p), h / 3600.0, di));
				}
				total += (b - a) / 3600.0;
			}
			days.Add(d);
			sunny.Add(total);
			di++;
		}
		return new SunSchedule(steps, days, sunny);
	}

	private static List<Tuple<double, double>> Intervals(SunStudyOptions o, long start, long end, double dt)
	{
		var res = new List<Tuple<double, double>>();
		var cr = SunEvents.Crossings(o.Observer, start, end, o.MinElevationDeg, dt);
		bool above = Solar.At(o.Observer, start, dt).ElevationGeometric > o.MinElevationDeg;
		double cursor = start;
		foreach (var c in cr)
		{
			if (above)
			{
				res.Add(Tuple.Create(cursor, c.unix));
			}
			above = c.rising;
			cursor = c.unix;
		}
		if (above)
		{
			res.Add(Tuple.Create(cursor, (double)end));
		}
		return res;
	}
}

/// <summary>Direct-sun results per sample point.</summary>
public sealed class SunHoursResult
{
	/// <summary>Hours of direct sunlight for each sample over the whole study.</summary>
	public double[] Hours { get; }
	/// <summary>Hours weighted by the cosine of the angle of incidence: the direct energy in "hours of normal-incidence sun".</summary>
	public double[] CosineHours { get; }
	/// <summary>Mean sunny hours of the samples on each study day, area-weighted.</summary>
	public double[] DailyMeanHours { get; }
	/// <summary>Study days.</summary>
	public IReadOnlyList<DateTime> Days { get; }
	/// <summary>Rays shot.</summary>
	public long Rays { get; }
	/// <summary>Total hours of sun above the limit over the study (the most any point can get).</summary>
	public double PossibleHours { get; }

	internal SunHoursResult(double[] h, double[] ch, double[] daily, IReadOnlyList<DateTime> days, long rays, double possible)
	{
		Hours = h;
		CosineHours = ch;
		DailyMeanHours = daily;
		Days = days;
		Rays = rays;
		PossibleHours = possible;
	}

	/// <summary>Minimum, area-weighted mean and maximum of the hours.</summary>
	public void Summary(IReadOnlyList<SamplePoint> samples, out double min, out double mean, out double max)
	{
		min = double.MaxValue;
		max = double.MinValue;
		double s = 0, w = 0;
		for (int i = 0; i < Hours.Length; i++)
		{
			min = Math.Min(min, Hours[i]);
			max = Math.Max(max, Hours[i]);
			s += Hours[i] * samples[i].Area;
			w += samples[i].Area;
		}
		if (Hours.Length == 0)
		{
			min = max = 0;
		}
		mean = w > 0 ? s / w : 0;
	}

	/// <summary>Share (0..1) of the sampled area that receives at least the given hours.</summary>
	public double FractionAtLeast(IReadOnlyList<SamplePoint> samples, double hours)
	{
		double a = 0, w = 0;
		for (int i = 0; i < Hours.Length; i++)
		{
			w += samples[i].Area;
			if (Hours[i] >= hours - 1e-9)
			{
				a += samples[i].Area;
			}
		}
		return w > 0 ? a / w : 0;
	}
}

/// <summary>Sun-hours study over any set of sample points.</summary>
public static class SunStudy
{
	/// <summary>Rays the run would shoot at most (samples x steps).</summary>
	public static long EstimateRays(int samples, int steps)
	{
		return (long)samples * steps;
	}

	/// <summary>Direct sunlight hours for every sample. A step counts for a sample when the sun is in front of the surface and nothing blocks the straight line to it. The result does not depend on the number of threads.</summary>
	public static SunHoursResult Run(ShadowScene scene, IReadOnlyList<SamplePoint> samples, SunSchedule schedule, IProgress<double> progress = null, CancellationToken cancel = default(CancellationToken), int maxThreads = 0)
	{
		int n = samples.Count;
		var hours = new double[n];
		var cosh = new double[n];
		int days = schedule.Days.Count;
		var perDay = new double[n * Math.Max(1, days)];
		var steps = schedule.Steps;
		long rays = 0;
		int done = 0;
		var po = new ParallelOptions { CancellationToken = cancel, MaxDegreeOfParallelism = maxThreads > 0 ? maxThreads : Environment.ProcessorCount };
		Parallel.For(0, n, po, i =>
		{
			SamplePoint s = samples[i];
			double h = 0, c = 0;
			long local = 0;
			for (int k = 0; k < steps.Count; k++)
			{
				SunStep st = steps[k];
				double cos = Vec3.Dot(s.Normal, st.Direction);
				if (cos <= 1e-9)
				{
					continue;
				}
				local++;
				if (scene.IsLit(s.Position, s.Normal, st.Direction))
				{
					h += st.Hours;
					c += st.Hours * cos;
					perDay[i * days + st.Day] += st.Hours;
				}
			}
			hours[i] = h;
			cosh[i] = c;
			Interlocked.Add(ref rays, local);
			int d = Interlocked.Increment(ref done);
			if (progress != null && (d % 64 == 0 || d == n))
			{
				progress.Report((double)d / n);
			}
		});
		var daily = new double[days];
		double wsum = 0;
		for (int i = 0; i < n; i++)
		{
			wsum += samples[i].Area;
		}
		for (int d = 0; d < days; d++)
		{
			double a = 0;
			for (int i = 0; i < n; i++)
			{
				a += perDay[i * days + d] * samples[i].Area;
			}
			daily[d] = wsum > 0 ? a / wsum : 0;
		}
		return new SunHoursResult(hours, cosh, daily, schedule.Days, rays, schedule.SunnyHoursPerDay.Sum());
	}
}
