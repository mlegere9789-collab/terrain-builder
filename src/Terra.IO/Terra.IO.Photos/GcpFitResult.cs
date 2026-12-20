using System;

namespace Terra.IO.Photos;

public sealed class GcpFitResult
{
	public IPixelMap Map { get; init; }

	public GcpModel Model { get; init; }

	public double RmsGround { get; init; }

	public double MaxResidual { get; init; }

	public double[] Residuals { get; init; } = Array.Empty<double>();


	public double? RmsOther { get; init; }

	public override string ToString()
	{
		return System.FormattableString.Invariant($"{Model} fit of {Residuals.Length} control points, RMS {RmsGround:G4}, max {MaxResidual:G4}");
	}
}
