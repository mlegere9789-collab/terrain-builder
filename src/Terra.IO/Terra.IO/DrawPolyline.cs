using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Terra.IO;

public sealed record DrawPolyline : DrawItem
{
	public IReadOnlyList<(double x, double y)> Points { get; init; }

	public bool Closed { get; init; }

	public double Elevation { get; init; }

	public IReadOnlyList<double>? Z { get; init; }

	public DrawPolyline(string Layer, IReadOnlyList<(double x, double y)> Points, bool Closed = false, double Elevation = 0.0, IReadOnlyList<double>? Z = null)
	{
		this.Points = Points;
		this.Closed = Closed;
		this.Elevation = Elevation;
		this.Z = Z;
		base._002Ector(Layer);
	}

	[CompilerGenerated]
	public void Deconstruct(out string Layer, out IReadOnlyList<(double x, double y)> Points, out bool Closed, out double Elevation, out IReadOnlyList<double>? Z)
	{
		Layer = base.Layer;
		Points = this.Points;
		Closed = this.Closed;
		Elevation = this.Elevation;
		Z = this.Z;
	}
}
