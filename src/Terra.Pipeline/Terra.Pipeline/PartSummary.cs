using System.Collections.Generic;

namespace Terra.Pipeline;

public sealed record PartSummary(string Area, string Name, string Layer, bool Verified, string Status, long Vertices, long Faces, double MaxAbsDz, string Hash, IReadOnlyList<string> Stamps, IReadOnlyList<GuaranteeSummary> Guarantees, long FilledNodes, long WaterNodes);
