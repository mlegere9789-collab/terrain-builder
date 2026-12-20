using Terra.Core;

namespace Terra.Surface;

public sealed record SmoothingReport(SmoothingMethod Method, double Strength, int Iterations, long NodesChecked, long NodesChanged, double MaxChange, double MeanAbsChange, double Rms, int MaxCol, int MaxRow)
{
	public string Describe()
	{
		return System.FormattableString.Invariant($"SMOOTHED: {Method} strength {Strength:G6}{((Method == SmoothingMethod.Laplacian) ? $" x {Iterations} iterations" : "")}; {NodesChanged:N0} of {NodesChecked:N0} nodes changed; maximum change {MaxChange:G6} m (at col {MaxCol}, row {MaxRow}), mean |change| {MeanAbsChange:G6} m, RMS {Rms:G6} m. Heights no longer equal the source data (AC-1 is broken by design).");
	}
}
