using System;
using System.Runtime.CompilerServices;

namespace Terra.Surface;

public sealed record SensitivityReport(long Cells, double Median, double P99, double Max, double FractionOver1cm, double FractionOver10cm)
{
	public const string Statement = "At a cell centre the two possible triangulations of a grid cell differ by |z00 + z11 - z10 - z01| / 2. A source model built from selected points (a TIN) rather than from the grid nodes cannot be recovered by any diagonal rule; the rule only decides which of the two grid surfaces is built.";

	public override string ToString()
	{
		return Terra.Core.Localization.French ? Terra.Core.FrFormat.Invariant($"sur {Cells:N0} cellules : médiane {Median * 100.0:F2} cm, 99e centile {P99 * 100.0:F2} cm, maximum {Max:F3} m ; {FractionOver1cm:P1} des cellules diffèrent de plus de 1 cm, {FractionOver10cm:P1} de plus de 10 cm") : FormattableString.Invariant($"diagonal sensitivity over {Cells:N0} cells: median {Median * 100.0:F2} cm, 99th percentile {P99 * 100.0:F2} cm, maximum {Max:F3} m; {FractionOver1cm:P1} of cells differ by more than 1 cm, {FractionOver10cm:P1} by more than 10 cm");
	}

	public DiagonalSensitivity ToSummary()
	{
		return new DiagonalSensitivity(Cells, Median, P99, Max);
	}

	[CompilerGenerated]
	private SensitivityReport(SensitivityReport original)
	{
		Cells = original.Cells;
		Median = original.Median;
		P99 = original.P99;
		Max = original.Max;
		FractionOver1cm = original.FractionOver1cm;
		FractionOver10cm = original.FractionOver10cm;
	}
}
