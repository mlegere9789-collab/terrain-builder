namespace Terra.Style;

public sealed record GridTick(bool IsEasting, double Coordinate, (double x, double y) Start, (double x, double y) End, string Label, (double x, double y) TextPoint, double TextRotationDeg);
