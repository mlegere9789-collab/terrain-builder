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
		bool num = datum == datum2 || (datum.IsWgs84Compatible && datum2.IsWgs84Compatible) || (datum.Name == datum2.Name && datum.Ellipsoid.Equals(datum2.Ellipsoid) && datum.PrimeMeridianDeg == datum2.PrimeMeridianDeg);
		double num2 = 0.0;
		if (!num)
		{
			_datumChange = true;
			if ((datum.ToWgs84 == null && !datum.IsWgs84Compatible) || (datum2.ToWgs84 == null && !datum2.IsWgs84Compatible))
			{
				string text = ((datum.ToWgs84 == null) ? datum.Name : datum2.Name);
				if (!o.AllowBallpark)
				{
					throw new CrsException($"No datum shift to WGS 84 is known for '{text}', so {src.Name} cannot be transformed to {dst.Name} without guessing. Set TransformOptions.AllowBallpark (terra --ballpark) to assume a zero shift (error of up to several hundred metres), or give a +towgs84 definition.");
				}
				_notes.Add("Ballpark transformation: no datum shift known for '" + text + "'; a zero shift was assumed (error can reach hundreds of metres).");
				num2 = double.NaN;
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
					num2 = double.NaN;
				}
			}
			if (!double.IsNaN(num2))
			{
				HelmertShift[] array = ((_grid != null) ? Array.Empty<HelmertShift>() : new HelmertShift[2] { datum.ToWgs84, datum2.ToWgs84 });
				foreach (HelmertShift helmertShift in array)
				{
					if (helmertShift != null && !helmertShift.IsIdentity)
					{
						num2 = Math.Max(num2, double.IsNaN(helmertShift.AccuracyM) ? 0.0 : helmertShift.AccuracyM);
						_notes.Add("Datum shift: " + ((helmertShift.Note.Length > 0) ? helmertShift.Note : "Helmert"));
					}
				}
				if (datum.IsWgs84Compatible)
				{
					_ = datum2.IsWgs84Compatible;
				}
			}
			if (_grid == null)
			{
				_steps.Add("datum " + datum.Name + " -> WGS 84 -> " + datum2.Name);
			}
		}
		if (_grid == null)
		{
			AccuracyM = num2;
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

	private static bool IsNtf(GeodeticDatum d)
	{
		return d.Name.StartsWith("Nouvelle Triangulation Francaise", StringComparison.Ordinal);
	}

	public (double X, double Y, double Z) Transform(double x, double y, double z = double.NaN)
	{
		Apply(ref x, ref y, ref z);
		return (X: x, Y: y, Z: z);
	}

	public void Apply(ref double x, ref double y, ref double z)
	{
		_src.ToGeodetic(ref x, ref y, ref z, out var lon, out var lat, out var h);
		double z2 = (_src.Is3D ? h : z);
		z2 = _vert.Pre(lon, lat, z2);
		if (_datumChange)
		{
			bool num = !double.IsNaN(z2) && (_src.Is3D || _dst.Is3D || _vert.ViaEllipsoid);
			double x2;
			double y2;
			double z3;
			if (_grid != null)
			{
				if (_gridForward)
				{
					_grid.NtfToRgf93(_srcEll, _dstEll, lon, lat, double.IsNaN(z2) ? 0.0 : z2, out x2, out y2, out z3);
				}
				else
				{
					_grid.Rgf93ToNtf(_srcEll, lon, lat, double.IsNaN(z2) ? 0.0 : z2, out x2, out y2, out z3);
				}
			}
			else
			{
				_srcEll.ToCartesian(lon, lat, double.IsNaN(z2) ? 0.0 : z2, out x2, out y2, out z3);
				_toWgs.Forward(ref x2, ref y2, ref z3);
				_fromWgs.Inverse(ref x2, ref y2, ref z3);
			}
			_dstEll.ToGeodetic(x2, y2, z3, out lon, out lat, out var h2);
			if (num)
			{
				z2 = h2;
			}
		}
		z2 = _vert.Post(lon, lat, z2);
		_dst.FromGeodetic(lon, lat, z2, out x, out y, out z);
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
