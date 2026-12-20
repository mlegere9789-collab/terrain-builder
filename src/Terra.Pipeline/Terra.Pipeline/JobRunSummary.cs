using System.Collections.Generic;

namespace Terra.Pipeline;

public sealed record JobRunSummary(string Job, string Operation, int ExitCode, string Status, double Seconds, string Hash, bool Verified, bool? HashMatches, IReadOnlyList<PartSummary> Parts, IReadOnlyList<ExportSummary> Exports, IReadOnlyList<AuditItemSummary> Audit, IReadOnlyList<string> Messages, string? ErrorCode, string? Error, string? OutDir);
