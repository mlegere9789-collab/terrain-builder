using System;
using System.IO;
using System.Linq;
using Terra.Core;

namespace Terra.Geodesy;

public sealed class GeocentricGridShift
{
	private readonly double _lon0;

	private readonly double _lat0;

	private readonly double _dlon;

	private readonly double _dlat;

	private readonly int _cols;

	private readonly int _rows;

	private readonly float[] _v;

	public string Name { get; }

	public string Description { get; }

	public string Sha256 { get; init; } = "";


	public GeocentricGridShift(string name, string description, GridRaster r)
	{
		if (r.Bands < 3)
		{
			throw new CrsException("A geocentric shift grid needs three bands (dX, dY, dZ).");
		}
		Name = name;
		Description = description;
		_cols = r.Cols;
		_rows = r.Rows;
		_dlon = r.Dx;
		_dlat = Math.Abs(r.Dy);
		double num = r.X0;
		double num2 = r.Y0;
		if (!r.PixelIsPoint)
		{
			num += r.Dx / 2.0;
			num2 += r.Dy / 2.0;
		}
		bool flag = r.Dy < 0.0;
		_lon0 = num;
		_lat0 = (flag ? (num2 + (double)(r.Rows - 1) * r.Dy) : num2);
		_v = new float[(long)r.Cols * (long)r.Rows * 3];
		for (int i = 0; i < r.Rows; i++)
		{
			for (int j = 0; j < r.Cols; j++)
			{
				int num3 = (flag ? (r.Rows - 1 - i) : i);
				for (int k = 0; k < 3; k++)
				{
					_v[((long)i * (long)r.Cols + j) * 3 + k] = r.Data[((long)num3 * (long)r.Cols + j) * r.Bands + k];
				}
			}
		}
	}

	public bool TryGetShift(double lonDeg, double latDeg, out double dx, out double dy, out double dz)
	{
		dx = (dy = (dz = 0.0));
		double num = (lonDeg - _lon0) / _dlon;
		double num2 = (latDeg - _lat0) / _dlat;
		if (!(num >= -1E-09) || !(num <= (double)(_cols - 1) + 1E-09) || !(num2 >= -1E-09) || !(num2 <= (double)(_rows - 1) + 1E-09))
		{
			return false;
		}
		num = Compat.Clamp(num, 0.0, _cols - 1);
		num2 = Compat.Clamp(num2, 0.0, _rows - 1);
		int i = Math.Min((int)num, _cols - 2);
		int j = Math.Min((int)num2, _rows - 2);
		double tx = num - (double)i;
		double ty = num2 - (double)j;
		dx = Interp(0);
		dy = Interp(1);
		dz = Interp(2);
		return true;
		double Interp(int k)
		{
			double num3 = _v[((long)j * (long)_cols + i) * 3 + k];
			double num4 = _v[((long)j * (long)_cols + i + 1) * 3 + k];
			double num5 = _v[((long)(j + 1) * (long)_cols + i) * 3 + k];
			double num6 = _v[((long)(j + 1) * (long)_cols + i + 1) * 3 + k];
			return (1.0 - tx) * (1.0 - ty) * num3 + tx * (1.0 - ty) * num4 + (1.0 - tx) * ty * num5 + tx * ty * num6;
		}
	}

	public void NtfToRgf93(Ellipsoid ntf, Ellipsoid rgf, double lon, double lat, double h, out double x, out double y, out double z)
	{
		ntf.ToCartesian(lon, lat, h, out var x2, out var y2, out var z2);
		double num = 0.0;
		double num2 = 0.0;
		double num3 = 0.0;
		for (int i = 0; i < 10; i++)
		{
			rgf.ToGeodetic(x2 + num, y2 + num2, z2 + num3, out var lon2, out var lat2, out var _);
			if (!TryGetShift(lon2 * 180.0 / Math.PI, lat2 * 180.0 / Math.PI, out var dx, out var dy, out var dz))
			{
				throw new CrsException(System.FormattableString.Invariant($"The point ({lon2 * 180.0 / Math.PI:F5}, {lat2 * 180.0 / Math.PI:F5}) is outside the {Name} grid (France, lon -5.5..10, lat 41..52)."));
			}
			bool num4 = Math.Abs(dx - num) + Math.Abs(dy - num2) + Math.Abs(dz - num3) < 1E-12;
			num = dx;
			num2 = dy;
			num3 = dz;
			if (num4)
			{
				break;
			}
		}
		x = x2 + num;
		y = y2 + num2;
		z = z2 + num3;
	}

	public void Rgf93ToNtf(Ellipsoid rgf, double lon, double lat, double h, out double x, out double y, out double z)
	{
		rgf.ToCartesian(lon, lat, h, out var x2, out var y2, out var z2);
		if (!TryGetShift(lon * 180.0 / Math.PI, lat * 180.0 / Math.PI, out var dx, out var dy, out var dz))
		{
			throw new CrsException(System.FormattableString.Invariant($"The point ({lon * 180.0 / Math.PI:F5}, {lat * 180.0 / Math.PI:F5}) is outside the {Name} grid (France, lon -5.5..10, lat 41..52)."));
		}
		x = x2 - dx;
		y = y2 - dy;
		z = z2 - dz;
	}

	public static GeocentricGridShift? TryLoadDefault()
	{
		foreach (string item in HeightGrid.SearchFolders())
		{
			string path = Path.Combine(item, "fr_ign_gr3df97a.tif");
			if (File.Exists(path))
			{
				return From(File.ReadAllBytes(path));
			}
		}
		using Stream stream = typeof(GeocentricGridShift).Assembly.GetManifestResourceStream("fr_ign_gr3df97a.tif");
		if (stream == null)
		{
			return null;
		}
		MemoryStream memoryStream = new MemoryStream();
		stream.CopyTo(memoryStream);
		return From(memoryStream.ToArray());
	}

	private static GeocentricGridShift From(byte[] bytes)
	{
		GridRaster gridRaster = GridTiff.Read(new MemoryStream(bytes));
		return new GeocentricGridShift("gr3df97a", string.Join(" ", new string[2] { gridRaster.Description, gridRaster.Copyright }.Where((string x) => x.Length > 0)), gridRaster)
		{
			Sha256 = Compat.ToHexString(Compat.Sha256(bytes)).ToLowerInvariant()
		};
	}
}
