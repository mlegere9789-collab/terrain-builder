using System.Collections.Generic;

namespace Terra.Pipeline;

public sealed record TerrainOnlyReport(bool Holds, IReadOnlyList<string> Products, bool ContextRequested, bool ContextInParts, string Detail);
