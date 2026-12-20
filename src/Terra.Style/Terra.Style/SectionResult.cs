using System.Collections.Generic;
using System.Linq;

namespace Terra.Style;

public sealed class SectionResult
{
	public List<(double x, double y)> Path { get; init; } = new List<(double, double)>();


	public double PathLength { get; init; }

	public List<List<ProfilePoint>> Runs { get; init; } = new List<List<ProfilePoint>>();


	public List<Polyline> Lines { get; init; } = new List<Polyline>();


	public IEnumerable<ProfilePoint> Profile => Runs.SelectMany((List<ProfilePoint> r) => r);

	public List<(double from, double to)> Gaps { get; init; } = new List<(double, double)>();


	public bool HasGaps => Gaps.Count > 0;

	public double MinZ
	{
		get
		{
			if (Runs.Count != 0)
			{
				return Profile.Min((ProfilePoint p) => p.Z);
			}
			return double.NaN;
		}
	}

	public double MaxZ
	{
		get
		{
			if (Runs.Count != 0)
			{
				return Profile.Max((ProfilePoint p) => p.Z);
			}
			return double.NaN;
		}
	}

	public double TotalAscent { get; init; }

	public double TotalDescent { get; init; }

	public double Length3D { get; init; }

	public double ZAt(double distance)
	{
		foreach (List<ProfilePoint> run in Runs)
		{
			if (distance < run[0].Distance - 1E-12)
			{
				continue;
			}
			if (distance > run[run.Count - 1].Distance + 1E-12)
			{
				continue;
			}
			for (int i = 1; i < run.Count; i++)
			{
				if (distance <= run[i].Distance + 1E-12)
				{
					double num = run[i].Distance - run[i - 1].Distance;
					return (num <= 0.0) ? run[i].Z : (run[i - 1].Z + (run[i].Z - run[i - 1].Z) * (distance - run[i - 1].Distance) / num);
				}
			}
		}
		return double.NaN;
	}
}
