namespace Terra.IO;

public interface IAoiCrs
{
	string Name { get; }

	bool TryToLambert93(double a, double b, out double x, out double y);
}
