using System.Collections.Generic;
using Terra.Core;
using Terra.IO.Photos;

namespace Terra.IO;

public static class WorldFile
{
	public static IEnumerable<string> Candidates(string imagePath)
	{
		return GeoRefSources.WorldFiles(imagePath);
	}

	public static (double x0, double y0, double dx, double dy) Parse(string text, string name = "")
	{
		Affine affine = ParseAffine(text, name);
		if (affine.B != 0.0 || affine.D != 0.0)
		{
			throw new TerraException(Messages.E110("rotated or sheared world file (use the full affine)", name));
		}
		return (x0: affine.C, y0: affine.F, dx: affine.A, dy: affine.E);
	}

	public static Affine ParseAffine(string text, string name = "")
	{
		return GeoRefSources.ParseWorldFile(text, name);
	}
}
