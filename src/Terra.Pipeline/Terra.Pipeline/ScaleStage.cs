using System.Collections.Generic;
using System.Linq;

namespace Terra.Pipeline;

public sealed record ScaleStage(string Name, IReadOnlyList<ScalePoint> Points)
{
	public double Exponent => ScalingBench.Exponent(Points);

	public bool TooFast => double.IsNaN(Exponent);

	public bool Passes => PassesAt(1.25);

	public bool PassesAt(double maxExponent)
	{
		if (!TooFast)
		{
			return Exponent <= maxExponent;
		}
		return true;
	}

	public override string ToString()
	{
		return $"{Name,-22} {string.Join("  ", Points.Select((ScalePoint p) => $"{(double)p.Nodes / 1000000.0:F2}M:{p.Seconds:F2}s"))}  exponent {(TooFast ? ("n/a (under " + 0.05 + " s)") : Exponent.ToString("F2", System.Globalization.CultureInfo.InvariantCulture))}  {(Passes ? "ok (not worse than n log n)" : "SUPER-LINEAR")}";
	}
}
