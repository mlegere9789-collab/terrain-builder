namespace Terra.Style;

public sealed record ContourLabel(double X, double Y, double Z, double AngleDeg, string Text, double Level, int LineIndex, double TextHeight, double Width, (double x, double y)[] Box);
