using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;

namespace Terra.IO;

public sealed class HgtSource : IRawRaster, IElevationSource, IDisposable
{
	private readonly SampleFile _file;

	private readonly int _n;

	public static readonly int[] Sizes = new int[10] { 121, 241, 301, 361, 401, 601, 1201, 1801, 3601, 7201 };

	public GridInfo Info { get; }

	public SourceProvenance Provenance { get; }

	public string FormatName { get; }

	public bool CrsAssumed => false;

	public string CrsBasis => "SRTM HGT is WGS 84 geographic by definition";

	public string PlacedBy { get; }

	public static bool SizeFits(long length, out int n)
	{
		n = (int)Math.Round(Math.Sqrt((double)length / 2.0));
		if (length % 2 == 0L && (long)n * (long)n * 2 == length)
		{
			return Sizes.Contains(n);
		}
		return false;
	}

	public static bool Looks(string path)
	{
		try
		{
			if (!SizeFits(new FileInfo(path).Length, out var n))
			{
				return false;
			}
			using FileStream fileStream = File.OpenRead(path);
			int num = Math.Min(n, 5);
			byte[] array = new byte[num * n * 2];
			int i;
			int num2;
			for (i = 0; i < array.Length; i += num2)
			{
				num2 = fileStream.Read(array, i, array.Length - i);
				if (num2 <= 0)
				{
					break;
				}
			}
			if (i < array.Length)
			{
				return false;
			}
			int num3 = 0;
			double num4 = double.NaN;
			for (int j = 0; j < num * n; j++)
			{
				short num5 = BinaryPrimitives.ReadInt16BigEndian(array.AsSpan(j * 2));
				if (num5 == short.MinValue)
				{
					num4 = double.NaN;
					continue;
				}
				if (num5 < -500 || num5 > 9000)
				{
					return false;
				}
				if (j % n != 0 && !double.IsNaN(num4) && Math.Abs((double)num5 - num4) > 600.0)
				{
					return false;
				}
				num4 = num5;
				num3++;
			}
			return true;
		}
		catch (IOException)
		{
			return false;
		}
	}

	public HgtSource(string path, InputFormatOptions? options = null)
	{
		if (options == null)
		{
			options = new InputFormatOptions();
		}
		long length = new FileInfo(path).Length;
		if (!SizeFits(length, out _n))
		{
			throw new TerraException(Messages.E101($"{path}: the size {length} is not that of a square HGT tile"));
		}
		Match match = Regex.Match(Path.GetFileNameWithoutExtension(path), "^([NSns])(\\d{1,2})([EWew])(\\d{1,3})(?:\\D|$)", RegexOptions.CultureInvariant);
		double? hgtWestLon = options.HgtWestLon;
		double num;
		double num2;
		string text;
		if (hgtWestLon.HasValue)
		{
			double valueOrDefault = hgtWestLon.GetValueOrDefault();
			hgtWestLon = options.HgtSouthLat;
			if (hgtWestLon.HasValue)
			{
				double valueOrDefault2 = hgtWestLon.GetValueOrDefault();
				num = valueOrDefault;
				num2 = valueOrDefault2;
				text = "Input.HgtWestLon / HgtSouthLat";
				goto IL_018a;
			}
		}
		if (match.Success)
		{
			num2 = int.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) * ((char.ToUpperInvariant(match.Groups[1].Value[0]) != 'S') ? 1 : (-1));
			num = int.Parse(match.Groups[4].Value, System.Globalization.CultureInfo.InvariantCulture) * ((char.ToUpperInvariant(match.Groups[3].Value[0]) != 'W') ? 1 : (-1));
			text = "file name " + match.Value.TrimEnd('.', '_', '-');
			goto IL_018a;
		}
		throw new TerraException(InputMessages.E805(Path.GetFileName(path)));
		IL_018a:
		if (num < -180.0 || num > 179.999 || num2 < -90.0 || num2 > 89.999)
		{
			throw new TerraException(InputMessages.E805(Path.GetFileName(path)));
		}
		PlacedBy = text;
		_file = new SampleFile(path);
		double num3 = 1.0 / (double)(_n - 1);
		Info = new GridInfo(num, num2 + 1.0, num3, -num3, _n, _n, -32768f, "EPSG:4326", "EPSG:5773");
		Provenance = new SourceProvenance(new string[1] { path }, new string[1] { Hashing.Sha256File(path) }, new Dictionary<string, string>());
		FormatName = FormattableString.Invariant($"SRTM HGT {_n} x {_n} samples ({3600.0 / (double)(_n - 1):G3} arc-seconds), south-west corner {num:G} {num2:G} from the {text}");
	}

	public void Read(GridWindow w, Span<float> dest)
	{
		if (dest.Length < w.Count)
		{
			throw new ArgumentException("destination too small");
		}
		dest.Slice(0, (int)w.Count).Fill(Info.NoData);
		GridWindow gridWindow = w.Intersect(Info.Full);
		if (gridWindow.IsEmpty)
		{
			return;
		}
		byte[] array = new byte[gridWindow.Cols * 2];
		for (int i = gridWindow.Row0; i < gridWindow.Row1; i++)
		{
			Cancel.Poll();
			_file.ReadAt(((long)i * (long)_n + gridWindow.Col0) * 2, array, array.Length);
			Span<float> span = dest.Slice((i - w.Row0) * w.Cols + (gridWindow.Col0 - w.Col0), gridWindow.Cols);
			for (int j = 0; j < gridWindow.Cols; j++)
			{
				short num = BinaryPrimitives.ReadInt16BigEndian(array.AsSpan(j * 2));
				span[j] = ((num == short.MinValue) ? Info.NoData : ((float)num));
			}
		}
	}

	public void Dispose()
	{
		_file.Dispose();
	}
}
