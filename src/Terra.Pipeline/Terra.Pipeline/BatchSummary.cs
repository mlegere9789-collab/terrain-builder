using System.Collections.Generic;

namespace Terra.Pipeline;

public sealed record BatchSummary(int Total, int Succeeded, int Failed, int ExitCode, IReadOnlyList<BatchJobEntry> Jobs, string OutDir, string? SummaryPath);
