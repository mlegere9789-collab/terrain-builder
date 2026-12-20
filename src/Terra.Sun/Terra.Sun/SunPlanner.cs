using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Sun;

/// <summary>Size facts of the model that drive the automatic choices.</summary>
public sealed class SceneStats
{
	/// <summary>Diagonal of the bounding box of everything, model units.</summary>
	public double Diagonal { get; set; }
	/// <summary>Area of the faces that will be measured (after the surface filter), square model units.</summary>
	public double ReceiverArea { get; set; }
	/// <summary>Triangles that cast shadows.</summary>
	public int Triangles { get; set; }
}

/// <summary>The decisions made for one study run.</summary>
public sealed class StudyPlan
{
	public SunStudyOptions Study { get; internal set; }
	public double SampleSpacing { get; internal set; }
	public double CellSize { get; internal set; }
	public int Supersample { get; internal set; }
	public double StepMinutes { get; internal set; }
	public int DayStride { get; internal set; }
	public int Steps { get; internal set; }
	public int Days { get; internal set; }
	public long EstimatedSamples { get; internal set; }
	public long EstimatedRays { get; internal set; }
	public IReadOnlyList<Msg> Messages { get; internal set; }
}

/// <summary>Chooses sampling density and time steps so that a study finishes in reasonable time on any model size, and says so when it had to coarsen the request.</summary>
public static class SunPlanner
{
	/// <summary>Rays a study may shoot before the plan coarsens it. About two minutes on four cores.</summary>
	public const long DefaultMaxRays = 120000000L;
	public const double TargetSamples = 15000.0;
	public const int MaxStepMinutes = 60;

	/// <summary>The spacing between measuring points: the setting, or chosen so that about 15 000 points cover the receiving faces, limited to between a three-thousandth and a quarter of the model diagonal.</summary>
	public static double SpacingFor(SceneStats s, SunOptions o)
	{
		if (o.SampleSpacing > 0.0)
		{
			return o.SampleSpacing;
		}
		double d = Math.Max(s.Diagonal, 1e-6);
		double auto = s.ReceiverArea > 0.0 ? Math.Sqrt(s.ReceiverArea / TargetSamples) : d / 100.0;
		return Math.Max(d / 3000.0, Math.Min(d / 4.0, auto));
	}

	/// <summary>The ground map cell size: the setting, or a four-hundredth of the diagonal.</summary>
	public static double CellFor(SceneStats s, SunOptions o)
	{
		if (o.CellSize > 0.0)
		{
			return o.CellSize;
		}
		return Math.Max(s.Diagonal, 1e-6) / 400.0;
	}

	public static StudyPlan Plan(SceneStats stats, SunOptions o, SunSite site, SunInput.Parsed parsed, long maxRays = DefaultMaxRays)
	{
		var msgs = new List<Msg>();
		double spacing = SpacingFor(stats, o);
		long samples = (long)Math.Ceiling(stats.ReceiverArea / (spacing * spacing));
		samples = Math.Max(samples, 1);
		double step = o.StepMinutes;
		int stride = o.DayStride;
		SunStudyOptions so = null;
		SunSchedule sched = null;
		bool coarsened = false;
		long firstRays = -1;
		for (int guard = 0; guard < 40; guard++)
		{
			so = new SunStudyOptions
			{
				Observer = site.Observer,
				Zone = site.Zone,
				FirstDate = parsed.FirstDate,
				LastDate = parsed.LastDate,
				DayStride = stride,
				StepMinutes = step,
				MinElevationDeg = o.MinElevationDeg,
				Frame = site.Frame,
				FromHour = o.FromHour,
				ToHour = o.ToHour,
			};
			sched = SunSchedule.Build(so);
			long rays = samples * sched.Steps.Count;
			if (firstRays < 0)
			{
				firstRays = rays;
			}
			if (rays <= maxRays)
			{
				break;
			}
			coarsened = true;
			if (step < MaxStepMinutes)
			{
				step = Math.Min(MaxStepMinutes, step * 2.0);
			}
			else if (stride < 60)
			{
				stride = Math.Min(60, stride * 2);
			}
			else
			{
				break;
			}
		}
		long total = samples * sched.Steps.Count;
		if (coarsened)
		{
			msgs.Add(SunMessages.W1107(firstRays / 1e6, step, maxRays / 1e6));
		}
		return new StudyPlan
		{
			Study = so,
			SampleSpacing = spacing,
			CellSize = CellFor(stats, o),
			Supersample = Math.Max(1, Math.Min(6, o.Supersample)),
			StepMinutes = step,
			DayStride = stride,
			Steps = sched.Steps.Count,
			Days = sched.Days.Count,
			EstimatedSamples = samples,
			EstimatedRays = total,
			Messages = msgs,
		};
	}
}
