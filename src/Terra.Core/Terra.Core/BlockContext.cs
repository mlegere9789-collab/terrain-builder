namespace Terra.Core;

public sealed record BlockContext(int Holes = 0, double Fraction = 0.0, long Nodata = 0L, string Where = "");
