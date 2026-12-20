namespace Terra.Geodesy;

public interface IHeightModel
{
	string VerticalCrsId { get; }

	string Name { get; }

	string Description { get; }

	bool TryGetSeparation(double lonDeg, double latDeg, out double n);
}
