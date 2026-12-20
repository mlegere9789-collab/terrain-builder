namespace Terra.IO.Photos;

public interface IPixelMap
{
	string Kind { get; }

	(double x, double y) ToGround(double col, double row);

	(double col, double row) ToPixel(double x, double y);
}
