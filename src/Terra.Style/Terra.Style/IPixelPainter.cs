namespace Terra.Style;

public interface IPixelPainter
{
	bool TryColor(double x, double y, double z, int topTriangle, out byte r, out byte g, out byte b);
}
