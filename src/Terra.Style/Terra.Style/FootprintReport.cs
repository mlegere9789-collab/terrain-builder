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
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(26, 3, stringBuilder2);
		handler.AppendFormatted(Name);
		handler.AppendLiteral(": area ");
		handler.AppendFormatted(AreaM2.ToString("0.0", invariantCulture));
		handler.AppendLiteral(" m2, ");
		handler.AppendFormatted(GroundPoints);
		handler.AppendLiteral(" ground points");
		stringBuilder3.AppendLine(ref handler);
		foreach (CornerElevation corner in Corners)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(24, 4, stringBuilder2);
			handler.AppendLiteral("  corner ");
			handler.AppendFormatted(corner.Index + 1);
			handler.AppendLiteral(": x ");
			handler.AppendFormatted(corner.X.ToString("0.###", invariantCulture));
			handler.AppendLiteral(" y ");
			handler.AppendFormatted(corner.Y.ToString("0.###", invariantCulture));
			handler.AppendLiteral(" ground ");
			handler.AppendFormatted(corner.OnTerrain ? corner.Z.ToString("0.000", invariantCulture) : "no data");
			stringBuilder4.AppendLine(ref handler);
		}
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(28, 3, stringBuilder2);
		handler.AppendLiteral("  ground min ");
		handler.AppendFormatted(MinZ.ToString("0.000", invariantCulture));
		handler.AppendLiteral("  max ");
		handler.AppendFormatted(MaxZ.ToString("0.000", invariantCulture));
		handler.AppendLiteral("  mean ");
		handler.AppendFormatted(MeanZ.ToString("0.000", invariantCulture));
		handler.AppendLiteral(" m");
		stringBuilder5.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(70, 4, stringBuilder2);
		handler.AppendLiteral("  mean slope ");
		handler.AppendFormatted(MeanSlopeDeg.ToString("0.00", invariantCulture));
		handler.AppendLiteral(" deg (plane fit), aspect ");
		handler.AppendFormatted((Plane?.AspectDeg ?? double.NaN).ToString("0", invariantCulture));
		handler.AppendLiteral(" deg, rms ");
		handler.AppendFormatted((Plane?.RmsResidual ?? double.NaN).ToString("0.000", invariantCulture));
		handler.AppendLiteral(" m; surface slope ");
		handler.AppendFormatted(MeanSurfaceSlopeDeg.ToString("0.00", invariantCulture));
		handler.AppendLiteral(" deg");
		stringBuilder6.AppendLine(ref handler);
		foreach (Msg message in Messages)
		{
			stringBuilder.AppendLine("  " + message);
		}
		return stringBuilder.ToString();
	}
}
