using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using Terra.Core;

namespace Terra.IO;

public sealed class PcdPointCloud : ScannedPointCloud
{
	private sealed record Field(string Name, int Size, char Type, int Count, int Offset);

	private readonly List<Field> _fields = new List<Field>();

	private long _points;

	private long _dataStart;

	private string _data = "ascii";

	private int _recSize;

	private int _fx = -1;

	private int _fy = -1;

	private int _fz = -1;

	private int _fc = -1;

	private int _fi = -1;

	public PcdPointCloud(string path, InputFormatOptions? options = null)
		: base(path, options)
	{
		ReaderGuard.Run("PCD point cloud", path, ParseHeader);
		Finish();
	}

	private void ParseHeader()
	{
		using (FileStream fileStream = new FileStream(base.Path, FileMode.Open, FileAccess.Read, FileShare.Read))
		{
			StringBuilder stringBuilder = new StringBuilder();
			long num = 0L;
			List<string> list = new List<string>();
			bool flag = false;
			int num2;
			while (!flag && (num2 = fileStream.ReadByte()) >= 0)
			{
				num++;
				if (num2 == 10)
				{
					list.Add(stringBuilder.ToString().TrimEnd('\r'));
					stringBuilder.Clear();
					if (list[list.Count - 1].StartsWith("DATA", StringComparison.Ordinal))
					{
						flag = true;
					}
					if (list.Count > 200)
					{
						break;
					}
				}
				else
				{
					stringBuilder.Append((char)num2);
					if (stringBuilder.Length > 4096)
					{
						throw new TerraException(Messages.E101(base.Path + ": PCD header line is too long"));
					}
				}
			}
			if (!flag)
			{
				throw new TerraException(Messages.E101(base.Path + ": the PCD header has no DATA line"));
			}
			_dataStart = num;
			string[] array = Array.Empty<string>();
			string[] array2 = Array.Empty<string>();
			string[] array3 = Array.Empty<string>();
			string[] array4 = Array.Empty<string>();
			long num3 = 0L;
			long num4 = 1L;
			_points = -1L;
			foreach (string item in list)
			{
				string[] array5 = item.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
				if (array5.Length != 0 && !array5[0].StartsWith("#"))
				{
					switch (array5[0])
					{
					case "FIELDS":
						array = array5.Skip(1).ToArray();
						break;
					case "SIZE":
						array2 = array5.Skip(1).ToArray();
						break;
					case "TYPE":
						array3 = array5.Skip(1).ToArray();
						break;
					case "COUNT":
						array4 = array5.Skip(1).ToArray();
						break;
					case "WIDTH":
						num3 = HeaderLong(array5, base.Path);
						break;
					case "HEIGHT":
						num4 = HeaderLong(array5, base.Path);
						break;
					case "POINTS":
						_points = HeaderLong(array5, base.Path);
						break;
					case "DATA":
						_data = ((array5.Length > 1) ? array5[1] : "");
						break;
					}
				}
			}
			if (_points < 0)
			{
				_points = ((num3 > 0 && num4 > long.MaxValue / num3) ? long.MaxValue : (num3 * num4));
			}
			if (array.Length == 0 || array2.Length != array.Length || array3.Length != array.Length)
			{
				throw new TerraException(Messages.E101(base.Path + ": the PCD header lists FIELDS, SIZE and TYPE of different lengths"));
			}
			int num5 = 0;
			bool flag3;
			for (int i = 0; i < array.Length; i++)
			{
				if (!int.TryParse(array2[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) || (array4.Length == array.Length && !int.TryParse(array4[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var _)))
				{
					throw new TerraException(Messages.E101(base.Path + ": the PCD SIZE or COUNT of field " + array[i] + " is not a number"));
				}
				int num6 = ((array4.Length != array.Length) ? 1 : int.Parse(array4[i], CultureInfo.InvariantCulture));
				char c = ((array3[i].Length > 0) ? array3[i][0] : '?');
				bool flag2 = ((c == 'F' || c == 'I' || c == 'U') ? true : false);
				flag3 = !flag2;
				if (!flag3)
				{
					bool flag4 = (((uint)(result - 1) <= 1u || result == 4 || result == 8) ? true : false);
					flag3 = !flag4;
				}
				if (flag3 || num6 < 1 || num6 > 65535)
				{
					throw new TerraException(Messages.E110($"PCD field {array[i]} {array3[i]}{result} x {array4.ElementAtOrDefault(i)}", base.Path));
				}
				long num7 = num5 + (long)result * (long)num6;
				if (num7 > 16777216)
				{
					throw new TerraException(Messages.E110(System.FormattableString.Invariant($"a PCD point of more than {16777216:N0} bytes"), base.Path));
				}
				_fields.Add(new Field(array[i], result, c, num6, num5));
				num5 = (int)num7;
			}
			_recSize = num5;
			_fx = Find(new string[1] { "x" });
			_fy = Find(new string[1] { "y" });
			_fz = Find(new string[1] { "z" });
			if (_fx < 0 || _fy < 0 || _fz < 0)
			{
				throw new TerraException(Messages.E101(base.Path + ": the PCD file has no x, y and z fields"));
			}
			_fc = Find(new string[4] { "classification", "class", "label", "scalar_classification" });
			_fi = Find(new string[2] { "intensity", "reflectance" });
			base.HasClassification = _fc >= 0;
			base.HasIntensity = _fi >= 0;
			base.HasRgb = Find(new string[2] { "rgb", "rgba" }) >= 0;
			switch (_data)
			{
			case "ascii":
			case "binary":
			case "binary_compressed":
				flag3 = true;
				break;
			default:
				flag3 = false;
				break;
			}
			if (!flag3)
			{
				throw new TerraException(Messages.E110("PCD data format '" + _data + "'", base.Path));
			}
			if (_points < 0 || (_data == "binary" && (double)_points * (double)_recSize > (double)(fileStream.Length - _dataStart + 1)))
			{
				throw new TerraException(Messages.E102(_points * _recSize, fileStream.Length - _dataStart, base.Path + ": the PCD data are shorter than POINTS says"));
			}
			base.FormatName = FormattableString.Invariant(FormattableStringFactory.Create("PCD {0}, {1:N0} points, fields {2}", _data, _points, string.Join(" ", _fields.Select((Field f) => f.Name))));
		}
		int Find(string[] n)
		{
			string[] j = n;
			return _fields.FindIndex((Field f) => j.Contains(f.Name.ToLowerInvariant()));
		}
	}

	private static long HeaderLong(string[] t, string path)
	{
		if (t.Length < 2 || !long.TryParse(t[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) || result < 0)
		{
			throw new TerraException(Messages.E101(path + ": the PCD header line '" + string.Join(" ", t) + "' has no valid count"));
		}
		return result;
	}

	private double Value(ReadOnlySpan<byte> s, Field f)
	{
		switch (f.Type)
		{
		case 'F':
			if (f.Size != 4)
			{
				return BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(s));
			}
			return Compat.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(s));
		case 'U':
			return f.Size switch
			{
				1 => s[0], 
				2 => BinaryPrimitives.ReadUInt16LittleEndian(s), 
				4 => BinaryPrimitives.ReadUInt32LittleEndian(s), 
				_ => BinaryPrimitives.ReadUInt64LittleEndian(s), 
			};
		default:
			return f.Size switch
			{
				1 => (sbyte)s[0], 
				2 => BinaryPrimitives.ReadInt16LittleEndian(s), 
				4 => BinaryPrimitives.ReadInt32LittleEndian(s), 
				_ => BinaryPrimitives.ReadInt64LittleEndian(s), 
			};
		}
	}

	private bool Emit(Func<int, double> get, Sink sink)
	{
		double num = get(_fx);
		double num2 = get(_fy);
		double num3 = get(_fz);
		if (!Compat.IsFinite(num) || !Compat.IsFinite(num2) || !Compat.IsFinite(num3))
		{
			return true;
		}
		int cls = ((_fc >= 0) ? Math.Max(0, Math.Min(255, PointText.ToInt(get(_fc)))) : 0);
		int intensity = ((_fi >= 0) ? Math.Max(0, Math.Min(65535, PointText.ToInt(get(_fi)))) : 0);
		return sink(num, num2, num3, cls, 1, 1, intensity);
	}

	protected override void ScanCore(Sink sink, CancellationToken ct)
	{
		using FileStream fileStream = new FileStream(base.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 1048576);
		fileStream.Seek(_dataStart, SeekOrigin.Begin);
		if (_data == "ascii")
		{
			using BoundedLineReader boundedLineReader = new BoundedLineReader(new StreamReader(fileStream, Encoding.ASCII, detectEncodingFromByteOrderMarks: false, 1048576), base.Path);
			int num = _fields.Sum((Field f) => f.Count);
			long num2 = 0L;
			int[] firstIdx = new int[_fields.Count];
			int num3 = 0;
			for (int j = 0; j < firstIdx.Length; j++)
			{
				firstIdx[j] = num3;
				num3 += _fields[j].Count;
			}
			string text;
			while (num2 < _points && (text = boundedLineReader.ReadLine()) != null)
			{
				if (text.Trim().Length != 0)
				{
					string[] t = text.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
					if (t.Length < num)
					{
						throw new TerraException(Messages.E101($"{base.Path}: point {num2} has {t.Length} values, {num} expected"));
					}
					num2++;
					if (!Emit((int i) => ParseAscii(t[firstIdx[i]]), sink))
					{
						return;
					}
				}
			}
			if (num2 < _points)
			{
				throw new TerraException(Messages.E102(_points, num2, base.Path + ": the PCD data end early"));
			}
			return;
		}
		if (_data == "binary")
		{
			int num4 = Math.Max(1, 1048576 / _recSize);
			byte[] buf = new byte[num4 * _recSize];
			for (long num5 = 0L; num5 < _points; num5 += num4)
			{
				int num6 = (int)Math.Min(num4, _points - num5);
				fileStream.ReadExactly(buf, 0, num6 * _recSize);
				for (int k = 0; k < num6; k++)
				{
					int bo = k * _recSize;
					if (!Emit((int i) => Value(buf.AsSpan(bo + _fields[i].Offset), _fields[i]), sink))
					{
						return;
					}
				}
			}
			return;
		}
		byte[] array = new byte[8];
		fileStream.ReadExactly(array, 0, 8);
		uint num7 = BinaryPrimitives.ReadUInt32LittleEndian(array);
		uint num8 = BinaryPrimitives.ReadUInt32LittleEndian(array.AsSpan(4));
		if (num7 > fileStream.Length - _dataStart - 8 || _points > long.MaxValue / _recSize || num8 != _points * _recSize)
		{
			throw new TerraException(Messages.E102((_points > long.MaxValue / _recSize) ? long.MaxValue : (_points * _recSize), num8, base.Path + ": PCD compressed size does not match POINTS"));
		}
		if (num8 > int.MaxValue || num8 > InflateBudget.PartLimit(num7))
		{
			throw new TerraException(Messages.E102(num8, num7, base.Path + System.FormattableString.Invariant($": {num7:N0} compressed bytes cannot hold {num8:N0}")));
		}
		byte[] array2 = new byte[num7];
		fileStream.ReadExactly(array2, 0, (int)num7);
		byte[] raw = Lzf.Decompress(array2, (int)num8);
		long[] starts = new long[_fields.Count];
		long num9 = 0L;
		for (int l = 0; l < _fields.Count; l++)
		{
			starts[l] = num9;
			num9 += _points * _fields[l].Size * _fields[l].Count;
		}
		for (long num10 = 0L; num10 < _points; num10++)
		{
			long kk = num10;
			if (!Emit(delegate(int i)
			{
				Field field = _fields[i];
				return Value(raw.AsSpan((int)(starts[i] + kk * field.Size * field.Count)), field);
			}, sink))
			{
				break;
			}
		}
	}

	private double ParseAscii(string s)
	{
		return PointText.Parse(s, base.Path, "value");
	}
}
