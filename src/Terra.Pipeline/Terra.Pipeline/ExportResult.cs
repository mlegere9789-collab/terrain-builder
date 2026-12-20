using Terra.Core;

namespace Terra.Pipeline;

public sealed record ExportResult(string Path, string Format, double ReimportMaxDiff, double Tolerance, bool Passed, string ProvenancePath, string ReportPath, Msg? Message)
{
	public RoundTripError? RoundTrip { get; set; }

	public bool Reverified { get; set; } = true;

}
