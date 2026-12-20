namespace Terra.Surface;

public sealed record Estimate(long Nodes, long Faces, long Vertices, long MemoryBytes, double Seconds, string Basis);
