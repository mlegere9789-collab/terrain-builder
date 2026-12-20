using System;
using System.Collections.Generic;
using System.Globalization;

namespace Terra.Geodesy;

internal sealed class VerticalConversion
{
	private enum Side
	{
		None,
		Ellipsoidal,
		Vertical
	}

	private readonly Side _s;

	private readonly Side _d;

	private readonly VerticalCrs? _sv;

	private readonly VerticalCrs? _dv;

	private readonly double _sFactor = 1.0;

	private readonly double _dFactor = 1.0;

	private readonly IHeightModel? _sModel;

	private readonly IHeightModel? _dModel;

	public bool ViaEllipsoid { get; }

	private static (Side, VerticalCrs?) Classify(ICrs c)
	{
		if (!(c is VerticalCrs item))
		{
			if (!(c is CompoundCrs compoundCrs))
			{
				if (!(c is GeographicCrs geographicCrs))
				{
					if (c is GeocentricCrs)
					{
						return (Side.Ellipsoidal, null);
					}
					if (c is LocalCrs { Parent: CompoundCrs parent })
					{
						return (Side.Vertical, parent.Vertical);
					}
				}
				else if (geographicCrs.Is3D)
				{
					return (Side.Ellipsoidal, null);
				}
				return (Side.None, null);
			}
			return (Side.Vertical, compoundCrs.Vertical);
		}
		return (Side.Vertical, item);
	}

	public VerticalConversion(ICrs src, ICrs dst, IHeightModel? model, List<string> notes, List<string> steps)
	{
		(_s, _sv) = Classify(src);
		(_d, _dv) = Classify(dst);
		if (_sv != null)
		{
			_sFactor = _sv.UnitToMetre * (double)(_sv.Up ? 1 : (-1));
		}
		if (_dv != null)
		{
			_dFactor = _dv.UnitToMetre * (double)(_dv.Up ? 1 : (-1));
		}
		if (_s == Side.Vertical && _d == Side.Vertical)
		{
			if (_sv != _dv)
			{
				bool num;
				if (_sv.Id.Length <= 0)
				{
					if (_dv.Id.Length != 0)
					{
						goto IL_01ce;
					}
					num = _sv.Name == _dv.Name;
				}
				else
				{
					num = _sv.Id == _dv.Id;
				}
				if (!num)
				{
					goto IL_01ce;
				}
			}
			if (_sFactor != _dFactor)
			{
				steps.Add($"height unit {_sv.UnitToMetre.ToString(CultureInfo.InvariantCulture)} m -> {_dv.UnitToMetre.ToString(CultureInfo.InvariantCulture)} m");
			}
			return;
		}
		goto IL_01ce;
		IL_01ce:
		if (_s == Side.Vertical && (_d == Side.Ellipsoidal || _d == Side.Vertical))
		{
			_sModel = model ?? HeightModels.Find(_sv.Id);
			notes.Add($"Height conversion {_sv.Name} -> ellipsoidal with {_sModel.Name}: {_sModel.Description}");
			steps.Add($"height {_sv.Id} -> ellipsoidal ({_sModel.Name})");
			ViaEllipsoid = true;
		}
		if (_d == Side.Vertical && (_s == Side.Ellipsoidal || _s == Side.Vertical))
		{
			_dModel = model ?? HeightModels.Find(_dv.Id);
			notes.Add($"Height conversion ellipsoidal -> {_dv.Name} with {_dModel.Name}: {_dModel.Description}");
			steps.Add($"height ellipsoidal -> {_dv.Id} ({_dModel.Name})");
			ViaEllipsoid = true;
		}
	}

	public double Pre(double lon, double lat, double z)
	{
		if (double.IsNaN(z))
		{
			return z;
		}
		z *= _sFactor;
		if (_sModel != null)
		{
			if (!_sModel.TryGetSeparation(lon * 180.0 / Math.PI, lat * 180.0 / Math.PI, out var n))
			{
				throw new CrsException(System.FormattableString.Invariant($"The point ({lon * 180.0 / Math.PI:F6}, {lat * 180.0 / Math.PI:F6}) is outside the {_sModel.Name} grid."));
			}
			z += n;
		}
		return z;
	}

	public double Post(double lon, double lat, double z)
	{
		if (double.IsNaN(z))
		{
			return z;
		}
		if (_dModel != null)
		{
			if (!_dModel.TryGetSeparation(lon * 180.0 / Math.PI, lat * 180.0 / Math.PI, out var n))
			{
				throw new CrsException(System.FormattableString.Invariant($"The point ({lon * 180.0 / Math.PI:F6}, {lat * 180.0 / Math.PI:F6}) is outside the {_dModel.Name} grid."));
			}
			z -= n;
		}
		return z / _dFactor;
	}
}
