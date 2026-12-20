using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Terra.Core;

namespace Terra.IO;

public sealed class SurferGridSource : IRawRaster, IElevationSource, IDisposable
{
	private readonly float[]? _mem;

	private readonly SampleFile? _file;

	private readonly long _dataOffset;

	private readonly int _bytes;

	private const double Blank = 1.70141E+38;

	private readonly double _blank;

	public GridInfo Info { get; }

	public SourceProvenance Provenance { get; }

	public string FormatName { get; }

	public bool CrsAssumed { get; }

	public string CrsBasis { get; }

	public static bool IsSurfer(ReadOnlySpan<byte> h)
	{
		if (h.Length >= 4 && h[0] == 68 && h[1] == 83)
		{
			if ((h[2] != 65 || h[3] != 65 || (h.Length != 4 && h[4] != 10 && h[4] != 13 && h[4] != 32)) && (h[2] != 66 || h[3] != 66))
			{
				if (h[2] == 82)
				{
					return h[3] == 66;
				}
				return false;
			}
			return true;
		}
		return false;
	}

	public SurferGridSource(string path, string? fallbackCrs = null, string? fallbackVertical = null)
	{
		long num = 0L;
		int num2 = 4;
		double blank = 1.70141E+38;
		float[] array = null;
		SampleFile sampleFile = null;
		byte[] array2 = new byte[4];
		using (FileStream fileStream = File.OpenRead(path))
		{
			fileStream.Read(array2, 0, 4);
		}
		string @string = Encoding.ASCII.GetString(array2);
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		try
		{
			string text;
			int num5;
			int num4;
			double num9;
			double num8;
			double num7;
			double num6;
			string[] array6;
			switch (@string)
			{
			case "DSAA":
			{
				text = "DSAA ascii";
				new List<string>();
				using (StreamReader streamReader = new StreamReader(path, Encoding.ASCII, detectEncodingFromByteOrderMarks: false, 65536))
				{
					string text2 = streamReader.ReadLine();
					new StringBuilder();
					List<double> list = new List<double>();
					while (list.Count < 8)
					{
						text2 = streamReader.ReadLine() ?? throw new TerraException(Messages.E102(8L, list.Count, path + ": the DSAA header ends early"));
						array6 = text2.Split(new char[3] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
						foreach (string text3 in array6)
						{
							if (!double.TryParse(text3, NumberStyles.Float, invariantCulture, out var result) || !Compat.IsFinite(result))
							{
								throw new TerraException(Messages.E104("Surfer grid", path + ": the DSAA header value '" + ((text3.Length > 20) ? text3.Substring(0, 20) : text3) + "' is not a number"));
							}
							list.Add(result);
						}
					}
					if (list.Count != 8 || !(list[0] >= 2.0) || !(list[0] <= 100000000.0) || !(list[1] >= 2.0) || !(list[1] <= 100000000.0) || list[0] != Math.Floor(list[0]) || list[1] != Math.Floor(list[1]))
					{
						throw new TerraException(Messages.E101(path + ": the DSAA header is not valid"));
					}
					num5 = (int)list[0];
					num4 = (int)list[1];
					num9 = list[2];
					num8 = list[3];
					num7 = list[4];
					num6 = list[5];
					if ((long)num5 * (long)num4 > 100000000)
					{
						throw new TerraException(Messages.E101(path + ": the DSAA header is not valid"));
					}
					long length = new FileInfo(path).Length;
					if ((long)num5 * (long)num4 > length / 2 + 1)
					{
						throw new TerraException(Messages.E102((long)num5 * (long)num4, length / 2, path + ": the DSAA grid ends early"));
					}
					array = new float[(long)num5 * (long)num4];
					long num16 = 0L;
					while (num16 < array.Length && (text2 = streamReader.ReadLine()) != null)
					{
						array6 = text2.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
						foreach (string text4 in array6)
						{
							if (num16 >= array.Length)
							{
								throw new TerraException(Messages.E101($"{path}: the DSAA grid has more values than {num5} x {num4}"));
							}
							if (!double.TryParse(text4, NumberStyles.Float, invariantCulture, out var result2))
							{
								throw new TerraException(Messages.E104("Surfer grid", path + ": the DSAA grid value '" + ((text4.Length > 20) ? text4.Substring(0, 20) : text4) + "' is not a number"));
							}
							array[num16++] = ((result2 >= 1.69970859E+38 || double.IsNaN(result2)) ? float.NaN : ((float)result2));
						}
					}
					if (num16 != array.Length)
					{
						throw new TerraException(Messages.E102(array.Length, num16, path + ": the DSAA grid ends early"));
					}
				}
				break;
			}
			case "DSBB":
			{
				text = "DSBB binary";
				byte[] array5 = new byte[56];
				using (FileStream fileStream3 = File.OpenRead(path))
				{
					if (fileStream3.Read(array5, 0, 56) < 56)
					{
						throw new TerraException(Messages.E102(56L, fileStream3.Length, path));
					}
				}
				num5 = BinaryPrimitives.ReadInt16LittleEndian(array5.AsSpan(4));
				num4 = BinaryPrimitives.ReadInt16LittleEndian(array5.AsSpan(6));
				num9 = BitConverter.ToDouble(array5, 8);
				num8 = BitConverter.ToDouble(array5, 16);
				num7 = BitConverter.ToDouble(array5, 24);
				num6 = BitConverter.ToDouble(array5, 32);
				num = 56L;
				num2 = 4;
				break;
			}
			case "DSRB":
			{
				text = "DSRB binary (Surfer 7)";
				using (FileStream fileStream2 = File.OpenRead(path))
				{
					byte[] array3 = new byte[8];
					long num3 = 0L;
					bool flag = false;
					num5 = (num4 = 0);
					num9 = (num8 = (num7 = (num6 = 0.0)));
					double num10 = 0.0;
					double num11 = 0.0;
					long num12 = -1L;
					int num14;
					for (; num3 + 8 <= fileStream2.Length; num3 += 8 + num14)
					{
						fileStream2.Seek(num3, SeekOrigin.Begin);
						fileStream2.ReadExactly(array3, 0, 8);
						uint num13 = BinaryPrimitives.ReadUInt32LittleEndian(array3);
						num14 = BinaryPrimitives.ReadInt32LittleEndian(array3.AsSpan(4));
						if (num14 < 0 || num3 + 8 + num14 > fileStream2.Length)
						{
							throw new TerraException(Messages.E102(num3 + 8 + num14, fileStream2.Length, path + ": a Surfer 7 section is cut short"));
						}
						switch (num13)
						{
						case 1145655879u:
						{
							byte[] array4 = new byte[num14];
							fileStream2.ReadExactly(array4, 0, num14);
							if (num14 < 72)
							{
								throw new TerraException(Messages.E101(path + ": the Surfer 7 GRID section is too short"));
							}
							num4 = BinaryPrimitives.ReadInt32LittleEndian(array4);
							num5 = BinaryPrimitives.ReadInt32LittleEndian(array4.AsSpan(4));
							num9 = BitConverter.ToDouble(array4, 8);
							num7 = BitConverter.ToDouble(array4, 16);
							num10 = BitConverter.ToDouble(array4, 24);
							num11 = BitConverter.ToDouble(array4, 32);
							double num15 = BitConverter.ToDouble(array4, 56);
							blank = BitConverter.ToDouble(array4, 64);
							if (num15 != 0.0)
							{
								throw new TerraException(Messages.E110("a rotated Surfer 7 grid", path));
							}
							flag = true;
							break;
						}
						case 1096040772u:
							num12 = num3 + 8;
							break;
						}
					}
					if (!flag || num12 < 0)
					{
						throw new TerraException(Messages.E101(path + ": the Surfer 7 file has no GRID or DATA section"));
					}
					num8 = num9 + num10 * (double)(num5 - 1);
					num6 = num7 + num11 * (double)(num4 - 1);
					num = num12;
					num2 = 8;
				}
				break;
			}
			default:
				throw new TerraException(Messages.E101(path + ": not a Surfer grid"));
			}
			if (num5 < 2 || num4 < 2)
			{
				throw new TerraException(Messages.E101(path + ": the grid has fewer than 2 x 2 nodes"));
			}
			if (array == null)
			{
				sampleFile = new SampleFile(path);
				long num17 = num + (long)num5 * (long)num4 * num2;
				if (sampleFile.Length < num17)
				{
					throw new TerraException(Messages.E102(num17, sampleFile.Length, path));
				}
			}
			double num18 = (num8 - num9) / (double)(num5 - 1);
			double num19 = (num6 - num7) / (double)(num4 - 1);
			if (!(num18 > 0.0) || !(num19 > 0.0))
			{
				throw new TerraException(Messages.E101(path + ": the grid limits are not increasing"));
			}
			string text5 = "";
			string text6 = "";
			array6 = new string[2]
			{
				path + ".prj",
				Path.ChangeExtension(path, ".prj")
			};
			foreach (string path2 in array6)
			{
				if (File.Exists(path2))
				{
					string text7 = CrsText.ToEpsg(File.ReadAllText(path2));
					if (text7.Length > 0)
					{
						text5 = text7;
						text6 = ".prj sidecar";
						break;
					}
				}
			}
			if (text5.Length == 0)
			{
				text5 = fallbackCrs ?? "";
				text6 = "job CRS (the file states none)";
				CrsAssumed = true;
			}
			CrsBasis = text6;
			_mem = array;
			_file = sampleFile;
			_dataOffset = num;
			_bytes = num2;
			_blank = blank;
			Info = new GridInfo(num9, num6, num18, -num19, num5, num4, -9999f, text5, fallbackVertical ?? "");
			Provenance = new SourceProvenance(new string[1] { path }, new string[1] { Hashing.Sha256File(path) }, new Dictionary<string, string>());
			FormatName = FormattableString.Invariant($"Surfer {text} grid {num5} x {num4}, cell {num18:G6} x {num19:G6}");
		}
		catch (Exception ex) when (!ReaderGuard.IsPassThrough(ex))
		{
			sampleFile?.Dispose();
			throw new TerraException(ReaderGuard.Describe("Surfer grid", path, ex));
		}
		catch
		{
			sampleFile?.Dispose();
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
			throw new TerraException(ReaderGuard.Describe("Surfer grid", Provenance.Paths[0], ex));
		}
	}

	private void ReadCore(GridWindow w, Span<float> dest)
	{
		dest.Slice(0, (int)w.Count).Fill(Info.NoData);
		GridWindow gridWindow = w.Intersect(Info.Full);
		if (gridWindow.IsEmpty)
		{
			return;
		}
		byte[] array = ((_mem == null) ? new byte[gridWindow.Cols * _bytes] : Array.Empty<byte>());
		for (int i = gridWindow.Row0; i < gridWindow.Row1; i++)
		{
			Cancel.Poll();
			int num = Info.Rows - 1 - i;
			Span<float> span = dest.Slice((i - w.Row0) * w.Cols + (gridWindow.Col0 - w.Col0), gridWindow.Cols);
			if (_mem != null)
			{
				for (int j = 0; j < gridWindow.Cols; j++)
				{
					float num2 = _mem[(long)num * (long)Info.Cols + gridWindow.Col0 + j];
					span[j] = (float.IsNaN(num2) ? Info.NoData : num2);
				}
				continue;
			}
			_file.ReadAt(_dataOffset + ((long)num * (long)Info.Cols + gridWindow.Col0) * _bytes, array, gridWindow.Cols * _bytes);
			for (int k = 0; k < gridWindow.Cols; k++)
			{
				double num3 = ((_bytes == 4) ? ((double)Compat.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(array.AsSpan(k * 4)))) : BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(array.AsSpan(k * 8))));
				span[k] = ((double.IsNaN(num3) || num3 >= _blank * 0.999 || Math.Abs(num3) > 1E+37) ? Info.NoData : ((float)num3));
			}
		}
	}

	public void Dispose()
	{
		_file?.Dispose();
	}
}
