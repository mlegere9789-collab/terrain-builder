using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.IO;

public sealed class HfaSource : IRawRaster, IElevationSource, IDisposable
{
	private sealed record Node(long Pos, int Next, int Child, int DataPos, int DataSize, string Name, string Type);

	private readonly SampleFile _file;

	private SampleFile? _spill;

	private readonly string _path;

	private readonly int _pixelType;

	private readonly int _blockW;

	private readonly int _blockH;

	private readonly int _blocksAcross;

	private readonly int _pixelBytes;

	private readonly (long Off, int Size, bool Valid, int Comp)[] _blocks;

	private readonly double? _nodata;

	private const long MaxBlockBytes = 8388608L;

	private static readonly int[] TypeBits = new int[11]
	{
		1, 2, 4, 8, 8, 16, 16, 32, 32, 32,
		64
	};

	private static readonly char[] TypeKind = new char[11]
	{
		'U', 'U', 'U', 'U', 'I', 'U', 'I', 'U', 'I', 'F',
		'F'
	};

	private byte[]? _zeroBlock;

	public string? SpillPath { get; private set; }

	public GridInfo Info { get; }

	public SourceProvenance Provenance { get; }

	public string FormatName { get; }

	public bool CrsAssumed { get; }

	public string CrsBasis { get; }

	public int Layers { get; }

	public static bool IsHfa(ReadOnlySpan<byte> h)
	{
		if (h.Length >= 15)
		{
			return Encoding.ASCII.GetString(h.Slice(0, 15)) == "EHFA_HEADER_TAG";
		}
		return false;
	}

	private static Node ReadNode(SampleFile f, long pos)
	{
		byte[] b = new byte[124];
		f.ReadAt(pos, b, 124);
		return new Node(pos, BinaryPrimitives.ReadInt32LittleEndian(b), BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(12)), BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(16)), BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(20)), S(24, 64), S(88, 32));
		string S(int o, int n)
		{
			int num = Array.IndexOf(b, (byte)0, o, n);
			return Encoding.ASCII.GetString(b, o, ((num < 0) ? (o + n) : num) - o);
		}
	}

	private static IEnumerable<Node> Children(SampleFile f, Node n)
	{
		long num = n.Child;
		int guard = 0;
		while (num > 0 && guard++ < 100000)
		{
			Node c = ReadNode(f, num);
			yield return c;
			num = c.Next;
		}
	}

	private static byte[] Data(SampleFile f, Node n)
	{
		if (n.DataPos <= 0 || n.DataSize <= 0 || n.DataSize > 67108864)
		{
			return Array.Empty<byte>();
		}
		if ((long)n.DataPos + (long)n.DataSize > f.Length)
		{
			throw new TerraException(Messages.E102((long)n.DataPos + (long)n.DataSize, f.Length, "the data of the Erdas entry '" + n.Name + "'"));
		}
		byte[] array = new byte[n.DataSize];
		f.ReadAt(n.DataPos, array, n.DataSize);
		return array;
	}

	private static string PString(byte[] d, ref int o)
	{
		if (o < 0 || o + 8 > d.Length)
		{
			throw new TerraException(Messages.E101("HFA string field is cut short"));
		}
		int num = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(o));
		o += 8;
		if (num < 0 || o + num > d.Length)
		{
			throw new TerraException(Messages.E101("HFA string field overruns its entry"));
		}
		string result = ((num == 0) ? "" : Encoding.ASCII.GetString(d, o, num).TrimEnd('\0'));
		o += num;
		return result;
	}

	public HfaSource(string path, InputFormatOptions? options = null, string? fallbackCrs = null, string? fallbackVertical = null)
	{
		string path2 = path;
		if (options == null)
		{
			options = new InputFormatOptions();
		}
		_path = path2;
		_file = new SampleFile(path2);
		try
		{
			byte[] array = new byte[24];
			_file.ReadAt(0L, array, 24);
			if (!IsHfa(array))
			{
				throw new TerraException(Messages.E101(path2 + ": not an Erdas Imagine file"));
			}
			int num = BinaryPrimitives.ReadInt32LittleEndian(array.AsSpan(16));
			byte[] array2 = new byte[16];
			_file.ReadAt(num, array2, 16);
			int num2 = BinaryPrimitives.ReadInt32LittleEndian(array2.AsSpan(8));
			Node n2 = ReadNode(_file, num2);
			List<Node> list = (from n in Children(_file, n2)
				where n.Type == "Eimg_Layer"
				select n).ToList();
			if (list.Count == 0)
			{
				throw new TerraException(Messages.E101(path2 + ": the Erdas file has no raster layer"));
			}
			Layers = list.Count;
			int num3 = Math.Max(1, options.Band) - 1;
			if (num3 >= list.Count)
			{
				throw new TerraException(Messages.E110($"layer {options.Band} of a {list.Count}-layer Erdas file", path2));
			}
			Node n3 = list[num3];
			byte[] array3 = Data(_file, n3);
			if (array3.Length < 20)
			{
				throw new TerraException(Messages.E101(path2 + ": the Erdas layer description is too short"));
			}
			int num4 = BinaryPrimitives.ReadInt32LittleEndian(array3);
			int num5 = BinaryPrimitives.ReadInt32LittleEndian(array3.AsSpan(4));
			int num6 = BinaryPrimitives.ReadUInt16LittleEndian(array3.AsSpan(10));
			_blockW = BinaryPrimitives.ReadInt32LittleEndian(array3.AsSpan(12));
			_blockH = BinaryPrimitives.ReadInt32LittleEndian(array3.AsSpan(16));
			_pixelType = num6;
			if (num4 <= 0 || num5 <= 0 || _blockW <= 0 || _blockH <= 0 || (long)num4 * (long)num5 > 2000000000)
			{
				throw new TerraException(Messages.E101(path2 + ": the Erdas layer size is not valid"));
			}
			if (num6 < 0 || num6 >= TypeBits.Length)
			{
				throw new TerraException(Messages.E110($"Erdas pixel type {num6} (complex or unknown)", path2));
			}
			if (TypeBits[num6] < 8)
			{
				throw new TerraException(Messages.E110($"Erdas {TypeBits[num6]}-bit pixels", path2));
			}
			_pixelBytes = TypeBits[num6] / 8;
			if (_blockW > 65536 || _blockH > 65536 || (long)_blockW * (long)_blockH * _pixelBytes > 8388608)
			{
				throw new TerraException(Messages.E110($"Erdas blocks of {_blockW} x {_blockH} pixels (the largest block read is {8} MiB)", path2));
			}
			_blocksAcross = (num4 + _blockW - 1) / _blockW;
			int num7 = (num5 + _blockH - 1) / _blockH;
			List<Node> source = Children(_file, n3).ToList();
			Node node = source.FirstOrDefault((Node n) => n.Type == "Edms_State");
			if (node == null)
			{
				Node n4 = source.FirstOrDefault((Node n) => n.Type == "ImgExternalRaster") ?? throw new TerraException(Messages.E101(path2 + ": the Erdas layer has no block table"));
				byte[] array4 = Data(_file, n4);
				int o = 0;
				if (array4.Length < 16)
				{
					throw new TerraException(Messages.E101(path2 + ": the Erdas spill description is too short"));
				}
				string text = PString(array4, ref o);
				if (o + 24 > array4.Length)
				{
					throw new TerraException(Messages.E101(path2 + ": the Erdas spill description is too short"));
				}
				long num8 = (long)(BinaryPrimitives.ReadUInt32LittleEndian(array4.AsSpan(o + 8)) | ((ulong)BinaryPrimitives.ReadUInt32LittleEndian(array4.AsSpan(o + 12)) << 32));
				int num9 = BinaryPrimitives.ReadInt32LittleEndian(array4.AsSpan(o + 16));
				int num10 = BinaryPrimitives.ReadInt32LittleEndian(array4.AsSpan(o + 20));
				if (num9 < 1 || num10 < 0 || num10 >= num9)
				{
					throw new TerraException(Messages.E101(path2 + ": the Erdas spill description is not valid"));
				}
				string text2 = Path.GetDirectoryName(Path.GetFullPath(path2)) ?? "";
				string leaf = Path.GetFileName(text.Replace('\\', '/'));
				List<string> list2 = new List<string>
				{
					Path.Combine(text2, leaf),
					Path.Combine(text2, Path.GetFileNameWithoutExtension(path2) + ".ige")
				};
				if (Directory.Exists(text2))
				{
					list2.AddRange(from f in Directory.GetFiles(text2, "*.ige")
						where string.Equals(Path.GetFileName(f), leaf, StringComparison.OrdinalIgnoreCase)
						select f);
				}
				SpillPath = list2.FirstOrDefault(File.Exists) ?? throw new TerraException(Messages.E201(path2 + ": the raster data are in the spill file '" + leaf + "', which is not beside it"));
				_spill = new SampleFile(SpillPath);
				long num11 = (long)_blockW * (long)_blockH * _pixelBytes;
				byte[] array5 = new byte[26];
				_spill.ReadAt(0L, array5, 26);
				if (Encoding.ASCII.GetString(array5, 0, 25) != "ERDAS_IMG_EXTERNAL_RASTER")
				{
					throw new TerraException(Messages.E101(SpillPath + ": not an Erdas spill file"));
				}
				int num12 = _blocksAcross * num7;
				if (num8 + (long)num12 * (long)num9 * num11 > _spill.Length)
				{
					throw new TerraException(Messages.E102(num8 + (long)num12 * (long)num9 * num11, _spill.Length, SpillPath));
				}
				_blocks = new(long, int, bool, int)[num12];
				for (int i = 0; i < num12; i++)
				{
					_blocks[i] = (Off: num8 + ((long)i * (long)num9 + num10) * num11, Size: (int)num11, Valid: true, Comp: 0);
				}
			}
			else
			{
				byte[] array6 = Data(_file, node);
				int num13 = 14;
				if (array6.Length < 22)
				{
					throw new TerraException(Messages.E101(path2 + ": the Erdas block table is too short"));
				}
				int num14 = BinaryPrimitives.ReadInt32LittleEndian(array6.AsSpan(num13));
				num13 += 8;
				if (num14 != _blocksAcross * num7 || num13 + (long)num14 * 14L > array6.Length)
				{
					throw new TerraException(Messages.E102(_blocksAcross * num7, num14, path2 + ": the Erdas block table does not match the raster size"));
				}
				_blocks = new(long, int, bool, int)[num14];
				int num15 = 0;
				while (num15 < num14)
				{
					_blocks[num15] = (Off: BinaryPrimitives.ReadUInt32LittleEndian(array6.AsSpan(num13 + 2)), Size: BinaryPrimitives.ReadInt32LittleEndian(array6.AsSpan(num13 + 6)), Valid: BinaryPrimitives.ReadUInt16LittleEndian(array6.AsSpan(num13 + 10)) != 0, Comp: BinaryPrimitives.ReadUInt16LittleEndian(array6.AsSpan(num13 + 12)));
					num15++;
					num13 += 14;
				}
			}
			Node node2 = source.FirstOrDefault((Node n) => n.Type == "Eimg_NonInitializedValue");
			if (node2 != null)
			{
				byte[] array7 = Data(_file, node2);
				if (array7.Length >= 20 && BinaryPrimitives.ReadUInt16LittleEndian(array7.AsSpan(16)) == 10 && array7.Length >= 28)
				{
					_nodata = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(array7.AsSpan(20)));
				}
				else if (array7.Length >= 24 && BinaryPrimitives.ReadUInt16LittleEndian(array7.AsSpan(16)) == 9)
				{
					_nodata = Compat.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(array7.AsSpan(20)));
				}
			}
			Node node3 = Children(_file, list[0]).FirstOrDefault((Node n) => n.Type == "Eprj_MapInfo") ?? Children(_file, n2).FirstOrDefault((Node n) => n.Type == "Eprj_MapInfo");
			if (node3 == null)
			{
				throw new TerraException(Messages.E201(path2 + ": the Erdas file has no map information"));
			}
			byte[] md = Data(_file, node3);
			int o2 = 0;
			string text3 = PString(md, ref o2);
			var (num16, num17) = Coord(ref o2);
			Coord(ref o2);
			var (num18, num19) = Coord(ref o2);
			PString(md, ref o2);
			if (!(num18 > 0.0) || !(num19 > 0.0) || !Compat.IsFinite(num16) || !Compat.IsFinite(num17))
			{
				throw new TerraException(Messages.E201(path2 + ": the Erdas map information is not valid"));
			}
			string text4 = CrsText.ToEpsg(text3);
			string text5 = ((text4.Length > 0) ? ("Erdas map information '" + text3 + "'") : "");
			if (text4.Length == 0)
			{
				Node node4 = Children(_file, list[0]).FirstOrDefault((Node n) => n.Type == "Eprj_ProParameters") ?? Children(_file, n2).FirstOrDefault((Node n) => n.Type == "Eprj_ProParameters");
				if (node4 != null)
				{
					byte[] d = Data(_file, node4);
					Node node5 = Children(_file, node4).FirstOrDefault((Node n) => n.Type == "Eprj_Datum");
					(text4, text5) = ProjectionToCrs(d, ((object)node5 != null) ? Data(_file, node5) : Array.Empty<byte>(), out Msg refusal);
					if (refusal != null)
					{
						throw new TerraException(new Msg(refusal.Code, refusal.Severity, refusal.Text, path2, refusal.Fix));
					}
				}
			}
			if (text4.Length == 0)
			{
				string[] array8 = new string[2]
				{
					path2 + ".prj",
					Path.ChangeExtension(path2, ".prj")
				};
				foreach (string path3 in array8)
				{
					if (File.Exists(path3))
					{
						string text6 = CrsText.ToEpsg(File.ReadAllText(path3));
						if (text6.Length > 0)
						{
							text4 = text6;
							text5 = ".prj sidecar";
							break;
						}
					}
				}
			}
			if (text4.Length == 0)
			{
				text4 = fallbackCrs ?? "";
				text5 = "job CRS (the file states none)";
				CrsAssumed = true;
			}
			CrsBasis = text5;
			double? nodata = _nodata;
			float num20;
			if (nodata.HasValue)
			{
				double valueOrDefault = nodata.GetValueOrDefault();
				if (Compat.IsFinite(valueOrDefault))
				{
					num20 = (float)valueOrDefault;
					goto IL_0d38;
				}
			}
			num20 = -9999f;
			goto IL_0d38;
			IL_0d38:
			float noData = num20;
			Info = new GridInfo(num16, num17, num18, -num19, num4, num5, noData, text4, fallbackVertical ?? "");
			Provenance = new SourceProvenance(new string[1] { path2 }, new string[1] { Hashing.Sha256File(path2) }, new Dictionary<string, string>());
			FormatName = $"Erdas Imagine HFA {num4} x {num5}, {list.Count} layer(s), {((TypeKind[num6] == 'F') ? "float" : ((TypeKind[num6] == 'I') ? "int" : "uint"))}{TypeBits[num6]}, blocks {_blockW} x {_blockH}{(_blocks.Any(((long Off, int Size, bool Valid, int Comp) b) => b.Comp != 0) ? ", compressed" : "")}";
			(double, double) Coord(ref int p)
			{
				int num21 = BinaryPrimitives.ReadInt32LittleEndian(md.AsSpan(p));
				p += 8;
				if (num21 < 1 || p + 16 * num21 > md.Length)
				{
					throw new TerraException(Messages.E201(path2 + ": the Erdas map information is cut short"));
				}
				(double, double) result = (BitConverter.ToDouble(md, p), BitConverter.ToDouble(md, p + 8));
				p += 16 * num21;
				return result;
			}
		}
		catch (Exception ex) when (!ReaderGuard.IsPassThrough(ex))
		{
			_file.Dispose();
			_spill?.Dispose();
			throw new TerraException(ReaderGuard.Describe("Erdas Imagine raster", path2, ex));
		}
		catch
		{
			_file.Dispose();
			_spill?.Dispose();
			throw;
		}
	}

	private static (string crs, string basis) ProjectionToCrs(byte[] d, byte[] datum, out Msg? refusal)
	{
		refusal = null;
		try
		{
			if (d.Length < 14)
			{
				return (crs: "", basis: "");
			}
			int num = 2;
			int num2 = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(num));
			num += 4;
			PString(d, ref num);
			PString(d, ref num);
			int num3 = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(num));
			num += 4;
			int num4 = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(num));
			num += 8;
			double[] array = new double[Math.Min(num4, 15)];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = BitConverter.ToDouble(d, num + 8 * i);
			}
			num += num4 * 8;
			string text = "";
			if (num + 8 <= d.Length)
			{
				num += 8;
				text = PString(d, ref num);
			}
			int o = 0;
			string text2 = ((datum.Length >= 8) ? PString(datum, ref o) : "");
			switch (num2)
			{
			case 0:
			{
				string text5 = ((text2.Length > 0) ? text2 : (text.StartsWith("GRS 1980", StringComparison.OrdinalIgnoreCase) ? "ETRS89" : ((text.Length > 0 && !text.StartsWith("WGS", StringComparison.OrdinalIgnoreCase)) ? text : "")));
				string text6 = UtmDatum.ResolveGeographic(text5);
				if (text6 == null)
				{
					refusal = UtmDatum.GeographicRefusal(text5, "");
					return (crs: "", basis: "");
				}
				return (crs: text6, basis: "Erdas projection parameters (geographic" + ((text5.Length > 0) ? (", " + text5) : "") + ")");
			}
			case 1:
				if (num3 >= 1 && num3 <= 60)
				{
					bool flag = array.Length > 3 && array[3] < 0.0;
					string text3 = ((text2.Length > 0) ? text2 : (text.StartsWith("GRS 1980", StringComparison.OrdinalIgnoreCase) ? "ETRS89" : ((text.Length > 0 && !text.StartsWith("WGS", StringComparison.OrdinalIgnoreCase)) ? text : "")));
					string text4 = UtmDatum.Resolve(text3, num3, flag);
					if (text4 == null)
					{
						refusal = UtmDatum.Refusal(text3, num3, flag, "");
						return (crs: "", basis: "");
					}
					return (crs: text4, basis: $"Erdas projection parameters (UTM zone {num3}{(flag ? "S" : "N")}{((text3.Length > 0) ? (", " + text3) : "")})");
				}
				break;
			}
			if (num2 == 4 && array.Length >= 8)
			{
				double val = array[2] * (180.0 / Math.PI);
				double val2 = array[3] * (180.0 / Math.PI);
				double num5 = array[4] * (180.0 / Math.PI);
				double num6 = array[5] * (180.0 / Math.PI);
				if (Math.Abs(Math.Max(val, val2) - 49.0) < 1E-06 && Math.Abs(Math.Min(val, val2) - 44.0) < 1E-06 && Math.Abs(num5 - 3.0) < 1E-06 && Math.Abs(num6 - 46.5) < 1E-06 && Math.Abs(array[6] - 700000.0) < 0.001 && Math.Abs(array[7] - 6600000.0) < 0.001)
				{
					return (crs: "EPSG:2154", basis: "Erdas projection parameters (Lambert conformal conic matching Lambert-93)");
				}
			}
		}
		catch (Exception ex) when (((ex is ArgumentException || ex is IndexOutOfRangeException || ex is TerraException) ? 1 : 0) != 0)
		{
		}
		return (crs: "", basis: "");
	}

	private float Convert(double v)
	{
		if (double.IsNaN(v))
		{
			return Info.NoData;
		}
		double? nodata = _nodata;
		if (nodata.HasValue)
		{
			double valueOrDefault = nodata.GetValueOrDefault();
			if (v == valueOrDefault)
			{
				return Info.NoData;
			}
		}
		nodata = _nodata;
		if (nodata.HasValue)
		{
			double valueOrDefault2 = nodata.GetValueOrDefault();
			if (_pixelType == 9 && (float)v == (float)valueOrDefault2)
			{
				return Info.NoData;
			}
		}
		if (!Compat.IsFinite(v))
		{
			return Info.NoData;
		}
		return (float)v;
	}

	private byte[] LoadBlock(int index)
	{
		(long Off, int Size, bool Valid, int Comp) tuple = _blocks[index];
		long item = tuple.Off;
		int item2 = tuple.Size;
		bool item3 = tuple.Valid;
		int item4 = tuple.Comp;
		int num = _blockW * _blockH * _pixelBytes;
		if (!item3)
		{
			return _zeroBlock ?? (_zeroBlock = new byte[num]);
		}
		SampleFile sampleFile = _spill ?? _file;
		if (item < 0 || item2 < 0 || item + item2 > sampleFile.Length)
		{
			throw new TerraException(Messages.E102(item + item2, sampleFile.Length, $"block {index} of the Erdas file"));
		}
		byte[] array = new byte[item2];
		sampleFile.ReadAt(item, array, item2);
		if (item4 == 0)
		{
			if (item2 < num)
			{
				throw new TerraException(Messages.E102(num, item2, $"block {index} of the Erdas file is shorter than its pixels"));
			}
			return array;
		}
		return Decompress(array, num);
	}

	private byte[] Decompress(byte[] c, int outBytes)
	{
		if (c.Length < 13)
		{
			throw new TerraException(Messages.E101("an Erdas compressed block is too short"));
		}
		uint num = BinaryPrimitives.ReadUInt32LittleEndian(c);
		int num2 = BinaryPrimitives.ReadInt32LittleEndian(c.AsSpan(4));
		int num3 = BinaryPrimitives.ReadInt32LittleEndian(c.AsSpan(8));
		int num4 = c[12];
		if (num2 < 0 || num3 < 13 || num3 > c.Length)
		{
			throw new TerraException(Messages.E101("an Erdas compressed block has a bad header"));
		}
		int num5;
		switch (num4)
		{
		case 0:
			num5 = 0;
			break;
		case 1:
		case 2:
		case 4:
		case 8:
			num5 = 1;
			break;
		case 16:
			num5 = 2;
			break;
		case 32:
			num5 = 4;
			break;
		default:
			throw new TerraException(Messages.E110($"Erdas run value of {num4} bits"));
		}
		int num6 = num5;
		byte[] array = new byte[outBytes];
		int num7 = outBytes / _pixelBytes;
		int num8 = 0;
		int num9 = 13;
		int num10 = num3;
		for (int i = 0; i < num2; i++)
		{
			if (num8 >= num7)
			{
				break;
			}
			if (num9 >= c.Length)
			{
				throw new TerraException(Messages.E101("an Erdas compressed block ends early"));
			}
			int num11 = c[num9];
			int num12 = 1 + ((num11 & 0xC0) >> 6);
			if (num9 + num12 > c.Length)
			{
				throw new TerraException(Messages.E101("an Erdas compressed block ends early"));
			}
			int num13;
			switch (num11 & 0xC0)
			{
			case 0:
				num13 = num11 & 0x3F;
				num9++;
				break;
			case 64:
				num13 = ((num11 & 0x3F) << 8) | c[num9 + 1];
				num9 += 2;
				break;
			case 128:
				num13 = ((num11 & 0x3F) << 16) | (c[num9 + 1] << 8) | c[num9 + 2];
				num9 += 3;
				break;
			default:
				num13 = ((num11 & 0x3F) << 24) | (c[num9 + 1] << 16) | (c[num9 + 2] << 8) | c[num9 + 3];
				num9 += 4;
				break;
			}
			if (num10 + num6 > c.Length)
			{
				throw new TerraException(Messages.E101("an Erdas compressed block ends early"));
			}
			uint num14 = 0u;
			for (int j = 0; j < num6; j++)
			{
				num14 = (num14 << 8) | c[num10 + j];
			}
			num10 += num6;
			uint num15 = num14 + num;
			int num16 = 0;
			while (num16 < num13 && num8 < num7)
			{
				int num17 = num8 * _pixelBytes;
				switch (_pixelBytes)
				{
				case 1:
					array[num17] = (byte)num15;
					break;
				case 2:
					BinaryPrimitives.WriteUInt16LittleEndian(array.AsSpan(num17), (ushort)num15);
					break;
				case 4:
					BinaryPrimitives.WriteUInt32LittleEndian(array.AsSpan(num17), num15);
					break;
				default:
					throw new TerraException(Messages.E110("compressed 64-bit Erdas pixels"));
				}
				num16++;
				num8++;
			}
		}
		return array;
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
			throw new TerraException(ReaderGuard.Describe("Erdas Imagine raster", Provenance.Paths[0], ex));
		}
	}

	private void ReadCore(GridWindow w, Span<float> dest)
	{
		dest.Slice(0, (int)w.Count).Fill(Info.NoData);
		GridWindow win = w.Intersect(Info.Full);
		if (win.IsEmpty)
		{
			return;
		}
		char kind = TypeKind[_pixelType];
		try
		{
			ReadBlocks(w, dest, win, kind);
		}
		catch (Exception ex) when (!ReaderGuard.IsPassThrough(ex))
		{
			throw new TerraException(ReaderGuard.Describe("Erdas Imagine raster", _path, ex));
		}
	}

	private void ReadBlocks(GridWindow w, Span<float> dest, GridWindow win, char kind)
	{
		for (int i = win.Row0 / _blockH; i <= (win.Row1 - 1) / _blockH; i++)
		{
			for (int j = win.Col0 / _blockW; j <= (win.Col1 - 1) / _blockW; j++)
			{
				Cancel.Poll();
				byte[] b = LoadBlock(i * _blocksAcross + j);
				int num = Math.Max(win.Row0, i * _blockH);
				int num2 = Math.Min(win.Row1, (i + 1) * _blockH);
				int num3 = Math.Max(win.Col0, j * _blockW);
				int num4 = Math.Min(win.Col1, (j + 1) * _blockW);
				for (int k = num; k < num2; k++)
				{
					for (int l = num3; l < num4; l++)
					{
						dest[(k - w.Row0) * w.Cols + (l - w.Col0)] = Convert(SampleCodec.Read(b, ((k - i * _blockH) * _blockW + (l - j * _blockW)) * _pixelBytes, _pixelBytes, kind, le: true));
					}
				}
			}
		}
	}

	public void Dispose()
	{
		_file.Dispose();
		_spill?.Dispose();
	}
}
