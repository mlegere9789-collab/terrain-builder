using System.Runtime.CompilerServices;

namespace Terra.IO;

public sealed record DrawLine : DrawItem
{
	public double X0 { get; init; }

	public double Y0 { get; init; }

	public double X1 { get; init; }

	public double Y1 { get; init; }

	public DrawLine(string Layer, double X0, double Y0, double X1, double Y1)
	{
		this.X0 = X0;
		this.Y0 = Y0;
		this.X1 = X1;
		this.Y1 = Y1;
		base._002Ector(Layer);
	}

	[CompilerGenerated]
	public void Deconstruct(out string Layer, out double X0, out double Y0, out double X1, out double Y1)
	{
		Layer = base.Layer;
		X0 = this.X0;
		Y0 = this.Y0;
		X1 = this.X1;
		Y1 = this.Y1;
	}
}
