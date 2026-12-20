using System.Collections.Generic;

namespace Terra.Geodesy;

public interface ICrs
{
	string Id { get; }

	string Name { get; }

	CrsKind Kind { get; }

	string AxisDirections { get; }

	IReadOnlyList<string> Notes { get; }

	double[]? AreaOfUse { get; }
}
