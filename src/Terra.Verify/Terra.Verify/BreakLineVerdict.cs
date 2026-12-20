namespace Terra.Verify;

public sealed record BreakLineVerdict(int Paths, long Segments, long Present, long Missing, double MaxVertexDz);
