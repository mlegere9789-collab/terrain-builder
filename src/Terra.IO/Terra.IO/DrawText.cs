using System.Runtime.CompilerServices;

namespace Terra.IO;

public sealed record DrawText : DrawItem
{
	public double X { get; init; }

	public double Y { get; init; }

	public double Height { get; init; }

	public double RotationDeg { get; init; }

	public string Text { get; init; }

	public bool Centered { get; init; }

	public DrawText(string Layer, double X, double Y, double Height, double RotationDeg, string Text, bool Centered = false)
	{
		this.X = X;
		this.Y = Y;
		this.Height = Height;
		this.RotationDeg = RotationDeg;
		this.Text = Text;
		this.Centered = Centered;
		base._002Ector(Layer);
	}

	[CompilerGenerated]
	public void Deconstruct(out string Layer, out double X, out double Y, out double Height, out double RotationDeg, out string Text, out bool Centered)
	{
		Layer = base.Layer;
		X = this.X;
		Y = this.Y;
		Height = this.Height;
		RotationDeg = this.RotationDeg;
		Text = this.Text;
		Centered = this.Centered;
	}
}
