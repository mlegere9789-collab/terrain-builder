using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Terra.Core;

namespace Terra.IO;

public sealed class TextPointCloud : ScannedPointCloud
{
	private char _delim;

	private TextColumn[] _cols = Array.Empty<TextColumn>();

	private int _dataStartLine;

	private int _xi;

	private int _yi;

	private int _zi;

	private int _ii = -1;

	private int _ci = -1;

	private int _rni = -1;

	private int _nri = -1;

	private bool _swapNote;

	private static readonly Dictionary<string, TextColumn> Names = BuildNames();

	public string Delimiter
	{
		get
		{
			if (_delim != ' ')
			{
				if (_delim != '\t')
				{
					return _delim.ToString();
				}
				return "tab";
			}
			return "space";
		}
	}

	public IReadOnlyList<TextColumn> Columns => _cols;

	public bool HasHeader { get; private set; }

	public TextPointCloud(string path, InputFormatOptions? options = null)
		: base(path, options)
	{
		ReaderGuard.Run("text point cloud", path, delegate
		{
			Init();
		});
		Finish();
	}

	private static Dictionary<string, TextColumn> BuildNames()
	{
		Dictionary<string, TextColumn> d = new Dictionary<string, TextColumn>(StringComparer.OrdinalIgnoreCase);
		A(TextColumn.X, new string[12]
		{
			"x", "easting", "east", "e", "lon", "lng", "longitude", "coord_x", "xcoord", "x_coord",
			"pointx", "points_x"
		});
		A(TextColumn.Y, new string[11]
		{
			"y", "northing", "north", "n", "lat", "latitude", "coord_y", "ycoord", "y_coord", "pointy",
			"points_y"
		});
		A(TextColumn.Z, new string[14]
		{
			"z", "elevation", "elev", "height", "alt", "altitude", "h", "coord_z", "zcoord", "z_coord",
			"pointz", "points_z", "ellipsoidal_height", "orthometric_height"
		});
		A(TextColumn.Intensity, new string[9] { "intensity", "i", "int", "intens", "amplitude", "reflectance", "scalar_intensity", "refl", "return_intensity" });
		A(TextColumn.Class, new string[11]
		{
			"class", "classification", "c", "cls", "code", "label", "classif", "scalar_classification", "pointclass", "class_code",
			"feature_code"
		});
		A(TextColumn.Red, new string[4] { "r", "red", "colorred", "color_red" });
		A(TextColumn.Green, new string[4] { "g", "green", "colorgreen", "color_green" });
		A(TextColumn.Blue, new string[4] { "b", "blue", "colorblue", "color_blue" });
		A(TextColumn.ReturnNumber, new string[8] { "returnnumber", "return_number", "return", "ret", "returnnum", "return_num", "retnum", "r_n" });
		A(TextColumn.NumberOfReturns, new string[8] { "numberofreturns", "number_of_returns", "numreturns", "num_returns", "returns", "nreturns", "number_returns", "numret" });
		return d;
		void A(TextColumn c, string[] n)
		{
			foreach (string key in n)
			{
				d[key] = c;
			}
		}
	}

	private static string CleanName(string s)
	{
		s = s.Trim().Trim('"', '\'', ' ');
		while (s.StartsWith("//") || s.StartsWith("#"))
		{
			s = s.TrimStart('/').TrimStart('#').Trim();
		}
		return s;
	}

	private static string[] Split(string line, char d)
	{
		if (d != ' ')
		{
			return line.Split(d);
		}
		return line.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
	}

	private static bool TryNum(string t, char delim, out double v)
	{
		t = t.Trim().Trim('"');
		if (t.Length == 0)
		{
			v = 0.0;
			return false;
		}
		if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
		{
			return Compat.IsFinite(v);
		}
		if (delim != ',' && t.IndexOf(',') >= 0 && double.TryParse(t.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
		{
			return Compat.IsFinite(v);
		}
		v = 0.0;
		return false;
	}

	private static char ParseDelimiter(string spec, string firstDataLine)
	{
		switch ((spec ?? "auto").Trim().ToLowerInvariant())
		{
		case "auto":
		case "":
			return XyzGridSource.DetectDelimiter(firstDataLine);
		case "comma":
		case ",":
			return ',';
		case ";":
		case "semicolon":
			return ';';
		case "tab":
		case "\\t":
			return '\t';
		case "blank":
		case "space":
		case " ":
			return ' ';
		default:
			if (spec.Trim().Length == 1)
			{
				return spec.Trim()[0];
			}
			throw new TerraException(InputMessages.E802("unknown delimiter '" + spec + "'", ""));
		}
	}

	private void Init()
	{
		List<(int, string)> list = new List<(int, string)>();
		string text = null;
		using (BoundedLineReader boundedLineReader = new BoundedLineReader(new StreamReader(base.Path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true), base.Path))
		{
			int num = 0;
			string text2;
			while ((text2 = boundedLineReader.ReadLine()) != null && list.Count < 8)
			{
				num++;
				if (num <= base.Options.TextSkipLines)
				{
					continue;
				}
				string text3 = text2.Trim();
				if (text3.Length == 0)
				{
					continue;
				}
				if (text3.StartsWith("#") || text3.StartsWith("//"))
				{
					string text4 = CrsText.ToEpsg(EpsgInComment(text3));
					if (text4.Length > 0 && text == null)
					{
						text = text4;
					}
					if (!LooksLikeHeaderComment(text3))
					{
						continue;
					}
				}
				list.Add((num, text3));
			}
		}
		if (list.Count == 0)
		{
			throw new TerraException(InputMessages.E802("the file has no data lines", System.IO.Path.GetFileName(base.Path)));
		}
		int index = 0;
		if (list.Count > 1 && !list[0].Item2.Contains(' ') && !list[0].Item2.Contains(',') && !list[0].Item2.Contains(';') && !list[0].Item2.Contains('\t') && long.TryParse(list[0].Item2, NumberStyles.Integer, CultureInfo.InvariantCulture, out var _))
		{
			index = 1;
		}
		string item = list[index].Item2;
		_delim = ParseDelimiter(base.Options.TextDelimiter, item);
		string[] array = Split(item, _delim);
		double v;
		bool flag = array.Length >= 3 && TryNum(array[0], _delim, out v) && TryNum(array[1], _delim, out v) && TryNum(array[2], _delim, out v);
		bool flag2 = base.Options.TextHeader switch
		{
			TextHeaderMode.Yes => true, 
			TextHeaderMode.No => false, 
			_ => !flag, 
		};
		_dataStartLine = list[index].Item1 + (flag2 ? 1 : 0);
		string[] array2 = Split(FirstDataLine(_dataStartLine), _delim);
		if (array2.Length < 3)
		{
			throw new TerraException(InputMessages.E802($"line {_dataStartLine} has {array2.Length} column(s), at least 3 are needed", System.IO.Path.GetFileName(base.Path)));
		}
		HasHeader = flag2;
		string text5 = (base.Options.TextColumns ?? "auto").Trim();
		TextColumn[] array3 = new TextColumn[array2.Length];
		if (!text5.Equals("auto", StringComparison.OrdinalIgnoreCase) && text5.Length > 0)
		{
			string[] array4 = text5.Split(new char[3] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < array3.Length; i++)
			{
				array3[i] = ((i < array4.Length) ? ParseRole(array4[i]) : TextColumn.Skip);
			}
		}
		else if (flag2)
		{
			for (int j = 0; j < array3.Length; j++)
			{
				array3[j] = ((j < array.Length && Names.TryGetValue(CleanName(array[j]), out var value)) ? value : TextColumn.Skip);
			}
			foreach (TextColumn value2 in Enum.GetValues(typeof(TextColumn)))
			{
				if (value2 == TextColumn.Skip)
				{
					continue;
				}
				bool flag3 = false;
				for (int k = 0; k < array3.Length; k++)
				{
					if (array3[k] == value2)
					{
						if (flag3)
						{
							array3[k] = TextColumn.Skip;
						}
						flag3 = true;
					}
				}
			}
		}
		else
		{
			TextColumn[] array5 = array2.Length switch
			{
				3 => new TextColumn[3]
				{
					TextColumn.X,
					TextColumn.Y,
					TextColumn.Z
				}, 
				4 => new TextColumn[4]
				{
					TextColumn.X,
					TextColumn.Y,
					TextColumn.Z,
					TextColumn.Intensity
				}, 
				5 => new TextColumn[5]
				{
					TextColumn.X,
					TextColumn.Y,
					TextColumn.Z,
					TextColumn.Intensity,
					TextColumn.Class
				}, 
				6 => new TextColumn[6]
				{
					TextColumn.X,
					TextColumn.Y,
					TextColumn.Z,
					TextColumn.Red,
					TextColumn.Green,
					TextColumn.Blue
				}, 
				7 => new TextColumn[7]
				{
					TextColumn.X,
					TextColumn.Y,
					TextColumn.Z,
					TextColumn.Intensity,
					TextColumn.Red,
					TextColumn.Green,
					TextColumn.Blue
				}, 
				_ => new TextColumn[8]
				{
					TextColumn.X,
					TextColumn.Y,
					TextColumn.Z,
					TextColumn.Intensity,
					TextColumn.Class,
					TextColumn.Red,
					TextColumn.Green,
					TextColumn.Blue
				}, 
			};
			for (int l = 0; l < array3.Length; l++)
			{
				array3[l] = ((l < array5.Length) ? array5[l] : TextColumn.Skip);
			}
			if (TryNum(array2[0], _delim, out var v2) && TryNum(array2[1], _delim, out var v3) && v2 >= 5900000.0 && v2 <= 7300000.0 && v3 >= 0.0 && v3 <= 1400000.0)
			{
				array3[0] = TextColumn.Y;
				array3[1] = TextColumn.X;
				_swapNote = true;
			}
		}
		_cols = array3;
		_xi = Array.IndexOf(array3, TextColumn.X);
		_yi = Array.IndexOf(array3, TextColumn.Y);
		_zi = Array.IndexOf(array3, TextColumn.Z);
		if (_xi < 0 || _yi < 0 || _zi < 0)
		{
			throw new TerraException(InputMessages.E802(flag2 ? ("the header '" + item + "' does not name x, y and z") : "no x, y, z columns were given", System.IO.Path.GetFileName(base.Path)));
		}
		_ii = Array.IndexOf(array3, TextColumn.Intensity);
		_ci = Array.IndexOf(array3, TextColumn.Class);
		_rni = Array.IndexOf(array3, TextColumn.ReturnNumber);
		_nri = Array.IndexOf(array3, TextColumn.NumberOfReturns);
		base.HasClassification = _ci >= 0;
		base.HasIntensity = _ii >= 0;
		base.HasRgb = array3.Contains(TextColumn.Red) && array3.Contains(TextColumn.Green) && array3.Contains(TextColumn.Blue);
		if (text != null)
		{
			base.Crs = text;
			base.CrsBasis = "comment line in the file";
		}
		else
		{
			string[] array6 = new string[2]
			{
				System.IO.Path.ChangeExtension(base.Path, ".prj"),
				base.Path + ".prj"
			};
			foreach (string path in array6)
			{
				if (File.Exists(path))
				{
					string text6 = CrsText.ToEpsg(File.ReadAllText(path));
					if (text6.Length > 0)
					{
						base.Crs = text6;
						base.CrsBasis = ".prj sidecar";
						break;
					}
				}
			}
		}
		base.FormatName = $"text points ({Delimiter} separated, columns {string.Join(" ", array3.Select((TextColumn c) => c.ToString().ToLowerInvariant()))}{(flag2 ? ", header" : "")}{(_swapNote ? ", northing first" : "")})";
	}

	private static string EpsgInComment(string t)
	{
		return Regex.Match(t, "(EPSG\\s*[:=]\\s*\\d{4,6})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Value.Replace("=", ":").Replace(" ", "");
	}

	private static bool LooksLikeHeaderComment(string t)
	{
		string text = CleanName(t);
		if (text.Length == 0)
		{
			return false;
		}
		string[] array = text.Split(new char[4] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
		TextColumn value = default(TextColumn);
		bool flag = array.Length >= 3 && Names.TryGetValue(CleanName(array[0]), out value);
		if (flag)
		{
			bool flag2 = (uint)(value - 1) <= 1u;
			flag = flag2;
		}
		TextColumn value2 = default(TextColumn);
		bool flag3 = flag && Names.TryGetValue(CleanName(array[1]), out value2);
		if (flag3)
		{
			bool flag2 = (uint)(value2 - 1) <= 1u;
			flag3 = flag2;
		}
		return flag3;
	}

	private string FirstDataLine(int fromLine)
	{
		using BoundedLineReader boundedLineReader = new BoundedLineReader(new StreamReader(base.Path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true), base.Path);
		int num = 0;
		string text;
		while ((text = boundedLineReader.ReadLine()) != null)
		{
			num++;
			if (num >= fromLine)
			{
				string text2 = text.Trim();
				if (text2.Length != 0 && !text2.StartsWith("#") && !text2.StartsWith("//"))
				{
					return text2;
				}
			}
		}
		throw new TerraException(InputMessages.E802("no data lines after the header", System.IO.Path.GetFileName(base.Path)));
	}

	private static TextColumn ParseRole(string s)
	{
		s = s.Trim().ToLowerInvariant();
		bool flag;
		switch (s)
		{
		default:
			if (s.Length == 0)
			{
				goto case "skip";
			}
			goto case null;
		case "skip":
		case "-":
		case "ignore":
		case "_":
			flag = true;
			break;
		case null:
			flag = false;
			break;
		}
		if (flag)
		{
			return TextColumn.Skip;
		}
		if (Names.TryGetValue(s, out var value))
		{
			return value;
		}
		throw new TerraException(InputMessages.E802("unknown column role '" + s + "' (use x, y, z, intensity, class, r, g, b, returnnumber, numberofreturns or skip)", ""));
	}

	protected override void ScanCore(Sink sink, CancellationToken ct)
	{
		using BoundedLineReader boundedLineReader = new BoundedLineReader(new StreamReader(base.Path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, 1048576), base.Path);
		int num = 0;
		long num2 = 0L;
		int value = 0;
		string value2 = "";
		int num3 = Math.Max(Math.Max(_xi, _yi), Math.Max(_zi, Math.Max(_ii, Math.Max(_ci, Math.Max(_rni, _nri))))) + 1;
		string text;
		while ((text = boundedLineReader.ReadLine()) != null)
		{
			num++;
			if (num < _dataStartLine)
			{
				continue;
			}
			int i;
			for (i = 0; i < text.Length && (text[i] == ' ' || text[i] == '\t' || text[i] == '\r'); i++)
			{
			}
			if (i == text.Length || text[i] == '#' || (text[i] == '/' && i + 1 < text.Length && text[i + 1] == '/'))
			{
				continue;
			}
			string text2 = text.Trim();
			if (text2.Length <= 12 && long.TryParse(text2, NumberStyles.Integer, CultureInfo.InvariantCulture, out var _))
			{
				continue;
			}
			string[] array = Split(text2, _delim);
			if (array.Length < num3)
			{
				if (num2++ == 0L)
				{
					value = num;
					value2 = $"has {array.Length} column(s), {num3} expected";
				}
				continue;
			}
			if (!TryNum(array[_xi], _delim, out var v) | !TryNum(array[_yi], _delim, out var v2) | !TryNum(array[_zi], _delim, out var v3))
			{
				if (IsMissing(array[_xi]) || IsMissing(array[_yi]) || IsMissing(array[_zi]))
				{
					continue;
				}
				throw new TerraException(Messages.E101($"{base.Path}: line {num} is not numeric: '{((text2.Length > 60) ? text2.Substring(0, 60) : text2)}'"));
			}
			if (num2 > 0)
			{
				throw new TerraException(Messages.E101($"{base.Path}: line {value} {value2}, and points follow it"));
			}
			int cls = 0;
			int intensity = 0;
			int returnNumber = 1;
			int numberOfReturns = 1;
			if (_ci >= 0 && TryNum(array[_ci], _delim, out var v4))
			{
				cls = Math.Max(0, Math.Min(255, PointText.ToInt(v4)));
			}
			if (_ii >= 0 && TryNum(array[_ii], _delim, out var v5))
			{
				intensity = Math.Max(0, Math.Min(65535, PointText.ToInt(v5)));
			}
			if (_rni >= 0 && TryNum(array[_rni], _delim, out var v6))
			{
				returnNumber = PointText.ToInt(v6);
			}
			if (_nri >= 0 && TryNum(array[_nri], _delim, out var v7))
			{
				numberOfReturns = PointText.ToInt(v7);
			}
			if (sink(v, v2, v3, cls, returnNumber, numberOfReturns, intensity))
			{
				continue;
			}
			return;
		}
		if (num2 > 16)
		{
			throw new TerraException(Messages.E101(System.FormattableString.Invariant($"{base.Path}: {num2:N0} lines at the end are not points; the first, line {value}, {value2}")));
		}
	}

	private static bool IsMissing(string s)
	{
		s = s.Trim().Trim('"');
		if (s.Length != 0 && !s.Equals("nan", StringComparison.OrdinalIgnoreCase) && !s.Equals("-nan", StringComparison.OrdinalIgnoreCase) && !s.Equals("null", StringComparison.OrdinalIgnoreCase))
		{
			return s.Equals("na", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	public static bool LooksLikePoints(ReadOnlySpan<byte> head)
	{
		if (!XyzGridSource.LooksLikeXyz(head))
		{
			return LooksLikeWiderTable(head);
		}
		return true;
	}

	private static bool LooksLikeWiderTable(ReadOnlySpan<byte> head)
	{
		ReadOnlySpan<byte> readOnlySpan = head;
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			switch (readOnlySpan[i])
			{
			case 9:
			case 10:
			case 13:
			case 32:
			case 33:
			case 34:
			case 35:
			case 36:
			case 37:
			case 38:
			case 39:
			case 40:
			case 41:
			case 42:
			case 43:
			case 44:
			case 45:
			case 46:
			case 47:
			case 48:
			case 49:
			case 50:
			case 51:
			case 52:
			case 53:
			case 54:
			case 55:
			case 56:
			case 57:
			case 58:
			case 59:
			case 60:
			case 61:
			case 62:
			case 63:
			case 64:
			case 65:
			case 66:
			case 67:
			case 68:
			case 69:
			case 70:
			case 71:
			case 72:
			case 73:
			case 74:
			case 75:
			case 76:
			case 77:
			case 78:
			case 79:
			case 80:
			case 81:
			case 82:
			case 83:
			case 84:
			case 85:
			case 86:
			case 87:
			case 88:
			case 89:
			case 90:
			case 91:
			case 92:
			case 93:
			case 94:
			case 95:
			case 96:
			case 97:
			case 98:
			case 99:
			case 100:
			case 101:
			case 102:
			case 103:
			case 104:
			case 105:
			case 106:
			case 107:
			case 108:
			case 109:
			case 110:
			case 111:
			case 112:
			case 113:
			case 114:
			case 115:
			case 116:
			case 117:
			case 118:
			case 119:
			case 120:
			case 121:
			case 122:
			case 123:
			case 124:
			case 125:
			case 126:
			case 127:
				continue;
			}
			return false;
		}
		string[] array = Encoding.ASCII.GetString(head).Split('\n');
		int num;
		if (head.Length > 0)
		{
			if (head[head.Length - 1] == 10)
			{
				num = array.Length;
				goto IL_0088;
			}
		}
		num = array.Length - 1;
		goto IL_0088;
		IL_0088:
		int num2 = num;
		if (num2 <= 0 && head.Length < 400)
		{
			num2 = array.Length;
		}
		int num3 = 0;
		int num4 = 0;
		for (int j = 0; j < Math.Min(num2, 8); j++)
		{
			string text = array[j].Trim('\r', ' ');
			if (text.Length == 0 || text.StartsWith("#") || text.StartsWith("//"))
			{
				continue;
			}
			num4++;
			char c = XyzGridSource.DetectDelimiter(text);
			string[] array2 = Split(text, c);
			if (array2.Length != 1 || num4 != 1 || !long.TryParse(array2[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var _))
			{
				if (array2.Length >= 3 && TryNum(array2[0], c, out var v) && TryNum(array2[1], c, out v) && TryNum(array2[2], c, out v))
				{
					num3++;
				}
				else if (num4 != 1 || array2.Length < 3 || !array2.Take(3).All((string t) => t.Trim().Length > 0 && t.Trim().Any(char.IsLetter)))
				{
					return false;
				}
			}
		}
		return num3 >= 1;
	}
}
