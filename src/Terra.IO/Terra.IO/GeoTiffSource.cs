using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.IO;

public sealed class GeoTiffSource : IElevationSource, IDisposable
{
	private readonly string _path;

	private readonly FileStream _fs;

	private readonly bool _le;

	private readonly long[] _offsets;

	private readonly long[] _counts;

	private readonly float? _rawNoData;

	private readonly double? _lercIntSentinel;

	private const long MaxChunkBytes = 1073741824L;

	public long ChunksRead;

	private readonly ChunkCache _cache;

	private readonly long _cacheOwner = ChunkCache.NewOwner();

	private readonly int _pix;

	private readonly int _sel;

	private readonly int _planeShift;

	private readonly double _scale = 1.0;

	private readonly double _offset;

	private static readonly Regex ElevationName = new Regex("elev|height|altitude|\\bdem\\b|\\bdtm\\b|\\bdsm\\b|mnt|mns|mnh|terrain|ground|\\bz\\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private float[]? _oldJpeg;

	public bool LercMaskedIntegerNoData => _lercIntSentinel.HasValue;

	public RasterHeader Header { get; }

	public GridInfo Info { get; }

	public SourceProvenance Provenance { get; }

	public RasterByteSource Bytes { get; }

	public ChunkCache Cache => _cache;

	public int SelectedBand { get; }

	public string BandName
	{
		get
		{
			IReadOnlyList<string> bandNames = Header.BandNames;
			if (bandNames == null || SelectedBand - 1 >= bandNames.Count)
			{
				return "";
			}
			return bandNames[SelectedBand - 1];
		}
	}

	private static int ChooseBand(RasterHeader h, int requested, string path)
	{
		if (requested > 0)
		{
			if (requested > h.SamplesPerPixel)
			{
				throw new TerraException(Messages.E110($"band {requested} of a {h.SamplesPerPixel}-band GeoTIFF", path));
			}
			return requested;
		}
		if (h.BandNames != null)
		{
			for (int i = 0; i < h.BandNames.Count && i < h.SamplesPerPixel; i++)
			{
				if (ElevationName.IsMatch(h.BandNames[i]))
				{
					return i + 1;
				}
			}
		}
		return 1;
	}

	public GeoTiffSource(string path, string? sha256 = null, IReadOnlyDictionary<string, string>? sidecar = null, bool memoryMap = true, ChunkCache? chunkCache = null, int band = 0, bool allowAffine = false)
	{
		_cache = chunkCache ?? ChunkCache.Shared;
		_path = path;
		_fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
		try
		{
			(RasterHeader, bool, long[], long[]) tuple = ReaderGuard.Run("GeoTIFF", path, () => ParseHeader(_fs));
			RasterHeader item = tuple.Item1;
			bool item2 = tuple.Item2;
			long[] item3 = tuple.Item3;
			long[] item4 = tuple.Item4;
			Header = item;
			_le = item2;
			_offsets = item3;
			_counts = item4;
			_pix = ((item.Planar == 2) ? 1 : item.SamplesPerPixel);
			SelectedBand = ((item.SamplesPerPixel == 1) ? 1 : ChooseBand(item, band, path));
			_sel = ((item.Planar != 2) ? (SelectedBand - 1) : 0);
			double[] bandScaleOffset = item.BandScaleOffset;
			if (bandScaleOffset != null && 2 * SelectedBand <= bandScaleOffset.Length)
			{
				_scale = bandScaleOffset[2 * (SelectedBand - 1)];
				_offset = bandScaleOffset[2 * (SelectedBand - 1) + 1];
			}
			else
			{
				_scale = item.Scale;
				_offset = item.Offset;
			}
			if (item.Planar == 2)
			{
				_planeShift = (SelectedBand - 1) * (item3.Length / item.SamplesPerPixel);
			}
			Bytes = new RasterByteSource(_fs, memoryMap);
			if (!item.HasGeoref)
			{
				throw new TerraException(Messages.E201(path));
			}
			if (item.Affine != null && !allowAffine)
			{
				throw new TerraException(Messages.E110("a rotated, sheared or flipped GeoTIFF (it has to be re-gridded north-up: open it with GeoTiffSource.OpenNorthUp or the pipeline's tile loader)", path));
			}
			if (item.RasterType == RasterType.Unknown)
			{
				throw new TerraException(Messages.E204(path));
			}
			double num = ((item.RasterType == RasterType.PixelIsArea) ? 0.5 : 0.0);
			double x = item.TieX + (0.0 + num - item.TieI) * item.ScaleX;
			double y = item.TieY - (0.0 + num - item.TieJ) * item.ScaleY;
			string crsCode = item.CrsCode;
			string text = ((item.VerticalCs > 0) ? ("EPSG:" + item.VerticalCs) : "");
			if (text.Length == 0 && item.GeoAscii.Contains("5720"))
			{
				text = "EPSG:5720";
			}
			_rawNoData = item.NoData;
			if (item.Compression == 34887 && item.SampleFormat != 3 && !item.NoData.HasValue)
			{
				_lercIntSentinel = ((item.SampleFormat == 2) ? (-Math.Pow(2.0, Math.Min(item.Bits, 32) - 1)) : (Math.Pow(2.0, Math.Min(item.Bits, 32)) - 1.0));
			}
			float? noData = item.NoData;
			float num2;
			if (noData.HasValue)
			{
				float valueOrDefault = noData.GetValueOrDefault();
				if (Compat.IsFinite(valueOrDefault))
				{
					num2 = valueOrDefault;
					goto IL_0349;
				}
			}
			num2 = ((!item.NoData.HasValue) ? (-9999f) : float.MinValue);
			goto IL_0349;
			IL_0349:
			float noData2 = num2;
			Info = new GridInfo(x, y, item.ScaleX, -item.ScaleY, item.Width, item.Height, noData2, crsCode, text);
			Provenance = new SourceProvenance(new string[1] { path }, new string[1] { sha256 ?? Hashing.Sha256File(path) }, sidecar ?? new Dictionary<string, string>());
		}
		catch
		{
			Bytes?.Dispose();
			_fs.Dispose();
			throw;
		}
	}

	public static IElevationSource OpenNorthUp(string path, string? sha256 = null, int band = 0)
	{
		GeoTiffSource geoTiffSource = new GeoTiffSource(path, sha256, null, memoryMap: true, null, band, allowAffine: true);
		double[] affine = geoTiffSource.Header.Affine;
		if (affine == null)
		{
			return geoTiffSource;
		}
		try
		{
			return new AffineSource(geoTiffSource, affine, geoTiffSource.Header.RasterType == RasterType.PixelIsPoint, geoTiffSource.Header.CrsCode, geoTiffSource.Info.Vertical);
		}
		catch
		{
			geoTiffSource.Dispose();
			throw;
		}
	}

	private static int TypeSize(int t)
	{
		switch (t)
		{
		case 1:
		case 2:
		case 6:
		case 7:
			return 1;
		case 3:
		case 8:
			return 2;
		case 4:
		case 9:
		case 11:
			return 4;
		case 5:
		case 10:
		case 12:
		case 16:
		case 17:
		case 18:
			return 8;
		default:
			return 0;
		}
	}

	public static (RasterHeader, bool, long[], long[]) ParseHeader(FileStream fs, bool allowRgb = false)
	{
		FileStream fs2 = fs;
		return ReaderGuard.Run("GeoTIFF", fs2.Name, () => ParseHeaderCore(fs2, allowRgb));
	}

	private static (RasterHeader, bool, long[], long[]) ParseHeaderCore(FileStream fs, bool allowRgb)
	{
		long length = fs.Length;
		byte[] array = new byte[16];
		fs.Seek(0L, SeekOrigin.Begin);
		if (fs.Read(array, 0, 8) < 8)
		{
			throw new TerraException(Messages.E102(8L, length, fs.Name));
		}
		bool le = array[0] == 73 && array[1] == 73;
		if (!le && (array[0] != 77 || array[1] != 77))
		{
			throw new TerraException(Messages.E101(fs.Name));
		}
		int num = U16(array.AsSpan(2));
		bool flag = num == 43;
		if (num != 42 && num != 43)
		{
			throw new TerraException(Messages.E101(fs.Name));
		}
		long num2;
		if (flag)
		{
			fs.Read(array, 8, 8);
			num2 = (long)U64(array.AsSpan(8));
		}
		else
		{
			num2 = U32(array.AsSpan(4));
		}
		if (num2 <= 0 || num2 >= length)
		{
			throw new TerraException(Messages.E102(num2 + 2, length, fs.Name));
		}
		fs.Seek(num2, SeekOrigin.Begin);
		long num3;
		if (flag)
		{
			byte[] array2 = new byte[8];
			fs.ReadExactly(array2);
			num3 = (long)U64(array2);
		}
		else
		{
			byte[] array3 = new byte[2];
			fs.ReadExactly(array3);
			num3 = U16(array3);
		}
		int num4 = (flag ? 20 : 12);
		if (num3 < 0 || num3 > (length - num2) / num4)
		{
			throw new TerraException(Messages.E102(num2 + 2 + num3 * num4, length, fs.Name));
		}
		byte[] array4 = new byte[num3 * num4];
		if (fs.Read(array4, 0, array4.Length) < array4.Length)
		{
			throw new TerraException(Messages.E102(num2 + num3 * num4, length, fs.Name));
		}
		Dictionary<int, (int type, long count, byte[] data)> tags = new Dictionary<int, (int, long, byte[])>();
		for (int i = 0; i < num3; i++)
		{
			Span<byte> span = array4.AsSpan(i * num4, num4);
			int num5 = U16(span);
			ref Span<byte> reference = ref span;
			int num6 = U16(reference.Slice(2, reference.Length - 2));
			long num7;
			if (!flag)
			{
				reference = ref span;
				num7 = U32(reference.Slice(4, reference.Length - 4));
			}
			else
			{
				reference = ref span;
				num7 = (long)U64(reference.Slice(4, reference.Length - 4));
			}
			long num8 = num7;
			int num9 = TypeSize(num6);
			if (num9 == 0)
			{
				continue;
			}
			if (num8 < 0 || num8 > length)
			{
				throw new TerraException(Messages.E102(num8, length, fs.Name + System.FormattableString.Invariant($": tag {num5} claims {num8:N0} values")));
			}
			long num10 = num9 * num8;
			int num11 = (flag ? 8 : 4);
			byte[] array5;
			if (num10 <= num11)
			{
				array5 = span.Slice(flag ? 12 : 8, (int)num10).ToArray();
			}
			else
			{
				long num12;
				if (!flag)
				{
					reference = ref span;
					num12 = U32(reference.Slice(8, reference.Length - 8));
				}
				else
				{
					reference = ref span;
					num12 = (long)U64(reference.Slice(12, reference.Length - 12));
				}
				long num13 = num12;
				if (num13 < 0 || num13 + num10 > length)
				{
					throw new TerraException(Messages.E102(num13 + num10, length, fs.Name));
				}
				array5 = new byte[num10];
				long position = fs.Position;
				fs.Seek(num13, SeekOrigin.Begin);
				fs.ReadExactly(array5);
				fs.Seek(position, SeekOrigin.Begin);
			}
			tags[num5] = (num6, num8, array5);
		}
		int num14 = (int)Scalar(256, 0L);
		int num15 = (int)Scalar(257, 0L);
		int num16 = (int)Scalar(258, 8L);
		int num17 = (int)Scalar(259, 1L);
		int num18 = (int)Scalar(277, 1L);
		int num19 = (int)Scalar(339, 1L);
		int num20 = (int)Scalar(317, 1L);
		int num21 = (int)Scalar(284, 1L);
		bool flag2 = tags.ContainsKey(324);
		if (num14 <= 0 || num15 <= 0)
		{
			throw new TerraException(Messages.E101(fs.Name));
		}
		if ((long)num14 * (long)num15 > 4000000000u)
		{
			throw new TerraException(Messages.E110(System.FormattableString.Invariant($"raster of {(long)num14 * (long)num15:N0} nodes is larger than supported"), fs.Name));
		}
		if (num18 < 1 || num18 > 256)
		{
			throw new TerraException(Messages.E110($"{num18} samples per pixel", fs.Name));
		}
		if (!TiffCodecs.IsSupportedCompression(num17))
		{
			throw new TerraException(Messages.E110($"compression {num17}", fs.Name));
		}
		if (num20 != 1 && num20 != 2 && num20 != 3)
		{
			throw new TerraException(Messages.E110($"predictor {num20}", fs.Name));
		}
		if (num21 != 1 && num21 != 2)
		{
			throw new TerraException(Messages.E110($"planar configuration {num21}", fs.Name));
		}
		bool flag3 = (uint)(num17 - 6) <= 1u;
		if (flag3 && (num16 < 2 || num16 > 16))
		{
			throw new TerraException(Messages.E110($"JPEG compression of {num16}-bit samples", fs.Name));
		}
		bool flag4 = num19 == 3 && (num16 == 16 || num16 == 32 || num16 == 64);
		flag3 = num19 == 1 || num19 == 2;
		bool flag5;
		bool flag6;
		if (flag3)
		{
			flag5 = num16 == 8 || num16 == 16 || num16 == 32;
			if (!flag5)
			{
				flag6 = (uint)(num17 - 6) <= 1u;
				flag5 = flag6 && num16 >= 2 && num16 <= 16;
			}
			flag3 = flag5;
		}
		bool flag7 = flag3;
		if ((!allowRgb || num18 == 1) && !flag4 && !flag7)
		{
			throw new TerraException(Messages.E110($"sample format {num19}/{num16} bits", fs.Name));
		}
		if (!allowRgb || num18 == 1)
		{
			if (num20 == 2 && !flag7)
			{
				throw new TerraException(Messages.E110("horizontal predictor on floating point samples", fs.Name));
			}
			if (num20 == 3 && !flag4)
			{
				throw new TerraException(Messages.E110("floating point predictor on integer samples", fs.Name));
			}
		}
		long num22 = Scalar(278, num15);
		int num23 = (int)((num22 <= 0 || num22 > num15) ? num15 : num22);
		int num24 = (int)Scalar(322, 0L);
		int num25 = (int)Scalar(323, 0L);
		long[] array6 = LongArray(flag2 ? 324 : 273);
		long[] array7 = LongArray(flag2 ? 325 : 279);
		int num26 = (flag2 ? ((num14 + num24 - 1) / Math.Max(num24, 1) * ((num15 + num25 - 1) / Math.Max(num25, 1))) : ((num15 + num23 - 1) / Math.Max(num23, 1)));
		if (num21 == 2)
		{
			num26 *= num18;
		}
		if ((num17 != 6 || array6.Length != 0 || !tags.ContainsKey(513)) && (array6.Length != num26 || array7.Length != num26))
		{
			throw new TerraException(Messages.E102(0L, length, fs.Name + ": bad strip/tile table"));
		}
		long num27 = 0L;
		for (int j = 0; j < array6.Length; j++)
		{
			num27 = Math.Max(num27, array6[j] + array7[j]);
		}
		int num28 = ((num21 == 2) ? 1 : num18);
		int num29 = ((num21 == 2) ? (num26 / num18) : num26);
		if (num17 == 1)
		{
			for (int l = 0; l < array6.Length; l++)
			{
				long num30 = (flag2 ? ((long)num24 * (long)num25 * (num16 / 8) * num28) : (Math.Min(num23, num15 - (long)(l % num29) * (long)num23) * num14 * (num16 / 8) * num28));
				if (array7[l] < num30)
				{
					throw new TerraException(Messages.E102(num30, array7[l], fs.Name + $": chunk {l} is shorter than its pixels"));
				}
			}
		}
		if (num27 > length)
		{
			throw new TerraException(Messages.E102(num27, length, fs.Name));
		}
		double[] array8 = Doubles(33550);
		double[] array9 = Doubles(33922);
		long[] array10 = LongArray(34735);
		int value = 0;
		int num31 = 0;
		int num32 = 0;
		if (array10.Length >= 4)
		{
			long num33 = array10[3];
			for (int m = 0; m < num33 && 4 + 4 * m + 3 < array10.Length; m++)
			{
				long num34 = array10[4 + 4 * m];
				long num35 = array10[5 + 4 * m];
				long num36 = array10[7 + 4 * m];
				if (num35 == 0L)
				{
					switch (num34)
					{
					case 1025L:
						value = (int)num36;
						break;
					case 3072L:
						num31 = (int)num36;
						break;
					case 4096L:
						num32 = (int)num36;
						break;
					}
				}
			}
		}
		(int, long, byte[]) value2;
		string text = (tags.TryGetValue(34737, out value2) ? Encoding.ASCII.GetString(value2.Item3).TrimEnd('\0') : "");
		double[] array11 = Doubles(34736);
		GeoKeyDirectory geoKeys = GeoKeyDirectory.Parse(array10, array11, text);
		string text2 = "";
		string text3 = "";
		Match match = Regex.Match(text, "EPSG\\s*:\\s*(\\d{4,5})", RegexOptions.CultureInvariant);
		if (num31 > 0 && num31 != 32767)
		{
			text2 = "EPSG:" + num31;
			text3 = "ProjectedCSTypeGeoKey";
		}
		else if (match.Success)
		{
			text2 = "EPSG:" + match.Groups[1].Value;
			text3 = "GeoTIFF citation '" + match.Value + "' (the numeric projected-CS key is user-defined, 32767)";
			if (GeoKeyCrs.IsUserDefinedProjected(geoKeys))
			{
				// the citation names a registry system AND the file stores the projection parameters: the two must say the same thing
				CrsIdentification stored = GeoKeyCrs.Identify(geoKeys, text, out string storedWhy);
				if (stored == null)
				{
					text3 += "; the stored projection parameters could not be checked (" + storedWhy + ")";
				}
				else if (GeoKeyCrs.StoredDefinitionIs(geoKeys, text2, text))
				{
					text3 += "; confirmed by the stored projection parameters";
				}
				else
				{
					throw new TerraException(Messages.E201(fs.Name + ": the citation says " + text2 + " but the stored projection parameters define another coordinate system (" + stored.Basis + ")"));
				}
			}
		}
		else if (GeoKeyCrs.IsUserDefinedProjected(geoKeys))
		{
			CrsIdentification stored = GeoKeyCrs.Identify(geoKeys, text, out string storedWhy);
			if (stored == null)
			{
				throw new TerraException(Messages.E201(fs.Name + ": the coordinate system is given as user-defined GeoKeys that this program cannot build (" + storedWhy + ")"));
			}
			text2 = stored.Crs;
			text3 = "derived from the stored projection parameters (" + stored.Basis + ")";
		}
		float? num43 = null;
		if (tags.TryGetValue(42113, out (int, long, byte[]) value3) && float.TryParse(Encoding.ASCII.GetString(value3.Item3).TrimEnd('\0').Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
		{
			num43 = result;
		}
		double[] array12 = null;
		if (array8.Length < 2 || array9.Length < 6)
		{
			double[] array13 = Doubles(34264);
			if (array13 != null && array13.Length == 16)
			{
				if (array13[1] != 0.0 || array13[4] != 0.0 || array13[0] <= 0.0 || array13[5] >= 0.0)
				{
					array12 = new double[6]
					{
						array13[0],
						array13[1],
						array13[3],
						array13[4],
						array13[5],
						array13[7]
					};
					array8 = new double[3] { 1.0, 1.0, 0.0 };
					array9 = new double[6];
				}
				else
				{
					array8 = new double[3]
					{
						array13[0],
						-array13[5],
						0.0
					};
					array9 = new double[6]
					{
						0.0,
						0.0,
						0.0,
						array13[3],
						array13[7],
						0.0
					};
				}
			}
		}
		if (array12 == null && array8.Length >= 2 && array9.Length >= 6 && Compat.IsFinite(array8[0]) && Compat.IsFinite(array8[1]) && array8[0] != 0.0 && array8[1] != 0.0 && (array8[0] < 0.0 || array8[1] < 0.0) && array9.Take(6).All((double t) => Compat.IsFinite(t)))
		{
			double num44 = array8[0];
			double num45 = -array8[1];
			array12 = new double[6]
			{
				num44,
				0.0,
				array9[3] - num44 * array9[0],
				0.0,
				num45,
				array9[4] - num45 * array9[1]
			};
			array8 = new double[3] { 1.0, 1.0, 0.0 };
			array9 = new double[6];
		}
		bool flag10 = array8.Length >= 2 && array9.Length >= 6;
		if (flag10)
		{
			if (!Compat.IsFinite(array8[0]) || !Compat.IsFinite(array8[1]) || !(array8[0] > 0.0) || !(array8[1] > 0.0) || array9.Take(6).Any((double t) => !Compat.IsFinite(t)))
			{
				throw new TerraException(Messages.E201(fs.Name + ": pixel scale or tiepoint is zero, negative or not a number"));
			}
			if (Math.Abs(array8[0] - array8[1]) > 1E-12 * array8[0])
			{
				throw new TerraException(Messages.E110($"non-square pixels ({array8[0]} x {array8[1]} m)", fs.Name));
			}
		}
		List<string> list = new List<string>();
		if (tags.TryGetValue(42112, out (int, long, byte[]) value4))
		{
			foreach (Match item in Regex.Matches(Encoding.ASCII.GetString(value4.Item3).TrimEnd('\0'), "<Item name=\"DESCRIPTION\" sample=\"(\\d+)\"[^>]*>([^<]*)</Item>", RegexOptions.CultureInvariant))
			{
				if (int.TryParse(item.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var result2) && result2 >= 0 && result2 < num18)
				{
					while (list.Count <= result2)
					{
						list.Add("");
					}
					list[result2] = WebUtility.HtmlDecode(item.Groups[2].Value);
				}
			}
		}
		double num46 = 1.0;
		double num47 = 0.0;
		double[] array14 = new double[Math.Max(1, num18) * 2];
		for (int num48 = 0; num48 < array14.Length; num48 += 2)
		{
			array14[num48] = 1.0;
			array14[num48 + 1] = 0.0;
		}
		if (tags.TryGetValue(42112, out (int, long, byte[]) value5))
		{
			string input = Encoding.ASCII.GetString(value5.Item3).TrimEnd('\0');
			Dictionary<int, double[]> dictionary2 = new Dictionary<int, double[]>();
			double num49 = 1.0;
			double num50 = 0.0;
			foreach (Match item2 in Regex.Matches(input, "<Item name=\"(SCALE|OFFSET)\"([^>]*)>([^<]+)</Item>", RegexOptions.CultureInvariant))
			{
				if (!double.TryParse(item2.Groups[3].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result3) || !Compat.IsFinite(result3))
				{
					continue;
				}
				bool flag11 = item2.Groups[1].Value == "SCALE";
				Match match4 = Regex.Match(item2.Groups[2].Value, "sample=\"(\\d+)\"", RegexOptions.CultureInvariant);
				int result4;
				if (!match4.Success)
				{
					if (flag11)
					{
						num49 = result3;
					}
					else
					{
						num50 = result3;
					}
				}
				else if (int.TryParse(match4.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out result4) && result4 < array14.Length / 2)
				{
					if (!dictionary2.TryGetValue(result4, out var value6))
					{
						int key = result4;
						double[] obj = new double[2]
						{
							double.NaN,
							double.NaN
						};
						value6 = obj;
						dictionary2[key] = obj;
					}
					value6[(!flag11) ? 1u : 0u] = result3;
				}
			}
			for (int num51 = 0; num51 < array14.Length / 2; num51++)
			{
				array14[2 * num51] = ((dictionary2.TryGetValue(num51, out var value7) && !double.IsNaN(value7[0])) ? value7[0] : num49);
				array14[2 * num51 + 1] = ((dictionary2.TryGetValue(num51, out value7) && !double.IsNaN(value7[1])) ? value7[1] : num50);
			}
			num46 = array14[0];
			num47 = array14[1];
		}
		int width = num14;
		int height = num15;
		int bits = num16;
		int sampleFormat = num19;
		int compression = num17;
		int predictor = num20;
		int samplesPerPixel = num18;
		flag3 = flag2;
		int rowsPerStrip = num23;
		int tileWidth = num24;
		int tileHeight = num25;
		double scaleX = (flag10 ? array8[0] : 0.0);
		double scaleY = (flag10 ? array8[1] : 0.0);
		double tieI = (flag10 ? array9[0] : 0.0);
		double tieJ = (flag10 ? array9[1] : 0.0);
		double tieX = (flag10 ? array9[3] : 0.0);
		double tieY = (flag10 ? array9[4] : 0.0);
		RasterType rasterType = (RasterType)Compat.Clamp(value, 0, 2);
		int projectedCs = num31;
		int verticalCs = num32;
		string geoAscii = text;
		float? noData = num43;
		flag5 = flag10;
		long fileLength = length;
		long maxByteExtent = num27;
		double scale = num46;
		double offset = num47;
		string crsCode = text2;
		string crsBasis = text3;
		long[] array15 = LongArray(50674);
		int lercExtra = (int)((array15 != null && array15.Length > 1) ? array15[1] : 0);
		int planar = num21;
		IReadOnlyList<string> bandNames = list;
		double[] affine = array12;
		flag6 = (uint)(num17 - 6) <= 1u;
		return (new RasterHeader(width, height, bits, sampleFormat, compression, predictor, samplesPerPixel, flag3, rowsPerStrip, tileWidth, tileHeight, scaleX, scaleY, tieI, tieJ, tieX, tieY, rasterType, projectedCs, verticalCs, geoAscii, noData, flag5, fileLength, maxByteExtent, scale, offset, crsCode, crsBasis, lercExtra, planar, bandNames, affine, flag6 ? JpegTiffInfo.From(tags.ToDictionary<KeyValuePair<int, (int, long, byte[])>, int, (int, long, byte[])>((KeyValuePair<int, (int type, long count, byte[] data)> k) => k.Key, (KeyValuePair<int, (int type, long count, byte[] data)> k) => (type: k.Value.type, count: k.Value.count, data: k.Value.data)), le, Scalar(262, 1L)) : null, array14), le, array6, array7);
		long[] LongArray(int tag)
		{
			if (!tags.TryGetValue(tag, out (int, long, byte[]) value9))
			{
				return Array.Empty<long>();
			}
			long[] array17 = new long[value9.Item2];
			int num53 = TypeSize(value9.Item1);
			for (int num54 = 0; num54 < value9.Item2; num54++)
			{
				Span<byte> span2 = value9.Item3.AsSpan(num54 * num53, num53);
				long[] array18 = array17;
				int num55 = num54;
				array18[num55] = value9.Item1 switch
				{
					3 => U16(span2), 
					4 => U32(span2), 
					16 => (long)U64(span2), 
					1 => span2[0], 
					_ => 0L, 
				};
			}
			return array17;
		}
		double[] Doubles(int tag)
		{
			if (!tags.TryGetValue(tag, out (int, long, byte[]) value8) || value8.Item1 != 12)
			{
				return Array.Empty<double>();
			}
			double[] array16 = new double[value8.Item2];
			for (int num52 = 0; num52 < value8.Item2; num52++)
			{
				array16[num52] = F64(value8.Item3.AsSpan(num52 * 8, 8));
			}
			return array16;
		}
		double F64(ReadOnlySpan<byte> b)
		{
			return BitConverter.Int64BitsToDouble((long)U64(b));
		}
		long Scalar(int tag, long dflt)
		{
			if (!tags.TryGetValue(tag, out (int, long, byte[]) value10) || value10.Item2 < 1)
			{
				return dflt;
			}
			return value10.Item1 switch
			{
				3 => U16(value10.Item3), 
				4 => U32(value10.Item3), 
				16 => (long)U64(value10.Item3), 
				1 => value10.Item3[0], 
				8 => (short)U16(value10.Item3), 
				9 => (int)U32(value10.Item3), 
				_ => dflt, 
			};
		}
		ushort U16(ReadOnlySpan<byte> b)
		{
			if (!le)
			{
				return BinaryPrimitives.ReadUInt16BigEndian(b);
			}
			return BinaryPrimitives.ReadUInt16LittleEndian(b);
		}
		uint U32(ReadOnlySpan<byte> b)
		{
			if (!le)
			{
				return BinaryPrimitives.ReadUInt32BigEndian(b);
			}
			return BinaryPrimitives.ReadUInt32LittleEndian(b);
		}
		ulong U64(ReadOnlySpan<byte> b)
		{
			if (!le)
			{
				return BinaryPrimitives.ReadUInt64BigEndian(b);
			}
			return BinaryPrimitives.ReadUInt64LittleEndian(b);
		}
	}

	private float Map(float raw)
	{
		if (float.IsNaN(raw) && Header.Compression == 34887)
		{
			return Info.NoData;
		}
		double? lercIntSentinel = _lercIntSentinel;
		if (lercIntSentinel.HasValue)
		{
			double valueOrDefault = lercIntSentinel.GetValueOrDefault();
			if (raw == (float)valueOrDefault)
			{
				return Info.NoData;
			}
		}
		float? rawNoData = _rawNoData;
		if (rawNoData.HasValue)
		{
			float valueOrDefault2 = rawNoData.GetValueOrDefault();
			if (float.IsNaN(valueOrDefault2) ? float.IsNaN(raw) : (raw == valueOrDefault2))
			{
				return Info.NoData;
			}
		}
		_ = Header;
		if (_scale != 1.0 || _offset != 0.0)
		{
			return (float)((double)raw * _scale + _offset);
		}
		return raw;
	}

	private float DecodeRaw(ReadOnlySpan<byte> s)
	{
		RasterHeader header = Header;
		if (header.SampleFormat == 3)
		{
			if (header.Bits == 32)
			{
				return Compat.Int32BitsToSingle(_le ? BinaryPrimitives.ReadInt32LittleEndian(s) : BinaryPrimitives.ReadInt32BigEndian(s));
			}
			if (header.Bits == 64)
			{
				return (float)BitConverter.Int64BitsToDouble(_le ? BinaryPrimitives.ReadInt64LittleEndian(s) : BinaryPrimitives.ReadInt64BigEndian(s));
			}
			return _le ? Compat.ReadHalfLittleEndian(s) : Compat.ReadHalfBigEndian(s);
		}
		bool flag = header.SampleFormat == 2;
		switch ((header.Bits <= 8) ? 8 : ((header.Bits <= 16) ? 16 : 32))
		{
		case 8:
			if (!flag)
			{
				return (int)s[0];
			}
			return (sbyte)s[0];
		case 16:
			if (!flag)
			{
				return (int)(_le ? BinaryPrimitives.ReadUInt16LittleEndian(s) : BinaryPrimitives.ReadUInt16BigEndian(s));
			}
			return _le ? BinaryPrimitives.ReadInt16LittleEndian(s) : BinaryPrimitives.ReadInt16BigEndian(s);
		default:
			if (!flag)
			{
				return _le ? BinaryPrimitives.ReadUInt32LittleEndian(s) : BinaryPrimitives.ReadUInt32BigEndian(s);
			}
			return _le ? BinaryPrimitives.ReadInt32LittleEndian(s) : BinaryPrimitives.ReadInt32BigEndian(s);
		}
	}

	private void DecodeRun(ReadOnlySpan<byte> bytes, int count, Span<float> dst)
	{
		int num = (Header.Bits + 7) / 8;
		int num2 = num * _pix;
		int num3 = _sel * num;
		for (int i = 0; i < count; i++)
		{
			dst[i] = Map(DecodeRaw(bytes.Slice(i * num2 + num3, num)));
		}
	}

	private void ReadChunk(int index, int chunkW, int rowsInChunk, int rowA, int rowB, int colA, int colB, Span<float> dest, int destStride, int destRow0, int destCol0)
	{
		RasterHeader header = Header;
		int num = (header.Bits + 7) / 8 * _pix;
		int num2 = chunkW * num;
		int num3 = colB - colA;
		long num4 = _offsets[index];
		long num5 = _counts[index];
		Interlocked.Increment(ref ChunksRead);
		try
		{
			if (header.Compression == 1)
			{
				if (header.Predictor == 1)
				{
					byte[] array = new byte[num3 * num];
					for (int i = rowA; i < rowB; i++)
					{
						Bytes.ReadAt(num4 + (long)i * (long)num2 + (long)colA * (long)num, array);
						DecodeRun(array, num3, dest.Slice((destRow0 + i - rowA) * destStride + destCol0, num3));
					}
					return;
				}
				if (num4 + (long)rowB * (long)num2 > Bytes.Length)
				{
					throw new TerraException(Messages.E102(num4 + (long)rowB * (long)num2, Bytes.Length, _path + $": chunk {index} lies outside the file"));
				}
				byte[] array2 = new byte[(long)(rowB - rowA) * (long)num2];
				Bytes.ReadAt(num4 + (long)rowA * (long)num2, array2);
				Undo(array2, rowB - rowA, chunkW);
				for (int j = rowA; j < rowB; j++)
				{
					DecodeRun(array2.AsSpan((j - rowA) * num2 + colA * num), num3, dest.Slice((destRow0 + j - rowA) * destStride + destCol0, num3));
				}
				return;
			}
			if (num5 < 0 || num4 < 0 || num4 + num5 > Bytes.Length)
			{
				throw new TerraException(Messages.E102(num4 + num5, Bytes.Length, _path + $": chunk {index} lies outside the file"));
			}
			long num6 = (long)rowsInChunk * (long)num2;
			if (num6 > 1073741824)
			{
				throw new TerraException(Messages.E110(System.FormattableString.Invariant($"a strip or tile of {num6:N0} bytes (the largest compressed chunk read is {1024:N0} MiB)"), _path));
			}
			bool flag;
			switch (header.Compression)
			{
			case 5:
			case 7:
			case 8:
			case 32773:
			case 32946:
			case 34887:
			case 50000:
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag && num6 > InflateBudget.PartLimit(num5))
			{
				// QC10-05: a compressed chunk may not claim more than a bounded multiple of its own size (the allocation below is made at the claimed size)
				throw new TerraException(Messages.E102(num5, num5, _path + ": chunk " + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + InflateBudget.PartRefusal(num6, num5, "it")));
			}
			if (header.Compression == 34887 && (long)rowsInChunk * chunkW * _pix * 8L > InflateBudget.PartLimit(num5))
			{
				// LERC is decoded to doubles (8 bytes per sample whatever the sample type)
				throw new TerraException(Messages.E102(num5, num5, _path + ": chunk " + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + InflateBudget.PartRefusal((long)rowsInChunk * chunkW * _pix * 8L, num5, "its LERC data")));
			}
			int num7 = rowB * num2;
			int num8 = rowsInChunk * num2;
			int num9 = rowB;
			if (!_cache.TryGet(_cacheOwner, index, rowB, out byte[] data))
			{
				if (_cache.ShouldDecodeWhole(num8))
				{
					num7 = num8;
					rowB = rowsInChunk;
				}
				byte[] array3 = new byte[num5];
				Bytes.ReadAt(num4, array3);
				byte[] blob = null;
				if (header.Compression == 50000)
				{
					long num10 = ZstdDecoder.ContentSize(array3);
					if (num10 >= 0 && num10 < num7)
					{
						throw new TerraException(Messages.E102(num7, num10, _path + System.FormattableString.Invariant($": chunk {index}: the zstd frame states {num10:N0} bytes, the chunk needs {num7:N0}")));
					}
					if (num10 > InflateBudget.PartLimit(num5))
					{
						throw new TerraException(Messages.E102(num5, num5, _path + ": chunk " + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + InflateBudget.PartRefusal(num10, num5, "its zstd frame")));
					}
				}
				else if (header.Compression == 34887)
				{
					blob = LercBlob(array3, rowsInChunk, chunkW, num6);
				}
				data = new byte[num8];
				int num11;
				switch (header.Compression)
				{
				case 8:
				case 32946:
					num11 = TiffCodecs.DeflateDecode(array3, data, num7);
					break;
				case 5:
					num11 = TiffCodecs.LzwDecode(array3, data, num7, _path);
					break;
				case 32773:
					num11 = TiffCodecs.PackBitsDecode(array3, data, num7, _path);
					break;
				case 50000:
					num11 = ZstdDecoder.Decode(array3, data);
					break;
				case 34887:
					num11 = LercChunk(blob, data, rowsInChunk, chunkW);
					break;
				case 7:
					num11 = JpegChunk(array3, data, rowsInChunk, chunkW);
					break;
				default:
					throw new TerraException(Messages.E110($"compression {header.Compression}", _path));
				}
				int num12 = num11;
				if (num12 < num7)
				{
					throw new TerraException(Messages.E102(num7, num12, _path + $": chunk {index} decompresses to fewer bytes than its pixels"));
				}
				int compression = header.Compression;
				if ((compression != 7 && compression != 34887) || 1 == 0)
				{
					Undo(data, rowB, chunkW);
				}
				_cache.Put(_cacheOwner, index, data, rowB);
			}
			for (int k = rowA; k < num9; k++)
			{
				DecodeRun(data.AsSpan(k * num2 + colA * num), num3, dest.Slice((destRow0 + k - rowA) * destStride + destCol0, num3));
			}
		}
		catch (EndOfStreamException ex)
		{
			throw new TerraException(Messages.E102(num4 + num5, Bytes.Length, _path + ": " + ex.Message));
		}
		catch (InvalidDataException ex2)
		{
			throw new TerraException(Messages.E102(num5, 0L, _path + $": chunk {index} cannot be decompressed ({ex2.Message})"));
		}
		catch (NotSupportedException ex3)
		{
			throw new TerraException(Messages.E110(ex3.Message, _path));
		}
	}

	private byte[] LercBlob(byte[] comp, int rows, int chunkW, long fullL)
	{
		byte[] comp2 = comp;
		RasterHeader header = Header;
		byte[] array = comp2;
		long maxBytes = Math.Min(2147483591L, (long)rows * (long)chunkW * _pix * 10 + 65536);
		if (header.LercExtra == 1)
		{
			array = LercDecoder.Unwrap((byte[] t) => TiffCodecs.DeflateDecode(comp2, t, t.Length), (long)comp2.Length * 8L, maxBytes);
		}
		else if (header.LercExtra == 2)
		{
			array = LercDecoder.ReadHeaderAfterZstd(comp2, maxBytes);
		}
		LercDecoder.Header header2 = LercDecoder.ReadHeader(array);
		if (header2.Rows != rows || header2.Cols != chunkW)
		{
			throw new InvalidDataException($"LERC blob is {header2.Cols} x {header2.Rows}, the chunk {chunkW} x {rows}");
		}
		if (header2.Depth > _pix)
		{
			throw new InvalidDataException($"LERC blob holds {header2.Depth} values per pixel, the TIFF {_pix}");
		}
		return array;
	}

	private int LercChunk(byte[] blob, byte[] buf, int rows, int chunkW)
	{
		RasterHeader header = Header;
		LercDecoder.Header h;
		double[] array = LercDecoder.Decode(blob, out h, rows, chunkW, _pix);
		if (h.Rows != rows || h.Cols != chunkW)
		{
			throw new InvalidDataException($"LERC blob is {h.Cols} x {h.Rows}, the chunk {chunkW} x {rows}");
		}
		if (array.Length != (long)rows * (long)chunkW * _pix)
		{
			throw new InvalidDataException($"LERC blob holds {array.Length / ((long)rows * (long)chunkW)} values per pixel, the TIFF {_pix}");
		}
		int num = (header.Bits + 7) / 8;
		float? rawNoData = _rawNoData;
		double num2;
		if (rawNoData.HasValue)
		{
			float valueOrDefault = rawNoData.GetValueOrDefault();
			if (Compat.IsFinite(valueOrDefault))
			{
				num2 = valueOrDefault;
				goto IL_013e;
			}
		}
		num2 = _lercIntSentinel.GetValueOrDefault();
		goto IL_013e;
		IL_013e:
		double num3 = num2;
		for (int i = 0; i < array.Length; i++)
		{
			double num4 = ((!double.IsNaN(array[i])) ? array[i] : ((header.SampleFormat == 3) ? double.NaN : num3));
			int num5 = i * num;
			Span<byte> destination = buf.AsSpan(num5);
			if (header.SampleFormat == 3)
			{
				if (header.Bits == 32)
				{
					int value = Compat.SingleToInt32Bits((float)num4);
					if (_le)
					{
						BinaryPrimitives.WriteInt32LittleEndian(destination, value);
					}
					else
					{
						BinaryPrimitives.WriteInt32BigEndian(destination, value);
					}
					continue;
				}
				if (header.Bits == 64)
				{
					long value2 = BitConverter.DoubleToInt64Bits(num4);
					if (_le)
					{
						BinaryPrimitives.WriteInt64LittleEndian(destination, value2);
					}
					else
					{
						BinaryPrimitives.WriteInt64BigEndian(destination, value2);
					}
					continue;
				}
				throw new InvalidDataException("LERC into 16-bit floats");
			}
			long num6 = (long)Math.Round(num4);
			switch (num)
			{
			case 1:
				buf[num5] = (byte)num6;
				break;
			case 2:
				if (_le)
				{
					BinaryPrimitives.WriteInt16LittleEndian(destination, (short)num6);
				}
				else
				{
					BinaryPrimitives.WriteInt16BigEndian(destination, (short)num6);
				}
				break;
			default:
				if (_le)
				{
					BinaryPrimitives.WriteInt32LittleEndian(destination, (int)num6);
				}
				else
				{
					BinaryPrimitives.WriteInt32BigEndian(destination, (int)num6);
				}
				break;
			}
		}
		return array.Length * num;
	}

	private int JpegChunk(byte[] comp, byte[] buf, int rows, int chunkW)
	{
		ElevationJpeg.Result result = ElevationJpeg.Decode(comp, Header.Jpeg?.Tables, null, null, new ElevationJpeg.Expect(chunkW, rows, _pix, Header.Bits));
		if (result.Width != chunkW || result.Height != rows)
		{
			throw new InvalidDataException($"JPEG is {result.Width} x {result.Height}, the chunk {chunkW} x {rows}");
		}
		if (result.Components != _pix)
		{
			throw new InvalidDataException($"the JPEG has {result.Components} components, the TIFF {_pix} samples per pixel");
		}
		WriteSamples(result.Samples, buf);
		return result.Samples.Length * ((Header.Bits + 7) / 8);
	}

	private void WriteSamples(ushort[] samples, byte[] buf)
	{
		int num = (Header.Bits + 7) / 8;
		for (int i = 0; i < samples.Length; i++)
		{
			if (num == 1)
			{
				buf[i] = (byte)samples[i];
			}
			else if (_le)
			{
				BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(2 * i), samples[i]);
			}
			else
			{
				BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(2 * i), samples[i]);
			}
		}
	}

	private void ReadOldJpeg(GridWindow win, GridWindow w, Span<float> dest)
	{
		if (_oldJpeg == null)
		{
			JpegTiffInfo jpegTiffInfo = Header.Jpeg ?? throw new InvalidDataException("no JPEG tags");
			byte[] array = new byte[Bytes.Length];
			Bytes.ReadAt(0L, array);
			if (jpegTiffInfo.InterchangeOffset <= 0 || jpegTiffInfo.InterchangeOffset + jpegTiffInfo.InterchangeLength > array.Length)
			{
				throw new InvalidDataException("JPEGInterchangeFormat points outside the file");
			}
			byte[] array2 = new byte[(jpegTiffInfo.InterchangeLength > 0) ? jpegTiffInfo.InterchangeLength : (array.Length - jpegTiffInfo.InterchangeOffset)];
			Array.Copy(array, jpegTiffInfo.InterchangeOffset, array2, 0L, array2.Length);
			ElevationJpeg.Result result = ElevationJpeg.Decode(array2, null, jpegTiffInfo, array, new ElevationJpeg.Expect(Header.Width, Header.Height, _pix, Header.Bits));
			if (result.Width != Header.Width || result.Height != Header.Height)
			{
				throw new InvalidDataException($"JPEG is {result.Width} x {result.Height}, the image {Header.Width} x {Header.Height}");
			}
			int components = result.Components;
			if (components != _pix)
			{
				throw new InvalidDataException($"the JPEG has {components} components, the TIFF {_pix} samples per pixel");
			}
			float[] array3 = new float[result.Width * result.Height];
			byte[] array4 = new byte[(Header.Bits + 7) / 8];
			int num = array4.Length;
			for (int i = 0; i < array3.Length; i++)
			{
				ushort num2 = result.Samples[i * components + ((components > 1) ? _sel : 0)];
				if (num == 1)
				{
					array4[0] = (byte)num2;
				}
				else if (_le)
				{
					BinaryPrimitives.WriteUInt16LittleEndian(array4, num2);
				}
				else
				{
					BinaryPrimitives.WriteUInt16BigEndian(array4, num2);
				}
				array3[i] = Map(DecodeRaw(array4));
			}
			_oldJpeg = array3;
		}
		for (int j = win.Row0; j < win.Row1; j++)
		{
			for (int k = win.Col0; k < win.Col1; k++)
			{
				dest[(j - w.Row0) * w.Cols + (k - w.Col0)] = _oldJpeg[j * Header.Width + k];
			}
		}
	}

	private void Undo(byte[] data, int rows, int chunkW)
	{
		int bytesPerSample = (Header.Bits + 7) / 8;
		if (Header.Predictor == 2)
		{
			TiffCodecs.UndoHorizontal(data, rows, chunkW, bytesPerSample, _le, _pix);
		}
		else if (Header.Predictor == 3)
		{
			TiffCodecs.UndoFloatingPoint(data, rows, chunkW, bytesPerSample, _le, _pix);
		}
	}

	public void Read(GridWindow w, Span<float> dest)
	{
		ReadRaw(w, dest);
		if (dest.Length >= w.Count)
		{
			ElevationSanity.Clean(dest.Slice(0, (int)w.Count), Info.NoData);
		}
	}

	private void ReadRaw(GridWindow w, Span<float> dest)
	{
		try
		{
			if (dest.Length < w.Count)
			{
				throw new ArgumentException("destination too small");
			}
			dest.Slice(0, (int)w.Count).Fill(Info.NoData);
			GridWindow win = w.Intersect(Info.Full);
			if (win.IsEmpty)
			{
				return;
			}
			if (Header.Compression == 6)
			{
				try
				{
					ReadOldJpeg(win, w, dest);
					return;
				}
				catch (Exception ex) when (((ex is InvalidDataException || ex is NotSupportedException || ex is IndexOutOfRangeException) ? 1 : 0) != 0)
				{
					throw new TerraException(Messages.E110("JPEG data: " + ex.Message, _path));
				}
			}
			if (!Header.Tiled)
			{
				int rowsPerStrip = Header.RowsPerStrip;
				for (int i = win.Row0 / rowsPerStrip; i <= (win.Row1 - 1) / rowsPerStrip; i++)
				{
					int num = i * rowsPerStrip;
					int num2 = Math.Min(rowsPerStrip, Header.Height - num);
					int num3 = Math.Max(win.Row0, num) - num;
					int rowB = Math.Min(win.Row1, num + num2) - num;
					Cancel.Poll();
					ReadChunk(i + _planeShift, Header.Width, num2, num3, rowB, win.Col0, win.Col1, dest, w.Cols, num + num3 - w.Row0, win.Col0 - w.Col0);
				}
				return;
			}
			int tileWidth = Header.TileWidth;
			int tileHeight = Header.TileHeight;
			int num4 = (Header.Width + tileWidth - 1) / tileWidth;
			for (int j = win.Row0 / tileHeight; j <= (win.Row1 - 1) / tileHeight; j++)
			{
				for (int k = win.Col0 / tileWidth; k <= (win.Col1 - 1) / tileWidth; k++)
				{
					int num5 = Math.Max(win.Row0, j * tileHeight) - j * tileHeight;
					int rowB2 = Math.Min(win.Row1, (j + 1) * tileHeight) - j * tileHeight;
					int num6 = Math.Max(win.Col0, k * tileWidth) - k * tileWidth;
					int colB = Math.Min(win.Col1, (k + 1) * tileWidth) - k * tileWidth;
					Cancel.Poll();
					ReadChunk(j * num4 + k + _planeShift, tileWidth, tileHeight, num5, rowB2, num6, colB, dest, w.Cols, j * tileHeight + num5 - w.Row0, k * tileWidth + num6 - w.Col0);
				}
			}
		}
		catch (Exception ex2) when (!ReaderGuard.IsPassThrough(ex2))
		{
			throw new TerraException(ReaderGuard.Describe("GeoTIFF", _path, ex2));
		}
	}

	public void Dispose()
	{
		_cache.RemoveOwner(_cacheOwner);
		Bytes?.Dispose();
		_fs.Dispose();
	}
}
