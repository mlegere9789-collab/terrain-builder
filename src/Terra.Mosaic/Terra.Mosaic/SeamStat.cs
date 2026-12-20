namespace Terra.Mosaic;

public sealed record SeamStat(string A, string B, bool Vertical, long Pairs, double SeamMeanAbs, double InteriorMeanAbs, bool SpacingExact);
