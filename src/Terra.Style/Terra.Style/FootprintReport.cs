using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Terra.Core;

namespace Terra.Style;

public sealed class FootprintReport
{
	public string Name { get; init; } = "";


	public double AreaM2 { get; init; }

	public List<CornerElevation> Corners { get; init; } = new List<CornerElevation>();


	public int GroundPoints { get; init; }

	public double MinZ { get; init; } = double.NaN;


	public double MaxZ { get; init; } = double.NaN;


	public double MeanZ { get; init; } = double.NaN;


	public double MeanSlopeDeg => Plane?.SlopeDeg ?? double.NaN;

	public double MeanSurfaceSlopeDeg { get; init; } = double.NaN;


	public GroundPlane? Plane { get; init; }

	public bool FullyOnTerrain { get; init; }

	public List<Msg> Messages { get; init; } = new List<Msg>();


	public string ToText()
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		stringBuilder3.AppendLine($"{Name}: area {AreaM2.ToString("0.0", invariantCulture)} m2, {GroundPoints} ground points");
		foreach (CornerElevation corner in Corners)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			stringBuilder4.AppendLine($"  corner {corner.Index + 1}: x {corner.X.ToString("0.###", invariantCulture)} y {corner.Y.ToString("0.###", invariantCulture)} ground {((corner.OnTerrain ? corner.Z.ToString("0.000", invariantCulture) : "no data"))}");
		}
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		stringBuilder5.AppendLine($"  ground min {MinZ.ToString("0.000", invariantCulture)}  max {MaxZ.ToString("0.000", invariantCulture)}  mean {MeanZ.ToString("0.000", invariantCulture)} m");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		stringBuilder6.AppendLine($"  mean slope {MeanSlopeDeg.ToString("0.00", invariantCulture)} deg (plane fit), aspect {((Plane?.AspectDeg ?? double.NaN).ToString("0", invariantCulture))} deg, rms {((Plane?.RmsResidual ?? double.NaN).ToString("0.000", invariantCulture))} m; surface slope {MeanSurfaceSlopeDeg.ToString("0.00", invariantCulture)} deg");
		foreach (Msg message in Messages)
		{
			stringBuilder.AppendLine("  " + message);
		}
		return stringBuilder.ToString();
	}
}
