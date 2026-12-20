using Terra.Core;
using Terra.Geodesy;

namespace Terra.IO;

public sealed class RegistryCrs : IAoiCrs
{
	private readonly string _from;

	private readonly string _to;

	public string Name { get; }

	public RegistryCrs(string from, string to, string name)
	{
		_from = from;
		_to = to;
		Name = name;
	}

	public bool TryToLambert93(double a, double b, out double x, out double y)
	{
		x = (y = double.NaN);
		if (!Compat.IsFinite(a) || !Compat.IsFinite(b))
		{
			return false;
		}
		try
		{
			(x, y) = ModelCrs.Convert(_from, _to, a, b);
		}
		catch (CrsException)
		{
			return false;
		}
		if (Compat.IsFinite(x))
		{
			return Compat.IsFinite(y);
		}
		return false;
	}
}
