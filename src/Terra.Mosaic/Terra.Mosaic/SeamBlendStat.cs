namespace Terra.Mosaic;

public sealed record SeamBlendStat(string A, string B, bool Vertical, int Width, long NodesChanged, double MaxChange, double MeanAbsOffset);
