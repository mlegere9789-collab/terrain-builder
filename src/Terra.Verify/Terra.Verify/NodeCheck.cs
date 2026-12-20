namespace Terra.Verify;

public sealed record NodeCheck(long NodesChecked, long Covered, long UncoveredValid, long UncoveredUnexpected, double MaxAbs, double Rms, double Mean, int WorstCol, int WorstRow, long[] Histogram, long VerticesOnNodes, double MaxAbsAtVertices, long NodataNodes = 0L, long NodataInvented = 0L, long ExpectedCells = 0L, ZoneStat[]? Zones = null, double MaxExcess = double.NegativeInfinity);
