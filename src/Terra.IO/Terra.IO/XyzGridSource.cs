using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.IO;

public sealed class XyzGridSource : IElevationSource
{
	public const string NotLatticeKey = "terra.notALattice";

	private readonly float[] _z;

	public GridInfo Info { get; }

	public SourceProvenance Provenance { get; }

	public XyzReport Report { get; }

	public static bool IsNotLattice(TerraException e)
	{
		return e.Data.Contains("terra.notALattice");
	}

	private static TerraException NotLattice(Msg m)
	{
		TerraException ex = new TerraException(m);
		ex.Data["terra.notALattice"] = true;
		return ex;
	}

	private static bool TryNum(string t, char delim, out double v)
	{
		t = t.Trim();
		if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
		{
			return Compat.IsFinite(v);
		}
		if (delim != ',' && t.Contains(',') && double.TryParse(t.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
		{
			return Compat.IsFinite(v);
		}
		v = 0.0;
		return false;
	}

	public static char DetectDelimiter(string line)
	{
		if (line.Contains(';'))
		{
			return ';';
		}
		if (line.Contains('\t'))
		{
			return '\t';
		}
		if (line.Contains(','))
		{
			if (line.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length < 3 || line.Contains(", "))
			{
				return ',';
			}
			return ' ';
		}
		return ' ';
	}

	private static string[] Split(string line, char d)
	{
		if (d != ' ')
		{
			return line.Split(d);
		}
		return line.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
	}

	public static bool LooksLikeXyz(ReadOnlySpan<byte> head)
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
		for (int j = 0; j < Math.Min(num2, 6); j++)
		{
			string text = array[j].Trim('\r', ' ');
			if (text.Length != 0 && !text.StartsWith("#") && !text.StartsWith("//"))
			{
				num4++;
				char c = DetectDelimiter(text);
				string[] array2 = Split(text, c);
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

	public XyzGridSource(string path, XyzOptions? opt = null)
	{
		string path2 = path;
		XyzOptions opt2 = opt;
		char delim;
		bool hasHeader;
		int lineNo;
		string[] header;
		try
		{
			if (opt2 == null)
			{
				opt2 = new XyzOptions();
			}
			delim = opt2.Delimiter.GetValueOrDefault();
			hasHeader = false;
			string text = opt2.ColumnOrder.ToLowerInvariant();
			double minx = double.MaxValue;
			double num = double.MinValue;
			double num2 = double.MaxValue;
			double maxy = double.MinValue;
			double stepX = double.MaxValue;
			double stepY = double.MaxValue;
			long i = 0L;
			lineNo = 0;
			double prevA = 0.0;
			double prevB = 0.0;
			long xChanges = 0L;
			long yChanges = 0L;
			int xDir = 0;
			int yDir = 0;
			header = null;
			double c1min = double.MaxValue;
			double c1max = double.MinValue;
			double c2min = double.MaxValue;
			double c2max = double.MinValue;
			new List<(double, double, double)>();
			Scan(delegate(double a, double b, double z, int ln)
			{
				if (i == 0L)
				{
					prevA = a;
					prevB = b;
				}
				else
				{
					if (a != prevA)
					{
						xChanges++;
						xDir = ((a > prevA) ? 1 : (-1));
						double num21 = Math.Abs(a - prevA);
						if (num21 > 1E-06 && num21 < stepX)
						{
							stepX = num21;
						}
					}
					if (b != prevB)
					{
						yChanges++;
						yDir = ((b > prevB) ? 1 : (-1));
						double num22 = Math.Abs(b - prevB);
						if (num22 > 1E-06 && num22 < stepY)
						{
							stepY = num22;
						}
					}
					prevA = a;
					prevB = b;
				}
				c1min = Math.Min(c1min, a);
				c1max = Math.Max(c1max, a);
				c2min = Math.Min(c2min, b);
				c2max = Math.Max(c2max, b);
				i++;
			});
			if (i < 4)
			{
				throw NotLattice(Messages.E101($"{path2}: {i} data point(s), a lattice needs at least 4"));
			}
			bool flag2;
			bool flag3;
			if (text == "auto")
			{
				string text2 = ((header != null) ? header[0].Trim().ToLowerInvariant() : "");
				string text3 = ((header != null) ? header[1].Trim().ToLowerInvariant() : "");
				bool flag;
				switch (text2)
				{
				case "y":
				case "northing":
				case "north":
				case "lat":
				case "latitude":
				case "n":
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				flag2 = flag;
				if (flag2)
				{
					if (text3 != null)
					{
						switch (text3.Length)
						{
						case 1:
						{
							char c = text3[0];
							if (c != 'e' && c != 'x')
							{
								break;
							}
							goto IL_032a;
						}
						case 3:
						{
							char c = text3[1];
							if (c != 'n')
							{
								if (c != 'o' || !(text3 == "lon"))
								{
									break;
								}
							}
							else if (!(text3 == "lng"))
							{
								break;
							}
							goto IL_032a;
						}
						case 7:
							if (!(text3 == "easting"))
							{
								break;
							}
							goto IL_032a;
						case 4:
							if (!(text3 == "east"))
							{
								break;
							}
							goto IL_032a;
						case 9:
							{
								if (!(text3 == "longitude"))
								{
									break;
								}
								goto IL_032a;
							}
							IL_032a:
							flag3 = true;
							goto IL_0332;
						}
					}
					flag3 = false;
					goto IL_0332;
				}
				goto IL_0336;
			}
			goto IL_0396;
			IL_0396:
			if (text != "xyz" && text != "yxz")
			{
				throw new TerraException(Messages.E101(path2 + ": unknown column order '" + opt2.ColumnOrder + "'"));
			}
			bool swap = text == "yxz";
			if (swap)
			{
				double num3 = c2min;
				double num4 = c1min;
				c2min = num4;
				c1min = num3;
				num4 = c2max;
				num3 = c1max;
				c2max = num3;
				c1max = num4;
				num3 = stepY;
				num4 = stepX;
				stepY = num4;
				stepX = num3;
				long num5 = yChanges;
				long num6 = xChanges;
				yChanges = num6;
				xChanges = num5;
				int num7 = yDir;
				int num8 = xDir;
				yDir = num8;
				xDir = num7;
			}
			minx = c1min;
			num = c1max;
			num2 = c2min;
			maxy = c2max;
			double step = opt2.Step.GetValueOrDefault();
			if (step <= 0.0)
			{
				bool flag4 = stepX < double.MaxValue;
				bool flag5 = stepY < double.MaxValue;
				if (!flag4 && !flag5)
				{
					throw NotLattice(Messages.E101(path2 + ": all points share one coordinate pair, no lattice"));
				}
				if (flag4 && flag5 && Math.Abs(stepX - stepY) > opt2.Tolerance * Math.Min(stepX, stepY))
				{
					double num9 = Math.Min(stepX, stepY);
					double num10 = Math.Max(stepX, stepY) / num9;
					if (Math.Abs(num10 - Math.Round(num10)) > opt2.Tolerance * num10)
					{
						throw new TerraException(Messages.E110(System.FormattableString.Invariant($"a lattice with different steps in x ({stepX:G6}) and y ({stepY:G6}); the pipeline needs square cells; scattered points are not a lattice, use the point-cloud TIN"), path2));
					}
					step = num9;
				}
				else
				{
					step = ((flag4 && flag5) ? Math.Min(stepX, stepY) : (flag4 ? stepX : stepY));
				}
			}
			double extX = num - minx;
			double extY = maxy - num2;
			long cols = (long)Math.Round(extX / step) + 1;
			long num11 = (long)Math.Round(extY / step) + 1;
			if (cols < 2 || num11 < 2)
			{
				throw NotLattice(Messages.E101(path2 + ": a lattice needs at least 2 x 2 nodes"));
			}
			if ((double)i / (double)(cols * num11) < opt2.MinFill)
			{
				throw NotLattice(Messages.E101(System.FormattableString.Invariant($"{path2}: {i:N0} points fill only {100.0 * (double)i / (double)(cols * num11):F1}% of the {cols} x {num11} lattice with step {step:G6}: scattered points, not a lattice (use the point-cloud TIN)")));
			}
			if (cols * num11 > 400000000)
			{
				throw new TerraException(Messages.E110(System.FormattableString.Invariant($"an XYZ lattice of {cols * num11:N0} nodes"), path2));
			}
			float[] z2 = new float[cols * num11];
			Compat.Fill(z2, opt2.NoData);
			BitArray filled = new BitArray((int)(cols * num11));
			long dup = 0L;
			double tol = Math.Max(opt2.Tolerance * step, 1E-09);
			header = null;
			i = 0L;
			delim = opt2.Delimiter.GetValueOrDefault();
			hasHeader = false;
			long xUp = 0L;
			long xDown = 0L;
			long yUp = 0L;
			long yDown = 0L;
			double px = double.NaN;
			double py = double.NaN;
			Scan(delegate(double a, double b, double zz, int ln)
			{
				double num13 = (swap ? b : a);
				double num14 = (swap ? a : b);
				if (!double.IsNaN(px))
				{
					if (num13 != px && Math.Abs(num13 - px) < 0.5 * extX)
					{
						if (num13 > px)
						{
							xUp++;
						}
						else
						{
							xDown++;
						}
					}
					if (num14 != py && Math.Abs(num14 - py) < 0.5 * extY)
					{
						if (num14 > py)
						{
							yUp++;
						}
						else
						{
							yDown++;
						}
					}
				}
				px = num13;
				py = num14;
				double num15 = (num13 - minx) / step;
				double num16 = (maxy - num14) / step;
				long num17 = (long)Math.Round(num15);
				long num18 = (long)Math.Round(num16);
				if (Math.Abs(num15 - (double)num17) * step > tol || Math.Abs(num16 - (double)num18) * step > tol)
				{
					throw NotLattice(Messages.E101(System.FormattableString.Invariant($"{path2}: line {ln} (x={num13:G10}, y={num14:G10}) is {Math.Max(Math.Abs(num15 - (double)num17), Math.Abs(num16 - (double)num18)) * step:G3} from the nearest node of the lattice with step {step:G6}: not a regular lattice")));
				}
				long num19 = num18 * cols + num17;
				float num20 = (float)zz;
				if (filled[(int)num19])
				{
					if (z2[num19] != num20 && (!float.IsNaN(z2[num19]) || !float.IsNaN(num20)))
					{
						throw new TerraException(Messages.E101(System.FormattableString.Invariant($"{path2}: line {ln} repeats node ({num13:G10}, {num14:G10}) with a different height ({z2[num19]} and {num20})")));
					}
					dup++;
				}
				else
				{
					filled[(int)num19] = true;
					z2[num19] = ((float.IsNaN(num20) || float.IsInfinity(num20)) ? opt2.NoData : num20);
					i++;
				}
			});
			Info = new GridInfo(minx, maxy, step, -step, (int)cols, (int)num11, opt2.NoData, opt2.Horizontal, opt2.Vertical);
			_z = z2;
			Provenance = new SourceProvenance(new string[1] { path2 }, new string[1] { Hashing.Sha256File(path2) }, new Dictionary<string, string>());
			Report = new XyzReport((delim == '\0') ? ' ' : delim, text, step, (int)cols, (int)num11, i, cols * num11 - i, dup, hasHeader, (xChanges >= yChanges) ? "x" : "y", xDown > xUp, yDown > yUp);
			return;
			IL_0332:
			flag2 = flag3;
			goto IL_0336;
			IL_0336:
			bool num12 = flag2;
			bool flag6 = c1min >= 5900000.0 && c1max <= 7300000.0 && c2min >= 0.0 && c2max <= 1400000.0;
			text = ((num12 || flag6) ? "yxz" : "xyz");
			goto IL_0396;
		}
		catch (Exception ex) when (!ReaderGuard.IsPassThrough(ex))
		{
			throw new TerraException(ReaderGuard.Describe("XYZ point grid", path2, ex));
		}
		void Scan(Action<double, double, double, int> sink)
		{
			using StreamReader streamReader = new StreamReader(path2, Encoding.ASCII);
			lineNo = 0;
			bool flag7 = true;
			string text4;
			while ((text4 = streamReader.ReadLine()) != null)
			{
				lineNo++;
				string text5 = text4.Trim();
				if (text5.Length != 0 && !text5.StartsWith("#") && !text5.StartsWith("//"))
				{
					if (delim == '\0')
					{
						delim = DetectDelimiter(text5);
					}
					string[] array = Split(text5, delim);
					if (array.Length < 3)
					{
						throw new TerraException(Messages.E101($"{path2}: line {lineNo} has {array.Length} column(s), 3 expected"));
					}
					if (!TryNum(array[0], delim, out var v) | !TryNum(array[1], delim, out var v2) | !TryNum(array[2], delim, out var v3))
					{
						if (!flag7 || header != null)
						{
							throw new TerraException(Messages.E101($"{path2}: line {lineNo} is not numeric: '{((text5.Length > 60) ? text5.Substring(0, 60) : text5)}'"));
						}
						header = array;
						hasHeader = true;
						flag7 = false;
					}
					else
					{
						flag7 = false;
						sink(v, v2, v3, lineNo);
					}
				}
			}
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
		if (dest.Length < w.Count)
		{
			throw new ArgumentException("destination too small");
		}
		dest.Slice(0, (int)w.Count).Fill(Info.NoData);
		GridWindow gridWindow = w.Intersect(Info.Full);
		if (!gridWindow.IsEmpty)
		{
			for (int i = gridWindow.Row0; i < gridWindow.Row1; i++)
			{
				_z.AsSpan(i * Info.Cols + gridWindow.Col0, gridWindow.Cols).CopyTo(dest.Slice((i - w.Row0) * w.Cols + (gridWindow.Col0 - w.Col0), gridWindow.Cols));
			}
		}
	}
}
