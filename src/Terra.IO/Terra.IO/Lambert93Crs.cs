using Terra.Core;

namespace Terra.IO;

public sealed class Lambert93Crs : IAoiCrs
{
	public static readonly Lambert93Crs Instance = new Lambert93Crs();

	public string Name => "EPSG:2154 (RGF93 / Lambert-93)";

	public bool TryToLambert93(double a, double b, out double x, out double y)
	{
		x = a;
		y = b;
		if (Compat.IsFinite(a))
		{
			return Compat.IsFinite(b);
		}
		return false;
	}
}
