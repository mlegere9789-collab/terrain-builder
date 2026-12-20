using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Terra.Core;

namespace Terra.IO;

public sealed class PlyPointCloud : ScannedPointCloud
{
	private enum T
	{
		I8,
		U8,
		I16,
		U16,
		I32,
		U32,
		F32,
		F64
	}

	private sealed record Prop(string Name, T Type, bool IsList, T CountType);

	private sealed record Elem(string Name, long Count, List<Prop> Props);

	private readonly List<Elem> _elems = new List<Elem>();

	private string _format = "ascii";

	private long _dataStart;

	private int _vertexIndex = -1;

	private int _ix = -1;

	private int _iy = -1;

	private int _iz = -1;

	private int _ic = -1;

	private int _ii = -1;

	private int _irn = -1;

	private int _inr = -1;

	private static readonly string[] ClassNames = new string[9] { "classification", "scalar_classification", "class", "label", "scalar_class", "scalar_label", "classif", "scalar_classif", "point_class" };

	private static readonly string[] IntensityNames = new string[5] { "intensity", "scalar_intensity", "scalar_intensity_", "reflectance", "amplitude" };

	public string Encoding_ => _format;

	public long FaceCount { get; private set; }

	public PlyPointCloud(string path, InputFormatOptions? options = null)
		: base(path, options)
	{
		ReaderGuard.Run("PLY point cloud", path, ParseHeader);
		Finish();
	}

	private static int Size(T t)
	{
		switch (t)
		{
		case T.I8:
		case T.U8:
			return 1;
		case T.I16:
		case T.U16:
			return 2;
		case T.I32:
		case T.U32:
		case T.F32:
			return 4;
		default:
			return 8;
		}
	}

	private static bool TryType(string s, out T t)
	{
		switch (s)
		{
		case "char":
		case "int8":
			t = T.I8;
			return true;
		case "uchar":
		case "uint8":
			t = T.U8;
			return true;
		case "short":
		case "int16":
			t = T.I16;
			return true;
		case "ushort":
		case "uint16":
			t = T.U16;
			return true;
		case "int32":
		case "int":
			t = T.I32;
			return true;
		case "uint":
		case "uint32":
			t = T.U32;
			return true;
		case "float":
		case "float32":
			t = T.F32;
			return true;
		case "double":
		case "float64":
			t = T.F64;
			return true;
		default:
			t = T.I8;
			return false;
		}
	}

	private void ParseHeader()
	{
		using FileStream fileStream = new FileStream(base.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
		StringBuilder stringBuilder = new StringBuilder();
		List<string> list = new List<string>();
		long num = 0L;
		bool flag = false;
		int num2;
		while (!flag && (num2 = fileStream.ReadByte()) >= 0)
		{
			num++;
			if (num2 == 10)
			{
				list.Add(stringBuilder.ToString().TrimEnd('\r'));
				stringBuilder.Clear();
				if (list[list.Count - 1] == "end_header")
				{
					flag = true;
				}
				if (list.Count > 20000 || (list.Count == 1 && list[0] != "ply"))
				{
					break;
				}
			}
			else
			{
				stringBuilder.Append((char)num2);
				if (stringBuilder.Length > 4096)
				{
					throw new TerraException(Messages.E101(base.Path + ": PLY header line is too long"));
				}
			}
		}
		if (list.Count == 0 || list[0] != "ply")
		{
			throw new TerraException(Messages.E101(base.Path + ": not a PLY file"));
		}
		if (!flag)
		{
			throw new TerraException(Messages.E102(num + 1, fileStream.Length, base.Path + ": the PLY header has no end_header line"));
		}
		_dataStart = num;
		Elem elem = null;
		List<string> list2 = new List<string>();
		foreach (string item in list.Skip(1))
		{
			string[] array = item.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
			if (array.Length == 0)
			{
				continue;
			}
			switch (array[0])
			{
			case "format":
			{
				_format = ((array.Length > 1) ? array[1] : "");
				bool flag2;
				switch (_format)
				{
				case "ascii":
				case "binary_little_endian":
				case "binary_big_endian":
					flag2 = true;
					break;
				default:
					flag2 = false;
					break;
				}
				if (!flag2)
				{
					throw new TerraException(Messages.E110("PLY format '" + _format + "'", base.Path));
				}
				break;
			}
			case "comment":
			case "obj_info":
				list2.Add(item);
				break;
			case "element":
			{
				if (array.Length < 3 || !long.TryParse(array[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) || result < 0)
				{
					throw new TerraException(Messages.E101(base.Path + ": bad PLY element line '" + item + "'"));
				}
				elem = new Elem(array[1], result, new List<Prop>());
				_elems.Add(elem);
				break;
			}
			case "property":
				if (elem == null)
				{
					throw new TerraException(Messages.E101(base.Path + ": PLY property before any element"));
				}
				if (array.Length >= 5 && array[1] == "list")
				{
					if (!TryType(array[2], out var t) || !TryType(array[3], out var t2))
					{
						throw new TerraException(Messages.E110($"PLY list type '{array[2]} {array[3]}'", base.Path));
					}
					elem.Props.Add(new Prop(array[4], t2, IsList: true, t));
				}
				else
				{
					if (array.Length < 3 || !TryType(array[1], out var t3))
					{
						throw new TerraException(Messages.E110("PLY property '" + item + "'", base.Path));
					}
					elem.Props.Add(new Prop(array[2], t3, IsList: false, T.U8));
				}
				break;
			}
		}
		_vertexIndex = _elems.FindIndex((Elem e) => e.Name == "vertex");
		if (_vertexIndex < 0)
		{
			throw new TerraException(Messages.E101(base.Path + ": the PLY file has no vertex element"));
		}
		Elem v = _elems[_vertexIndex];
		FaceCount = _elems.Where((Elem e) => e.Name == "face").Sum((Elem e) => e.Count);
		_ix = Find(new string[1] { "x" });
		_iy = Find(new string[1] { "y" });
		_iz = Find(new string[1] { "z" });
		if (_ix < 0 || _iy < 0 || _iz < 0)
		{
			throw new TerraException(Messages.E101(base.Path + ": the PLY vertex element has no x, y and z properties"));
		}
		_ic = Find(ClassNames);
		_ii = Find(IntensityNames);
		_irn = Find(new string[4] { "return_number", "returnnumber", "scalar_returnnumber", "scalar_return_number" });
		_inr = Find(new string[4] { "number_of_returns", "numberofreturns", "scalar_numberofreturns", "scalar_number_of_returns" });
		base.HasClassification = _ic >= 0;
		base.HasIntensity = _ii >= 0;
		base.HasRgb = Find(new string[2] { "red", "diffuse_red" }) >= 0 && Find(new string[2] { "green", "diffuse_green" }) >= 0 && Find(new string[2] { "blue", "diffuse_blue" }) >= 0;
		string text = ((_format == "ascii") ? "ascii" : ((_format == "binary_little_endian") ? "binary little endian" : "binary big endian"));
		base.FormatName = FormattableString.Invariant($"PLY {text}, {v.Count:N0} vertices") + ((FaceCount > 0) ? FormattableString.Invariant($" ({FaceCount:N0} faces ignored)") : "");
		foreach (string item2 in list2)
		{
			string text2 = CrsText.ToEpsg(Regex.Match(item2, "EPSG\\s*[:=]\\s*\\d{4,6}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Value.Replace("=", ":").Replace(" ", ""));
			if (text2.Length > 0)
			{
				base.Crs = text2;
				base.CrsBasis = "PLY comment";
				break;
			}
		}
		int Find(string[] names)
		{
			for (int i = 0; i < v.Props.Count; i++)
			{
				if (!v.Props[i].IsList && names.Contains(v.Props[i].Name.ToLowerInvariant()))
				{
					return i;
				}
			}
			return -1;
		}
	}

	protected override void ScanCore(Sink sink, CancellationToken ct)
	{
		using FileStream fileStream = new FileStream(base.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 1048576);
		fileStream.Seek(_dataStart, SeekOrigin.Begin);
		if (_format == "ascii")
		{
			ScanAscii(fileStream, sink);
		}
		else
		{
			ScanBinary(fileStream, sink, _format == "binary_little_endian");
		}
	}

	private void ScanAscii(FileStream fs, Sink sink)
	{
		using BoundedLineReader boundedLineReader = new BoundedLineReader(new StreamReader(fs, Encoding.ASCII, detectEncodingFromByteOrderMarks: false, 1048576), base.Path);
		for (int i = 0; i < _elems.Count; i++)
		{
			Elem elem = _elems[i];
			for (long num = 0L; num < elem.Count; num++)
			{
				string text = boundedLineReader.ReadLine();
				while (text != null && text.Trim().Length == 0)
				{
					text = boundedLineReader.ReadLine();
				}
				if (text == null)
				{
					throw new TerraException(Messages.E102(elem.Count, num, base.Path + ": the PLY data end early"));
				}
				if (i == _vertexIndex)
				{
					string[] array = text.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
					if (array.Length < elem.Props.Count)
					{
						throw new TerraException(Messages.E101($"{base.Path}: vertex {num} has {array.Length} values, {elem.Props.Count} expected"));
					}
					double num2 = PointText.Parse(array[_ix], base.Path, $"vertex {num} x");
					double num3 = PointText.Parse(array[_iy], base.Path, $"vertex {num} y");
					double num4 = PointText.Parse(array[_iz], base.Path, $"vertex {num} z");
					if (Compat.IsFinite(num2) && Compat.IsFinite(num3) && Compat.IsFinite(num4) && !sink(num2, num3, num4, (_ic >= 0) ? ToInt(array[_ic]) : 0, (_irn < 0) ? 1 : ToInt(array[_irn]), (_inr < 0) ? 1 : ToInt(array[_inr]), (_ii >= 0) ? ToInt(array[_ii]) : 0))
					{
						return;
					}
				}
			}
			if (i == _vertexIndex)
			{
				break;
			}
		}
	}

	private int ToInt(string s)
	{
		return PointText.ToInt(PointText.Parse(s, base.Path, "attribute"));
	}

	private double Read(byte[] b, int o, T t, bool le)
	{
		Span<byte> span = b.AsSpan(o);
		return t switch
		{
			T.I8 => (sbyte)b[o], 
			T.U8 => (int)b[o], 
			T.I16 => le ? BinaryPrimitives.ReadInt16LittleEndian(span) : BinaryPrimitives.ReadInt16BigEndian(span), 
			T.U16 => (int)(le ? BinaryPrimitives.ReadUInt16LittleEndian(span) : BinaryPrimitives.ReadUInt16BigEndian(span)), 
			T.I32 => le ? BinaryPrimitives.ReadInt32LittleEndian(span) : BinaryPrimitives.ReadInt32BigEndian(span), 
			T.U32 => le ? BinaryPrimitives.ReadUInt32LittleEndian(span) : BinaryPrimitives.ReadUInt32BigEndian(span), 
			T.F32 => Compat.Int32BitsToSingle(le ? BinaryPrimitives.ReadInt32LittleEndian(span) : BinaryPrimitives.ReadInt32BigEndian(span)), 
			_ => BitConverter.Int64BitsToDouble(le ? BinaryPrimitives.ReadInt64LittleEndian(span) : BinaryPrimitives.ReadInt64BigEndian(span)), 
		};
	}

	private void ScanBinary(FileStream fs, Sink sink, bool le)
	{
		long num = fs.Length - _dataStart;
		for (int i = 0; i < _elems.Count; i++)
		{
			Elem elem = _elems[i];
			if (!elem.Props.Any((Prop p) => p.IsList))
			{
				int num2 = elem.Props.Sum((Prop p) => Size(p.Type));
				if (num2 == 0)
				{
					if (i == _vertexIndex)
					{
						throw new TerraException(Messages.E101(base.Path + ": the PLY vertex element has no properties"));
					}
					continue;
				}
				if (elem.Count > 0 && num2 > 0 && (double)elem.Count * (double)num2 > (double)(num + 1))
				{
					throw new TerraException(Messages.E102((long)Math.Min((double)elem.Count * (double)num2, 4.611686018427388E+18), num, base.Path + ": the '" + elem.Name + "' element needs more bytes than the file holds"));
				}
				num -= elem.Count * num2;
				int[] array = new int[elem.Props.Count];
				int num3 = 0;
				for (int j = 0; j < array.Length; j++)
				{
					array[j] = num3;
					num3 += Size(elem.Props[j].Type);
				}
				long num4 = Math.Max(1, 1048576 / Math.Max(1, num2));
				byte[] array2 = new byte[num4 * num2];
				for (long num5 = 0L; num5 < elem.Count; num5 += num4)
				{
					int num6 = (int)Math.Min(num4, elem.Count - num5);
					fs.ReadExactly(array2, 0, num6 * num2);
					if (i != _vertexIndex)
					{
						continue;
					}
					for (int k = 0; k < num6; k++)
					{
						int num7 = k * num2;
						double num8 = Read(array2, num7 + array[_ix], elem.Props[_ix].Type, le);
						double num9 = Read(array2, num7 + array[_iy], elem.Props[_iy].Type, le);
						double num10 = Read(array2, num7 + array[_iz], elem.Props[_iz].Type, le);
						if (Compat.IsFinite(num8) && Compat.IsFinite(num9) && Compat.IsFinite(num10))
						{
							int cls = ((_ic >= 0) ? PointText.ToInt(Read(array2, num7 + array[_ic], elem.Props[_ic].Type, le)) : 0);
							int intensity = ((_ii >= 0) ? PointText.ToInt(Read(array2, num7 + array[_ii], elem.Props[_ii].Type, le)) : 0);
							int returnNumber = ((_irn < 0) ? 1 : PointText.ToInt(Read(array2, num7 + array[_irn], elem.Props[_irn].Type, le)));
							int numberOfReturns = ((_inr < 0) ? 1 : PointText.ToInt(Read(array2, num7 + array[_inr], elem.Props[_inr].Type, le)));
							if (!sink(num8, num9, num10, cls, returnNumber, numberOfReturns, intensity))
							{
								return;
							}
						}
					}
				}
			}
			else
			{
				if (i == _vertexIndex)
				{
					throw new TerraException(Messages.E110("PLY vertex element with list properties", base.Path));
				}
				byte[] array3 = new byte[8];
				for (long num11 = 0L; num11 < elem.Count; num11++)
				{
					foreach (Prop prop in elem.Props)
					{
						if (!prop.IsList)
						{
							fs.Seek(Size(prop.Type), SeekOrigin.Current);
							continue;
						}
						fs.ReadExactly(array3, 0, Size(prop.CountType));
						long num12 = (long)Read(array3, 0, prop.CountType, le);
						if (num12 < 0 || num12 * Size(prop.Type) > fs.Length)
						{
							throw new TerraException(Messages.E101(base.Path + ": PLY list length is not valid"));
						}
						fs.Seek(num12 * Size(prop.Type), SeekOrigin.Current);
					}
				}
			}
			if (i == _vertexIndex)
			{
				break;
			}
		}
	}
}
