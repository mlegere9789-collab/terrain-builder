namespace Terra.Pipeline;

public sealed record ExportSummary(string Part, string Format, string Path, double ReimportMaxDiff, double Tolerance, bool Passed);
