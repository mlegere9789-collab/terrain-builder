using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Terra.Geodesy;

public sealed class CrsTransformer
{
	private readonly List<string> _notes = new List<string>();

	private readonly List<string> _steps = new List<string>();

	private readonly HNode _src;

	private readonly HNode _dst;

	private readonly HelmertShift? _toWgs;

	private readonly HelmertShift? _fromWgs;

	private readonly Ellipsoid _srcEll;

	private readonly Ellipsoid _dstEll;

	private readonly bool _datumChange;

	private readonly bool _srcAreaOps;

	private readonly bool _dstAreaOps;

	/// <summary>The datum has no usable operation at all (no registry operation, no TOWGS84): a ballpark transformation keeps the geographic coordinates (PROJ's "ballpark geographic offset"), it never applies a made-up shift.</summary>
	private readonly bool _srcNoOp;

	private readonly bool _dstNoOp;

	private readonly GeocentricGridShift? _grid;

	private readonly bool _gridForward;

	private readonly VerticalConversion _vert;

	private CrsTransformer? _inverse;

	public ICrs Source { get; }

	public ICrs Target { get; }

	public TransformOptions Options { get; }

	public IReadOnlyList<string> Notes => _notes;

	public IReadOnlyList<string> Steps => _steps;

	public double AccuracyM { get; private set; }

	public CrsTransformer Inverse
	{
		get
		{
			CrsTransformer crsTransformer = _inverse;
			if (crsTransformer == null)
			{
				CrsTransformer obj = new CrsTransformer(Target, Source, Options)
				{
					_inverse = this
				};
				CrsTransformer crsTransformer2 = obj;
				_inverse = obj;
				crsTransformer = crsTransformer2;
			}
			return crsTransformer;
		}
	}

	private CrsTransformer(ICrs src, ICrs dst, TransformOptions o)
	{
		Source = src;
		Target = dst;
		Options = o;
		_src = HNode.For(src, o.AuthorityAxisOrder);
		_dst = HNode.For(dst, o.AuthorityAxisOrder);
		_srcEll = _src.Datum.Ellipsoid;
		_dstEll = _dst.Datum.Ellipsoid;
		_steps.Add(_src.Describe(source: true));
		GeodeticDatum datum = _src.Datum;
		GeodeticDatum datum2 = _dst.Datum;
		bool same = datum == datum2 || (datum.IsWgs84Compatible && datum2.IsWgs84Compatible && EllipsoidsAgree(datum.Ellipsoid, datum2.Ellipsoid)) || (datum.Name == datum2.Name && datum.Ellipsoid.Equals(datum2.Ellipsoid) && datum.PrimeMeridianDeg == datum2.PrimeMeridianDeg);
		double accuracy = 0.0;
		_srcAreaOps = AreaOps(datum);
		_dstAreaOps = AreaOps(datum2);
		_srcNoOp = !datum.HasShift && !datum.IsWgs84Compatible;
		_dstNoOp = !datum2.HasShift && !datum2.IsWgs84Compatible;
		if (!same)
		{
			_datumChange = true;
			if ((!datum.HasShift && !datum.IsWgs84Compatible) || (!datum2.HasShift && !datum2.IsWgs84Compatible))
			{
				string text = (!datum.HasShift) ? datum.Name : datum2.Name;
				if (!o.AllowBallpark)
				{
					throw new CrsException($"No datum shift to WGS 84 is known for '{text}', so {src.Name} cannot be transformed to {dst.Name} without guessing. Set TransformOptions.AllowBallpark (terra --ballpark) to keep the latitude and longitude as they are, as if the datum were WGS 84 (error of up to several hundred metres), or give a +towgs84 definition.");
				}
				_notes.Add("Ballpark transformation: no datum shift known for '" + text + "'; the latitude and longitude were kept as they are, as if the datum were WGS 84 (error can reach hundreds of metres, accuracy not stated).");
				accuracy = double.NaN;
			}
			_toWgs = datum.ToWgs84 ?? HelmertShift.Identity;
			_fromWgs = datum2.ToWgs84 ?? HelmertShift.Identity;
			if (o.PreferGridShifts && ((IsNtf(datum) && datum2.IsWgs84Compatible) || (IsNtf(datum2) && datum.IsWgs84Compatible)))
			{
				_grid = GeocentricGridShift.TryLoadDefault();
				_gridForward = IsNtf(datum);
				if (_grid != null)
				{
					_notes.Add("NTF <-> RGF93 with IGN grid " + _grid.Name + " (geocentric translations, bilinear): " + _grid.Description);
					_steps.Add($"grid shift {_grid.Name} ({(_gridForward ? "NTF -> RGF93" : "RGF93 -> NTF")})");
					AccuracyM = 1.0;
					accuracy = double.NaN;
				}
			}
			if (!double.IsNaN(accuracy) && _grid == null)
			{
				accuracy = ReferenceAccuracy(datum, datum2, src, dst, _notes);
			}
			if (_grid == null)
			{
				_steps.Add("datum " + datum.Name + " -> WGS 84 -> " + datum2.Name);
			}
		}
		else if (datum.Operations != null || datum2.Operations != null)
		{
			// WGS 84-equivalent frames: no shift, but the frames only agree within the stated accuracy of the equivalence
			double a1 = EquivalenceAccuracy(datum);
			double a2 = EquivalenceAccuracy(datum2);
			accuracy = Math.Max(a1, a2);
			if (accuracy > 0.0 && !(datum == datum2))
			{
				_notes.Add("The two frames are treated as equal to WGS 84 (EPSG gives no shift); they agree within about " + accuracy.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " m.");
			}
		}
		if (_grid == null)
		{
			AccuracyM = accuracy;
		}
		_vert = new VerticalConversion(src, dst, o.HeightModel, _notes, _steps);
		_steps.Add(_dst.Describe(source: false));
		foreach (string item in src.Notes.Concat(dst.Notes))
		{
			if (!item.StartsWith("Datum shift") && !_notes.Contains(item))
			{
				_notes.Add(item);
			}
		}
	}

	public static CrsTransformer Create(ICrs source, ICrs target, TransformOptions? options = null)
	{
		return new CrsTransformer(source, target, options ?? new TransformOptions());
	}

	public static CrsTransformer Create(string source, string target, TransformOptions? options = null)
	{
		return new CrsTransformer(CrsParser.Parse(source), CrsParser.Parse(target), options ?? new TransformOptions());
	}

	/// <summary>GRS 80 and WGS 84 differ by 0.1 mm: equal frames. A frame with another ellipsoid (GSK-2011, 0.5 m smaller) is not "the same" even with a zero shift.</summary>
	private static bool EllipsoidsAgree(Ellipsoid a, Ellipsoid b)
	{
		return Math.Abs(a.A - b.A) < 0.01 && Math.Abs(a.B - b.B) < 0.01;
	}

	private static bool AreaOps(GeodeticDatum d)
	{
		return d.Operations != null && d.Operations.Count > 0 && !d.IsWgs84Compatible;
	}

	private static double EquivalenceAccuracy(GeodeticDatum d)
	{
		if (d.Operations == null || d.Operations.Count == 0)
		{
			return 0.0;
		}
		double a = 0.0;
		foreach (DatumOperation op in d.Operations)
		{
			if (!double.IsNaN(op.AccuracyM))
			{
				a = Math.Max(a, op.AccuracyM);
			}
		}
		return a;
	}

	private static double[]? ReferencePoint(ICrs crs)
	{
		double[] area = crs.AreaOfUse;
		if (area == null || area.Length < 4 || double.IsNaN(area[0]) || double.IsNaN(area[1]) || double.IsNaN(area[2]) || double.IsNaN(area[3]))
		{
			return (crs is CompoundCrs c) ? ReferencePoint(c.Horizontal) : null;
		}
		return DatumOperation.Centre(area);
	}

	/// <summary>Accuracy of the datum shift at the centre of the area of use (source CRS first, else target); NaN = not stated / ballpark.</summary>
	private static double ReferenceAccuracy(GeodeticDatum a, GeodeticDatum b, ICrs src, ICrs dst, List<string> notes)
	{
		double[] reference = ReferencePoint(src) ?? ReferencePoint(dst);
		double result = 0.0;
		foreach (GeodeticDatum d in new GeodeticDatum[2] { a, b })
		{
			if (d.IsWgs84Compatible)
			{
				result = Math.Max(result, EquivalenceAccuracy(d));
				continue;
			}
			if (d.Operations == null || d.Operations.Count == 0)
			{
				HelmertShift single = d.ToWgs84;
				if (single != null && !single.IsIdentity)
				{
					notes.Add("Datum shift: " + ((single.Note.Length > 0) ? single.Note : "Helmert"));
					result = Math.Max(result, double.IsNaN(single.AccuracyM) ? 0.0 : single.AccuracyM);
				}
				continue;
			}
			DatumOperation op = (reference == null) ? null : d.Resolve(reference[0], reference[1]);
			if (op == null)
			{
				notes.Add("Datum '" + d.Name + "': no known operation covers the centre of the area of use of this CRS, so only a ballpark (zero) shift is available there and the accuracy is not stated; operations that do apply inside their own areas are used wherever a point falls inside one.");
				result = double.NaN;
			}
			else
			{
				notes.Add("Datum shift: " + op.Name + " (valid in " + AreaText(op.AreaOfUse) + ")" + (double.IsNaN(op.AccuracyM) ? ", accuracy not stated" : (", accuracy about " + op.AccuracyM.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " m")));
				result = (double.IsNaN(result) || double.IsNaN(op.AccuracyM)) ? double.NaN : Math.Max(result, op.AccuracyM);
			}
		}
		return result;
	}

	private static string AreaText(double[] a)
	{
		System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
		return "lon " + a[0].ToString("0.##", inv) + ".." + a[2].ToString("0.##", inv) + ", lat " + a[1].ToString("0.##", inv) + ".." + a[3].ToString("0.##", inv);
	}

	/// <summary>Accuracy of the datum shift at one position (degrees, in the source datum): NaN when the point is covered by no known operation or the operation states none.</summary>
	public double AccuracyAt(double lonDeg, double latDeg)
	{
		if (!_datumChange)
		{
			return AccuracyM;
		}
		if (_grid != null)
		{
			return AccuracyM;
		}
		double result = 0.0;
		GeodeticDatum s = _src.Datum;
		GeodeticDatum t = _dst.Datum;
		foreach (GeodeticDatum d in new GeodeticDatum[2] { s, t })
		{
			if (d.IsWgs84Compatible)
			{
				result = Math.Max(result, EquivalenceAccuracy(d));
			}
			else if (d.Operations != null && d.Operations.Count > 0)
			{
				DatumOperation op = d.Resolve(lonDeg, latDeg);
				if (op == null || double.IsNaN(op.AccuracyM))
				{
					return double.NaN;
				}
				result = Math.Max(result, op.AccuracyM);
			}
			else if (d.ToWgs84 != null && !d.ToWgs84.IsIdentity)
			{
				result = Math.Max(result, double.IsNaN(d.ToWgs84.AccuracyM) ? 0.0 : d.ToWgs84.AccuracyM);
			}
			else if (!d.HasShift)
			{
				return double.NaN;
			}
		}
		return result;
	}

	/// <summary>The datum operation actually used for a position in the source datum (null: ballpark / none).</summary>
	public DatumOperation? SourceOperationAt(double lonDeg, double latDeg)
	{
		return _src.Datum.Resolve(lonDeg, latDeg);
	}

	/// <summary>
	/// The operation for a point of the source datum: the one whose area of use contains it (PROJ's rule). Where none does, one whose area contains the position the operation itself would move
	/// the point to: that is exactly where the opposite direction puts a point near the edge of an area, so a round trip across the edge closes (QC-1 N-12: Kusaie, St. Vincent, Hong Kong 1963(67) ...).
	/// The stated accuracy there stays "not stated" (AccuracyAt does not use this rule).
	/// </summary>
	private DatumOperation? ResolveForward(double lonRad, double latRad)
	{
		double lonDeg = lonRad * 180.0 / Math.PI;
		double latDeg = latRad * 180.0 / Math.PI;
		DatumOperation op = _src.Datum.Resolve(lonDeg, latDeg);
		IReadOnlyList<DatumOperation> all = _src.Datum.Operations;
		if (op != null || all == null)
		{
			return op;
		}
		foreach (DatumOperation cand in all)
		{
			double[] a = cand.AreaOfUse;
			if (!DatumOperation.AreaContains(new double[4] { a[0] - 0.5, a[1] - 0.5, a[2] + 0.5, a[3] + 0.5 }, lonDeg, latDeg))
			{
				continue;
			}
			_srcEll.ToCartesian(lonRad, latRad, 0.0, out double x, out double y, out double z);
			cand.Forward(ref x, ref y, ref z);
			Ellipsoid.Wgs84.ToGeodetic(x, y, z, out double wl, out double wp, out double _);
			if (cand.Contains(wl * 180.0 / Math.PI, wp * 180.0 / Math.PI))
			{
				return cand;
			}
		}
		return null;
	}

	private static bool IsNtf(GeodeticDatum d)
	{
		return d.Name.StartsWith("Nouvelle Triangulation Francaise", StringComparison.Ordinal);
	}

	public (double X, double Y, double Z) Transform(double x, double y, double z = double.NaN)
	{
		Apply(ref x, ref y, ref z);
		return (X: x, Y: y, Z: z);
	}

	/// <summary>
	/// The operation to undo when going from WGS 84 to the target datum.  PROJ chooses by the WGS 84 position; where operations overlap that can be an operation that the forward direction
	/// would not choose at the position it produces (a round trip then differs by the difference of the two operations, QC-1 N-12).  The choice is kept when it is consistent
	/// (applying its inverse gives a position at which the forward rule picks the same operation); otherwise the operation that the forward rule picks at the result is tried, a few times.
	/// </summary>
	private DatumOperation? ResolveForInverse(double x, double y, double z)
	{
		Ellipsoid.Wgs84.ToGeodetic(x, y, z, out var wl, out var wp, out var _);
		DatumOperation first = _dst.Datum.Resolve(wl * 180.0 / Math.PI, wp * 180.0 / Math.PI);
		if (first == null || _dst.Datum.Operations == null || _dst.Datum.Operations.Count < 2)
		{
			return first;
		}
		DatumOperation op = first;
		for (int i = 0; i < 4; i++)
		{
			double bx = x;
			double by = y;
			double bz = z;
			op.Inverse(ref bx, ref by, ref bz);
			_dstEll.ToGeodetic(bx, by, bz, out var dl, out var dp, out var _);
			DatumOperation next = _dst.Datum.Resolve(dl * 180.0 / Math.PI, dp * 180.0 / Math.PI);
			if (ReferenceEquals(next, op))
			{
				return op;
			}
			if (next == null)
			{
				return first;
			}
			op = next;
		}
		return first;
	}

	/// <summary>
	/// Source geodetic position to the WGS 84-compatible frame (the frame the vertical grids are defined in). <paramref name="h"/> is the ellipsoidal height carried through the shift
	/// (0 when the height is not an ellipsoidal one: a 2D position or a height above a vertical datum).
	/// </summary>
	private void ToFrame(double lon, double lat, double h, out double lonW, out double latW, out double hW)
	{
		double x2;
		double y2;
		double z3;
		if (_grid != null)
		{
			if (_gridForward)
			{
				_grid.NtfToRgf93(_srcEll, _dstEll, lon, lat, h, out x2, out y2, out z3);
				_dstEll.ToGeodetic(x2, y2, z3, out lonW, out latW, out hW);
			}
			else
			{
				// the source already is the WGS 84-compatible frame
				lonW = lon;
				latW = lat;
				hW = h;
			}
			return;
		}
		DatumOperation srcOp = _srcAreaOps ? ResolveForward(lon, lat) : null;
		if (_srcNoOp || (_srcAreaOps && srcOp == null))
		{
			// no known operation covers this point: PROJ's "ballpark geographic offset", the geographic coordinates are kept as they are
			Ellipsoid.Wgs84.ToCartesian(lon, lat, h, out x2, out y2, out z3);
		}
		else
		{
			_srcEll.ToCartesian(lon, lat, h, out x2, out y2, out z3);
			if (srcOp != null)
			{
				srcOp.Forward(ref x2, ref y2, ref z3);
			}
			else
			{
				_toWgs.Forward(ref x2, ref y2, ref z3);
			}
		}
		Ellipsoid.Wgs84.ToGeodetic(x2, y2, z3, out lonW, out latW, out hW);
	}

	/// <summary>The WGS 84-compatible frame to the target geodetic position; <paramref name="hW"/> is the ellipsoidal height in that frame (0 for a 2D or vertical-CRS target).</summary>
	private void FromFrame(double lonW, double latW, double hW, out double lon, out double lat, out double h)
	{
		if (_grid != null)
		{
			if (_gridForward)
			{
				lon = lonW;
				lat = latW;
				h = hW;
			}
			else
			{
				_grid.Rgf93ToNtf(_srcEll, lonW, latW, hW, out double gx, out double gy, out double gz);
				_dstEll.ToGeodetic(gx, gy, gz, out lon, out lat, out h);
			}
			return;
		}
		Ellipsoid.Wgs84.ToCartesian(lonW, latW, hW, out double x2, out double y2, out double z3);
		Ellipsoid outEll = _dstEll;
		if (_dstNoOp)
		{
			// no operation at all for the target datum: the geographic coordinates are kept (ballpark), nothing is shifted back
			outEll = Ellipsoid.Wgs84;
		}
		else if (_dstAreaOps)
		{
			DatumOperation dop = ResolveForInverse(x2, y2, z3);
			if (dop == null)
			{
				outEll = Ellipsoid.Wgs84;
			}
			else
			{
				dop.Inverse(ref x2, ref y2, ref z3);
			}
		}
		else
		{
			_fromWgs.Inverse(ref x2, ref y2, ref z3);
		}
		outEll.ToGeodetic(x2, y2, z3, out lon, out lat, out h);
	}

	public void Apply(ref double x, ref double y, ref double z)
	{
		_src.ToGeodetic(ref x, ref y, ref z, out var lon, out var lat, out var h);
		double z2 = (_src.Is3D ? h : z);
		bool carries = _vert.Carries;
		if (!_datumChange)
		{
			if (carries)
			{
				z2 = _vert.Post(lon, lat, _vert.Pre(lon, lat, z2));
			}
			_dst.FromGeodetic(lon, lat, z2, out x, out y, out z);
			return;
		}
		// A datum shift. Heights above a vertical datum are tied to the WGS 84-compatible frame (that is where the geoid grids are defined and what PROJ does): the geoid is
		// applied at the position in that frame and never inside the 3D shift to a legacy ellipsoid, which would take the geoid off twice (QC-11 B-1). An ellipsoidal height is carried
		// through the 3D shift only when BOTH ends are ellipsoidal (or an ellipsoidal end meets a vertical CRS, whose height is rebuilt from it); a 2D end leaves z as it is.
		bool zIsNumber = !double.IsNaN(z2);
		double hIn = (carries && _vert.SrcEllipsoidal && zIsNumber) ? z2 : 0.0;
		ToFrame(lon, lat, hIn, out double lonW, out double latW, out double hW);
		double zOut = z2;
		double hFrame = 0.0;
		if (carries && zIsNumber)
		{
			if (_vert.SrcVertical)
			{
				hW = _vert.Pre(lonW, latW, z2);
			}
			if (_vert.DstVertical)
			{
				zOut = _vert.Post(lonW, latW, hW);
			}
			else
			{
				hFrame = hW;
			}
		}
		FromFrame(lonW, latW, hFrame, out lon, out lat, out double hOut);
		if (carries && zIsNumber && !_vert.DstVertical)
		{
			zOut = hOut;
		}
		_dst.FromGeodetic(lon, lat, zOut, out x, out y, out z);
	}

	public void TransformInPlace(double[] coords, int stride = 3)
	{
		double[] coords2 = coords;
		int num = stride;
		if ((uint)(num - 2) > 1u)
		{
			throw new ArgumentException("stride must be 2 or 3");
		}
		int i = coords2.Length / stride;
		if (i < 4096)
		{
			Run(coords2, stride, 0, i);
			return;
		}
		int num2 = Math.Min(Environment.ProcessorCount, 8);
		int per = (i + num2 - 1) / num2;
		Parallel.For(0, num2, delegate(int c)
		{
			Run(coords2, stride, c * per, Math.Min(i, (c + 1) * per));
		});
	}

	private void Run(double[] a, int stride, int from, int to)
	{
		for (int i = from; i < to; i++)
		{
			double x = a[i * stride];
			double y = a[i * stride + 1];
			double z = ((stride == 3) ? a[i * stride + 2] : double.NaN);
			Apply(ref x, ref y, ref z);
			a[i * stride] = x;
			a[i * stride + 1] = y;
			if (stride == 3)
			{
				a[i * stride + 2] = z;
			}
		}
	}

	public void Transform(ReadOnlySpan<double> x, ReadOnlySpan<double> y, ReadOnlySpan<double> z, Span<double> xo, Span<double> yo, Span<double> zo)
	{
		for (int i = 0; i < x.Length; i++)
		{
			double x2 = x[i];
			double y2 = y[i];
			double z2 = ((z.Length > 0) ? z[i] : double.NaN);
			Apply(ref x2, ref y2, ref z2);
			xo[i] = x2;
			yo[i] = y2;
			if (zo.Length > 0)
			{
				zo[i] = z2;
			}
		}
	}

	public override string ToString()
	{
		return $"{Source} -> {Target}";
	}
}
