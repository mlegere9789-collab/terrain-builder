using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Core;

namespace Terra.IO;

public sealed class HdrRasterSource : IRawRaster, IElevationSource, IDisposable
{
	private sealed class P
	{
		public bool Envi;

		public int Cols;

		public int Rows;

		public int Bands = 1;

		public int Bytes;

		public char Kind = 'U';

		public bool Le = true;

		public string Layout = "BIL";

		public long Offset;

		public double? Ulx;

		public double? Uly;

		public double? Dx;

		public double? Dy;

		public bool CornerRef;

		public float? NoData;

		public string Crs = "";

		public string CrsBasis = "";

		public double[]? Gain;

		public double[]? Bias;

		public double? RefX;

		public double? RefY;

		public double? East;

		public double? North;

		public string Projection = "";

		public Msg? Refusal;
	}

	private readonly SampleFile _file;

	private readonly long _offset;

	private readonly int _bands;

	private readonly int _band;

	private readonly int _bytes;

	private readonly char _kind;

	private readonly bool _le;

	private readonly string _layout;

	private readonly double _gain;

	private readonly double _bias;

	private readonly float _noData;

	public GridInfo Info { get; }

	public SourceProvenance Provenance { get; }

	public string FormatName { get; }

	public bool CrsAssumed { get; }

	public string CrsBasis { get; }

	public string HeaderPath { get; }

	public int Bands => _bands;

	public static string? FindHeader(string dataPath)
	{
		string[] array = new string[4]
		{
			dataPath + ".hdr",
			Path.ChangeExtension(dataPath, ".hdr"),
			dataPath + ".HDR",
			Path.ChangeExtension(dataPath, ".HDR")
		};
		foreach (string text in array)
		{
			if (text != dataPath && File.Exists(text))
			{
				return text;
			}
		}
		return null;
	}

	public static bool IsHeaderText(ReadOnlySpan<byte> head)
	{
		ReadOnlySpan<byte> readOnlySpan = head;
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			byte b = readOnlySpan[i];
			if (b == 0 || (b < 32 && b != 9 && b != 10 && b != 13) || b >= 128)
			{
				return false;
			}
		}
		string text = Encoding.ASCII.GetString(head).TrimStart();
		if (text.StartsWith("ENVI", StringComparison.Ordinal))
		{
			return true;
		}
		string input = text.ToUpperInvariant();
		if (Regex.IsMatch(input, "(^|\\n)\\s*NCOLS\\s+\\d+", RegexOptions.CultureInvariant) && Regex.IsMatch(input, "(^|\\n)\\s*NROWS\\s+\\d+", RegexOptions.CultureInvariant))
		{
			return Regex.IsMatch(input, "(^|\\n)\\s*(NBITS|ULXMAP|BYTEORDER|LAYOUT|NBANDS)\\s+", RegexOptions.CultureInvariant);
		}
		return false;
	}

	public static string? FindDataFile(string hdrPath)
	{
		string path = Path.GetDirectoryName(hdrPath) ?? "";
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(hdrPath);
		List<string> list = new List<string> { Path.Combine(path, fileNameWithoutExtension) };
		string[] array = new string[11]
		{
			".flt", ".bil", ".bip", ".bsq", ".dat", ".raw", ".img", ".bin", ".hgt", ".int",
			".adf"
		};
		foreach (string text in array)
		{
			list.Add(Path.Combine(path, fileNameWithoutExtension + text));
		}
		foreach (string item in list)
		{
			if (File.Exists(item) && !string.Equals(item, hdrPath, StringComparison.OrdinalIgnoreCase) && MatchesHeader(item))
			{
				return item;
			}
		}
		return null;
	}

	public static bool MatchesHeader(string dataPath)
	{
		try
		{
			string text = FindHeader(dataPath);
			if (text == null)
			{
				return false;
			}
			byte[] array = new byte[512];
			int length;
			using (FileStream fileStream = File.OpenRead(text))
			{
				length = fileStream.Read(array, 0, array.Length);
			}
			if (!IsHeaderText(array.AsSpan(0, length)))
			{
				return false;
			}
			P p = Parse(File.ReadAllText(text, Encoding.ASCII));
			long length2 = new FileInfo(dataPath).Length;
			long num = p.Offset + (long)p.Cols * (long)p.Rows * p.Bands * p.Bytes;
			return length2 == num || (length2 > num && p.Offset > 0);
		}
		catch (Exception ex) when (((ex is TerraException || ex is IOException || ex is FormatException || ex is OverflowException) ? 1 : 0) != 0)
		{
			return false;
		}
	}

	private static string BlockValue(Dictionary<string, string> d, string k)
	{
		if (!d.TryGetValue(k, out string value))
		{
			return "";
		}
		return value;
	}

	private static P Parse(string text)
	{
		P p = new P();
		CultureInfo inv = CultureInfo.InvariantCulture;
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		string[] array = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
		p.Envi = array.Length != 0 && array[0].Trim().StartsWith("ENVI", StringComparison.Ordinal);
		P p3;
		if (p.Envi)
		{
			for (int i = 1; i < array.Length; i++)
			{
				string text2 = array[i];
				int num = text2.IndexOf('=');
				if (num < 0)
				{
					continue;
				}
				string key = text2.Substring(0, num).Trim().ToLowerInvariant();
				string text3 = text2.Substring(num + 1).Trim();
				if (text3.StartsWith("{") && !text3.Contains('}'))
				{
					StringBuilder stringBuilder = new StringBuilder(text3);
					while (++i < array.Length)
					{
						stringBuilder.Append(' ').Append(array[i].Trim());
						if (array[i].Contains('}'))
						{
							break;
						}
					}
					text3 = stringBuilder.ToString();
				}
				dictionary[key] = text3.Trim('{', '}', ' ');
			}
			p.Cols = int.Parse(BlockValue(dictionary, "samples"), inv);
			p.Rows = int.Parse(BlockValue(dictionary, "lines"), inv);
			p.Bands = ((!dictionary.ContainsKey("bands")) ? 1 : int.Parse(dictionary["bands"], inv));
			p.Offset = (dictionary.ContainsKey("header offset") ? long.Parse(dictionary["header offset"], inv) : 0);
			int num2 = int.Parse(BlockValue(dictionary, "data type"), inv);
			P p2 = p;
			p3 = p;
			(int, char) tuple = num2 switch
			{
				1 => (1, 'U'), 
				2 => (2, 'I'), 
				3 => (4, 'I'), 
				4 => (4, 'F'), 
				5 => (8, 'F'), 
				12 => (2, 'U'), 
				13 => (4, 'U'), 
				14 => (8, 'I'), 
				15 => (8, 'U'), 
				_ => throw new TerraException(Messages.E110($"ENVI data type {num2}")), 
			};
			p2.Bytes = tuple.Item1;
			p3.Kind = tuple.Item2;
			p.Layout = BlockValue(dictionary, "interleave").ToUpperInvariant();
			if (p.Layout.Length == 0)
			{
				p.Layout = "BSQ";
			}
			p.Le = BlockValue(dictionary, "byte order").Trim() != "1";
			if (dictionary.TryGetValue("data ignore value", out var value) && double.TryParse(value.Trim(), NumberStyles.Float, inv, out var result))
			{
				p.NoData = (float)result;
			}
			if (dictionary.TryGetValue("data gain values", out var value2))
			{
				p.Gain = (from x in value2.Split(',')
					select double.Parse(x.Trim(), inv)).ToArray();
			}
			if (dictionary.TryGetValue("data offset values", out var value3))
			{
				p.Bias = (from x in value3.Split(',')
					select double.Parse(x.Trim(), inv)).ToArray();
			}
			if (dictionary.TryGetValue("map info", out var value4))
			{
				string[] array2 = (from x in value4.Split(',')
					select x.Trim()).ToArray();
				if (array2.Length >= 7)
				{
					p.Projection = array2[0];
					p.RefX = double.Parse(array2[1], inv);
					p.RefY = double.Parse(array2[2], inv);
					p.East = double.Parse(array2[3], inv);
					p.North = double.Parse(array2[4], inv);
					p.Dx = double.Parse(array2[5], inv);
					p.Dy = double.Parse(array2[6], inv);
					string.Join(",", array2.Skip(7));
					int result2;
					if (p.Projection.StartsWith("Geographic", StringComparison.OrdinalIgnoreCase))
					{
						string text4 = ((array2.Length > 7) ? array2[7] : "WGS-84");
						string text5 = UtmDatum.ResolveGeographic(text4);
						if (text5 == null)
						{
							p.Refusal = UtmDatum.GeographicRefusal(text4, "");
						}
						else
						{
							p.Crs = text5;
							p.CrsBasis = "ENVI map info (geographic lat/lon, " + text4 + ")";
						}
					}
					else if (p.Projection.Equals("UTM", StringComparison.OrdinalIgnoreCase) && array2.Length >= 9 && int.TryParse(array2[7], NumberStyles.Integer, inv, out result2) && result2 >= 1 && result2 <= 60)
					{
						bool flag = array2[8].Equals("South", StringComparison.OrdinalIgnoreCase);
						string text6 = ((array2.Length > 9) ? array2[9] : "WGS-84");
						string text7 = UtmDatum.Resolve(text6, result2, flag);
						if (text7 == null)
						{
							p.Refusal = UtmDatum.Refusal(text6, result2, flag, "");
						}
						else
						{
							p.Crs = text7;
							p.CrsBasis = $"ENVI map info (UTM zone {result2}{(flag ? "S" : "N")}, {text6})";
						}
					}
				}
			}
			if (dictionary.TryGetValue("coordinate system string", out var value5))
			{
				string text8 = CrsText.ToEpsg(value5);
				if (text8.Length > 0)
				{
					p.Crs = text8;
					p.CrsBasis = "ENVI coordinate system string";
				}
			}
			goto IL_0bf7;
		}
		string[] array3 = array;
		for (int j = 0; j < array3.Length; j++)
		{
			string text9 = array3[j].Trim();
			if (text9.Length != 0 && !text9.StartsWith("#"))
			{
				string[] array4 = text9.Split(new char[3] { ' ', '\t', '=' }, 2, StringSplitOptions.RemoveEmptyEntries);
				if (array4.Length == 2)
				{
					dictionary[array4[0].ToUpperInvariant()] = array4[1].Trim();
				}
			}
		}
		p.Cols = int.Parse(BlockValue(dictionary, "NCOLS"), inv);
		p.Rows = int.Parse(BlockValue(dictionary, "NROWS"), inv);
		p.Bands = ((!dictionary.ContainsKey("NBANDS")) ? 1 : int.Parse(dictionary["NBANDS"], inv));
		bool flag2 = !dictionary.ContainsKey("NBITS") && !dictionary.ContainsKey("PIXELTYPE") && dictionary.ContainsKey("BYTEORDER") && dictionary.ContainsKey("CELLSIZE") && (dictionary.ContainsKey("XLLCORNER") || dictionary.ContainsKey("XLLCENTER"));
		int num3 = (dictionary.ContainsKey("NBITS") ? int.Parse(dictionary["NBITS"], inv) : (flag2 ? 32 : 8));
		p.Bytes = num3 / 8;
		string text10 = (flag2 ? "FLOAT" : BlockValue(dictionary, "PIXELTYPE").ToUpperInvariant());
		p.Kind = (text10.StartsWith("FLOAT") ? 'F' : (text10.StartsWith("SIGNED") ? 'I' : 'U'));
		bool flag3 = p.Kind == 'F';
		if (flag3)
		{
			int j = p.Bytes;
			bool flag4 = ((j == 4 || j == 8) ? true : false);
			flag3 = !flag4;
		}
		if (flag3)
		{
			throw new TerraException(Messages.E110($"float raster of {num3} bits"));
		}
		switch (num3)
		{
		case 8:
		case 16:
		case 32:
		case 64:
			flag3 = true;
			break;
		default:
			flag3 = false;
			break;
		}
		if (!flag3)
		{
			throw new TerraException(Messages.E110($"{num3} bits per sample"));
		}
		string text11 = BlockValue(dictionary, "BYTEORDER").ToUpperInvariant();
		p3 = p;
		if (text11 == null || text11.Length != 0)
		{
			switch (text11)
			{
			case "I":
			case "LSBFIRST":
			case "LSB":
				break;
			default:
				goto IL_098a;
			}
		}
		flag3 = true;
		goto IL_098d;
		IL_098a:
		flag3 = false;
		goto IL_098d;
		IL_0bf7:
		if (p.Cols <= 0 || p.Rows <= 0 || p.Bands <= 0 || p.Offset < 0)
		{
			throw new TerraException(Messages.E101("the header gives no usable size"));
		}
		if ((long)p.Cols * (long)p.Rows > 2000000000)
		{
			throw new TerraException(Messages.E110(System.FormattableString.Invariant($"a raster of {(long)p.Cols * (long)p.Rows:N0} nodes")));
		}
		switch (p.Layout)
		{
		case "BIL":
		case "BIP":
		case "BSQ":
			flag3 = true;
			break;
		default:
			flag3 = false;
			break;
		}
		if (!flag3)
		{
			throw new TerraException(Messages.E110("band layout '" + p.Layout + "'"));
		}
		return p;
		IL_098d:
		p3.Le = flag3;
		p.Layout = (dictionary.ContainsKey("LAYOUT") ? dictionary["LAYOUT"].ToUpperInvariant() : "BIL");
		p.Offset = (dictionary.ContainsKey("SKIPBYTES") ? long.Parse(dictionary["SKIPBYTES"], inv) : 0);
		if (dictionary.TryGetValue("NODATA", out var value6) || dictionary.TryGetValue("NODATA_VALUE", out value6))
		{
			p.NoData = float.Parse(value6.Split(' ')[0], inv);
		}
		if (dictionary.ContainsKey("ULXMAP") && dictionary.ContainsKey("ULYMAP"))
		{
			p.Ulx = double.Parse(dictionary["ULXMAP"], inv);
			p.Uly = double.Parse(dictionary["ULYMAP"], inv);
		}
		if (dictionary.ContainsKey("XLLCORNER") && dictionary.ContainsKey("YLLCORNER"))
		{
			p.Ulx = double.Parse(dictionary["XLLCORNER"], inv);
			p.Uly = double.Parse(dictionary["YLLCORNER"], inv) + (double)p.Rows * (dictionary.ContainsKey("YDIM") ? double.Parse(dictionary["YDIM"], inv) : double.Parse(dictionary.GetValueOrDefault("CELLSIZE", "1"), inv));
			p.CornerRef = true;
		}
		if (dictionary.ContainsKey("XDIM"))
		{
			p.Dx = double.Parse(dictionary["XDIM"], inv);
		}
		else if (dictionary.ContainsKey("CELLSIZE"))
		{
			p.Dx = double.Parse(dictionary["CELLSIZE"], inv);
		}
		if (dictionary.ContainsKey("YDIM"))
		{
			p.Dy = double.Parse(dictionary["YDIM"], inv);
		}
		else if (dictionary.ContainsKey("CELLSIZE"))
		{
			p.Dy = double.Parse(dictionary["CELLSIZE"], inv);
		}
		goto IL_0bf7;
	}

	public HdrRasterSource(string dataPath, InputFormatOptions? options = null, string? fallbackCrs = null, string? fallbackVertical = null)
	{
		if (options == null)
		{
			options = new InputFormatOptions();
		}
		string hdr = FindHeader(dataPath) ?? throw new TerraException(Messages.E101(dataPath + ": no .hdr header file beside it"));
		HeaderPath = hdr;
		P p = ReaderGuard.Run("HDR raster", hdr, () => Parse(File.ReadAllText(hdr, Encoding.ASCII)));
		if (p.Refusal != null)
		{
			throw new TerraException(new Msg(p.Refusal.Code, p.Refusal.Severity, p.Refusal.Text, hdr, p.Refusal.Fix));
		}
		_file = new SampleFile(dataPath);
		try
		{
			long num = p.Offset + (long)p.Cols * (long)p.Rows * p.Bands * p.Bytes;
			if (_file.Length < num)
			{
				throw new TerraException(Messages.E102(num, _file.Length, dataPath));
			}
			_offset = p.Offset;
			_bands = p.Bands;
			_bytes = p.Bytes;
			_kind = p.Kind;
			_le = p.Le;
			_layout = p.Layout;
			_band = Math.Max(1, options.Band) - 1;
			if (_band >= p.Bands)
			{
				throw new TerraException(Messages.E110($"band {options.Band} of a {p.Bands}-band raster", dataPath));
			}
			_gain = ((p.Gain != null && _band < p.Gain.Length) ? p.Gain[_band] : 1.0);
			_bias = ((p.Bias != null && _band < p.Bias.Length) ? p.Bias[_band] : 0.0);
			double value;
			double value2;
			double num2;
			double num3;
			if (p.Envi)
			{
				if (!p.RefX.HasValue || !p.Dx.HasValue || !p.Dy.HasValue)
				{
					throw new TerraException(Messages.E201(dataPath + ": the ENVI header has no map info"));
				}
				value = p.Dx.Value;
				value2 = p.Dy.Value;
				num2 = p.East.Value + (1.5 - p.RefX.Value) * value;
				num3 = p.North.Value - (1.5 - p.RefY.Value) * value2;
			}
			else
			{
				if (!p.Ulx.HasValue || !p.Dx.HasValue || !p.Dy.HasValue)
				{
					throw new TerraException(Messages.E201(dataPath + ": the header has no ULXMAP / ULYMAP / XDIM / YDIM"));
				}
				value = p.Dx.Value;
				value2 = p.Dy.Value;
				num2 = p.Ulx.Value;
				num3 = p.Uly.Value;
				if (p.CornerRef)
				{
					num2 += value / 2.0;
					num3 -= value2 / 2.0;
				}
			}
			if (!(value > 0.0) || !(value2 > 0.0) || !Compat.IsFinite(num2) || !Compat.IsFinite(num3))
			{
				throw new TerraException(Messages.E201(dataPath + ": the header's pixel size or origin is not valid"));
			}
			string text = p.Crs;
			string text2 = p.CrsBasis;
			if (text.Length == 0)
			{
				string[] array = new string[2]
				{
					dataPath + ".prj",
					Path.ChangeExtension(dataPath, ".prj")
				};
				foreach (string path in array)
				{
					if (File.Exists(path))
					{
						string text3 = CrsText.ToEpsg(File.ReadAllText(path));
						if (text3.Length > 0)
						{
							text = text3;
							text2 = ".prj sidecar";
							break;
						}
					}
				}
			}
			if (text.Length == 0)
			{
				text = fallbackCrs ?? "";
				text2 = "job CRS (the file states none)";
				CrsAssumed = true;
			}
			CrsBasis = text2;
			float num4 = (_noData = p.NoData ?? (-9999f));
			Info = new GridInfo(num2, num3, value, -value2, p.Cols, p.Rows, Compat.IsFinite(num4) ? num4 : (-9999f), text, fallbackVertical ?? "");
			Provenance = new SourceProvenance(new string[1] { dataPath }, new string[1] { Hashing.Sha256File(dataPath) }, new Dictionary<string, string> { ["header"] = Path.GetFileName(hdr) });
			FormatName = $"{(p.Envi ? "ENVI" : "Esri")} {p.Layout} raster {p.Cols} x {p.Rows}, {p.Bands} band(s), {((p.Kind == 'F') ? "float" : ((p.Kind == 'I') ? "int" : "uint"))}{p.Bytes * 8}, {(p.Le ? "little" : "big")} endian";
		}
		catch (Exception ex) when (!ReaderGuard.IsPassThrough(ex))
		{
			_file.Dispose();
			throw new TerraException(ReaderGuard.Describe("HDR raster", dataPath, ex));
		}
		catch
		{
			_file.Dispose();
			throw;
		}
	}

	public void Read(GridWindow w, Span<float> dest)
	{
		if (dest.Length < w.Count)
		{
			throw new ArgumentException("destination too small");
		}
		try
		{
			ReadCore(w, dest);
			ElevationSanity.Clean(dest.Slice(0, (int)w.Count), Info.NoData);
		}
		catch (Exception ex) when (!ReaderGuard.IsPassThrough(ex))
		{
			throw new TerraException(ReaderGuard.Describe("HDR raster", HeaderPath, ex));
		}
	}

	private void ReadCore(GridWindow w, Span<float> dest)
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
		int cols = Info.Cols;
		byte[] array = new byte[gridWindow.Cols * _bytes * ((!(_layout == "BIP")) ? 1 : _bands)];
		for (int i = gridWindow.Row0; i < gridWindow.Row1; i++)
		{
			Cancel.Poll();
			Span<float> span = dest.Slice((i - w.Row0) * w.Cols + (gridWindow.Col0 - w.Col0), gridWindow.Cols);
			if (_layout == "BIP")
			{
				long offset = _offset + ((long)i * (long)cols + gridWindow.Col0) * _bands * _bytes;
				byte[] array2 = new byte[gridWindow.Cols * _bands * _bytes];
				_file.ReadAt(offset, array2, array2.Length);
				for (int j = 0; j < gridWindow.Cols; j++)
				{
					span[j] = Map(SampleCodec.Read(array2, (j * _bands + _band) * _bytes, _bytes, _kind, _le));
				}
			}
			else
			{
				long offset2 = ((_layout == "BIL") ? (_offset + (((long)i * (long)_bands + _band) * cols + gridWindow.Col0) * _bytes) : (_offset + ((long)_band * (long)Info.Rows * cols + (long)i * (long)cols + gridWindow.Col0) * _bytes));
				_file.ReadAt(offset2, array, gridWindow.Cols * _bytes);
				for (int k = 0; k < gridWindow.Cols; k++)
				{
					span[k] = Map(SampleCodec.Read(array, k * _bytes, _bytes, _kind, _le));
				}
			}
		}
	}

	private float Map(double raw)
	{
		if (double.IsNaN(raw))
		{
			return Info.NoData;
		}
		if (Compat.IsFinite(_noData) && (float)raw == _noData)
		{
			return Info.NoData;
		}
		double num = raw * _gain + _bias;
		if (!Compat.IsFinite(num))
		{
			return Info.NoData;
		}
		return (float)num;
	}

	public void Dispose()
	{
		_file.Dispose();
	}
}
