using System.Collections.Generic;
using Terra.Core;

namespace Terra.Pipeline;

public sealed record MosaicExportResult(string Path, GridWindow Window, long Nodes, double MaxDifference, bool Passed, string ProvenancePath, string ReportPath, IReadOnlyList<Msg> Messages, string Selection);
