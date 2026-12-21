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

	/// <summary>The source is a 3D ellipsoidal CRS (geographic 3D or geocentric).</summary>
	public bool SrcEllipsoidal => _s == Side.Ellipsoidal;

	public bool DstEllipsoidal => _d == Side.Ellipsoidal;

	/// <summary>The source / target carries a vertical CRS (a compound CRS, a vertical CRS or a local CRS of a compound one).</summary>
	public bool SrcVertical => _s == Side.Vertical;

	public bool DstVertical => _d == Side.Vertical;

	/// <summary>
	/// Both ends have a height (ellipsoidal or in a vertical CRS). When either end is a 2D CRS the height passes through unchanged, as PROJ does (QC-11 B-1): the
	/// 3D datum shift never touches it, and no unit or geoid is applied to a height that the other end cannot state.
	/// </summary>
	public bool Carries => _s != Side.None && _d != Side.None;

	/// <summary>Same vertical datum: same object, same id, same non-empty datum id, or (no ids at all) same name.</summary>
	internal static bool SameDatum(VerticalCrs a, VerticalCrs b)
	{
		if (a == b)
		{
			return true;
		}
		if (a.Id.Length > 0 && a.Id == b.Id)
		{
			return true;
		}
		if (a.DatumId.Length > 0 && a.DatumId == b.DatumId)
		{
			return true;
		}
		return a.Id.Length == 0 && b.Id.Length == 0 && a.Name == b.Name;
	}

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
		if (_s == Side.Vertical && _d == Side.Vertical && SameDatum(_sv, _dv))
		{
			// same vertical datum (possibly in another unit, or counted downwards): a pure scale, no grid
			if (_sFactor != _dFactor)
			{
				steps.Add($"height unit {_sv.UnitToMetre.ToString(CultureInfo.InvariantCulture)} m -> {_dv.UnitToMetre.ToString(CultureInfo.InvariantCulture)} m (same vertical datum, no grid needed)");
			}
			return;
		}
		goto IL_01ce;
		IL_01ce:
		if (_s == Side.Vertical && (_d == Side.Ellipsoidal || _d == Side.Vertical))
		{
			_sModel = model ?? HeightModels.Find(_sv.Id, _sv.Name);
			notes.Add($"Height conversion {_sv.Name} -> ellipsoidal with {_sModel.Name}: {_sModel.Description}");
			steps.Add($"height {_sv.Id} -> ellipsoidal ({_sModel.Name})");
			ViaEllipsoid = true;
		}
		if (_d == Side.Vertical && (_s == Side.Ellipsoidal || _s == Side.Vertical))
		{
			_dModel = model ?? HeightModels.Find(_dv.Id, _dv.Name);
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
