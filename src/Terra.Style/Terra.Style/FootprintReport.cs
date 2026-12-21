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
		// the language of the run (fix round Q): French numbers and words with --lang fr, the same text as before in English
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine(Localization.F("cli.foot.head", Name, AreaM2, GroundPoints));
		foreach (CornerElevation corner in Corners)
		{
			stringBuilder.AppendLine(Localization.F("cli.foot.corner", corner.Index + 1, corner.X, corner.Y, corner.OnTerrain ? corner.Z.ToString("0.000", FrFormat.RunCulture) : Localization.T("cli.foot.nodata")));
		}
		stringBuilder.AppendLine(Localization.F("cli.foot.range", MinZ, MaxZ, MeanZ));
		stringBuilder.AppendLine(Localization.F("cli.foot.slope", MeanSlopeDeg, (Plane?.AspectDeg ?? double.NaN).ToString("0", FrFormat.RunCulture), (Plane?.RmsResidual ?? double.NaN).ToString("0.000", FrFormat.RunCulture), MeanSurfaceSlopeDeg));
		foreach (Msg message in Messages)
		{
			stringBuilder.AppendLine("  " + message);
		}
		return stringBuilder.ToString();
	}
}
