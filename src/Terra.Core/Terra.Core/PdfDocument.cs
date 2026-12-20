using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Terra.Core;

public sealed class PdfDocument
{
	private abstract record Block;

	private sealed record Heading(string Text, int Level) : Block();

	private sealed record Para(string Text, bool Bold, bool Mono, double Size, (double r, double g, double b)? Color) : Block();

	private sealed record Badge(string Label, string Text, string Status) : Block();

	private sealed record Table(string[] Header, List<string[]> Rows, double[] Widths, int StatusColumn, bool MonoLastColumn) : Block();

	private sealed record Img(byte[] Rgb, int W, int H, double Width) : Block();

	private sealed record Space(double Height) : Block();

	private sealed record PageBreak : Block;

	private sealed class PageBuilder
	{
		public readonly StringBuilder Content = new StringBuilder();

		public readonly List<int> ImageIndexes = new List<int>();
	}

	public const double PageW = 595.28;

	public const double PageH = 841.89;

	private const double MarginL = 50.0;

	private const double MarginR = 50.0;

	private const double MarginTop = 62.0;

	private const double MarginBottom = 58.0;

	private readonly List<Block> _blocks = new List<Block>();

	private static readonly short[] HelvW = new short[95]
	{
		278, 278, 355, 556, 556, 889, 667, 191, 333, 333,
		389, 584, 278, 333, 278, 278, 556, 556, 556, 556,
		556, 556, 556, 556, 556, 556, 278, 278, 584, 584,
		584, 556, 1015, 667, 667, 722, 722, 667, 611, 778,
		722, 278, 500, 667, 556, 833, 722, 778, 667, 778,
		722, 667, 611, 722, 667, 944, 667, 667, 611, 278,
		278, 278, 469, 556, 333, 556, 556, 500, 556, 556,
		278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
		556, 556, 333, 500, 278, 556, 500, 722, 500, 500,
		500, 334, 260, 334, 584
	};

	private static readonly short[] HelvBW = new short[95]
	{
		278, 333, 474, 556, 556, 889, 722, 238, 333, 333,
		389, 584, 278, 333, 278, 278, 556, 556, 556, 556,
		556, 556, 556, 556, 556, 556, 333, 333, 584, 584,
		584, 611, 975, 722, 722, 722, 722, 667, 611, 778,
		722, 278, 556, 722, 611, 833, 722, 778, 667, 778,
		722, 667, 611, 722, 667, 944, 667, 667, 611, 333,
		278, 333, 584, 556, 333, 556, 611, 556, 611, 556,
		333, 611, 611, 278, 278, 556, 278, 889, 611, 611,
		611, 611, 389, 556, 333, 611, 556, 778, 556, 556,
		500, 389, 280, 389, 584
	};

	private const string AccentFrom = "ÀÁÂÃÄÅÇÈÉÊËÌÍÎÏÑÒÓÔÕÖÙÚÛÜÝàáâãäåçèéêëìíîïñòóôõöùúûüýÿ";

	private const string AccentTo = "AAAAAACEEEEIIIINOOOOOUUUUYaaaaaaceeeeiiiinooooouuuuyy";

	private static readonly Dictionary<string, (double r, double g, double b)> StatusColor = new Dictionary<string, (double, double, double)>(StringComparer.OrdinalIgnoreCase)
	{
		["PASS"] = (0.106, 0.498, 0.227),
		["VERIFIED"] = (0.106, 0.498, 0.227),
		["OK"] = (0.106, 0.498, 0.227),
		["FAIL"] = (0.702, 0.149, 0.118),
		["FAILED"] = (0.702, 0.149, 0.118),
		["FAILED VERIFICATION"] = (0.702, 0.149, 0.118),
		["BLOCK"] = (0.702, 0.149, 0.118),
		["WARN"] = (0.722, 0.396, 0.043),
		["NOT CHECKED"] = (0.722, 0.396, 0.043),
		["NA"] = (0.357, 0.396, 0.459),
		["INFO"] = (0.357, 0.396, 0.459)
	};

	public string Title { get; }

	public string HeaderText { get; set; }

	public string FooterText { get; set; }

	public string Author { get; set; } = "Terrain Builder";


	public DateTime CreatedUtc { get; set; } = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);


	public PdfDocument(string title, string headerText = "", string footerText = "")
	{
		Title = title;
		HeaderText = headerText;
		FooterText = footerText;
	}

	public PdfDocument AddHeading(string text, int level = 1)
	{
		_blocks.Add(new Heading(text, level));
		return this;
	}

	public PdfDocument AddParagraph(string text, bool bold = false, double size = 10.0)
	{
		_blocks.Add(new Para(text, bold, Mono: false, size, null));
		return this;
	}

	public PdfDocument AddMono(string text, double size = 8.5)
	{
		_blocks.Add(new Para(text, Bold: false, Mono: true, size, null));
		return this;
	}

	public PdfDocument AddSpace(double points)
	{
		_blocks.Add(new Space(points));
		return this;
	}

	public PdfDocument AddPageBreak()
	{
		_blocks.Add(new PageBreak());
		return this;
	}

	public PdfDocument AddBadgeLine(string label, string status, string text = "")
	{
		_blocks.Add(new Badge(label, text, status));
		return this;
	}

	public PdfDocument AddTable(string[] header, IEnumerable<string[]> rows, double[]? widths = null, int statusColumn = -1)
	{
		if (widths == null)
		{
			widths = Enumerable.Repeat(1.0, header.Length).ToArray();
		}
		_blocks.Add(new Table(header, rows.ToList(), widths, statusColumn, MonoLastColumn: false));
		return this;
	}

	public PdfDocument AddPng(byte[] png, double widthPoints)
	{
		var (rgb, w, h) = PngDecoder.Decode(png);
		_blocks.Add(new Img(rgb, w, h, widthPoints));
		return this;
	}

	private static byte[] WinAnsi(string s)
	{
		byte[] array = new byte[s.Length];
		byte[] array2;
		int num;
		byte b;
		for (int i = 0; i < s.Length; array2[num] = b, i++)
		{
			char c = s[i];
			array2 = array;
			num = i;
			if (c >= '\u00a0')
			{
				if (c <= 'ÿ')
				{
					b = (byte)c;
					continue;
				}
				switch (c)
				{
				case '€':
					b = 128;
					continue;
				case '‚':
					b = 130;
					continue;
				case 'ƒ':
					b = 131;
					continue;
				case '„':
					b = 132;
					continue;
				case '…':
					b = 133;
					continue;
				case '†':
					b = 134;
					continue;
				case '‡':
					b = 135;
					continue;
				case 'ˆ':
					b = 136;
					continue;
				case '‰':
					b = 137;
					continue;
				case 'Š':
					b = 138;
					continue;
				case '‹':
					b = 139;
					continue;
				case 'Œ':
					b = 140;
					continue;
				case 'Ž':
					b = 142;
					continue;
				case '‘':
					b = 145;
					continue;
				case '’':
					b = 146;
					continue;
				case '“':
					b = 147;
					continue;
				case '”':
					b = 148;
					continue;
				case '•':
					b = 149;
					continue;
				case '–':
					b = 150;
					continue;
				case '—':
					b = 151;
					continue;
				case '\u02dc':
					b = 152;
					continue;
				case '™':
					b = 153;
					continue;
				case 'š':
					b = 154;
					continue;
				case '›':
					b = 155;
					continue;
				case 'œ':
					b = 156;
					continue;
				case 'ž':
					b = 158;
					continue;
				case 'Ÿ':
					b = 159;
					continue;
				case '≤':
					b = 60;
					continue;
				case '≥':
					b = 62;
					continue;
				case '≈':
					b = 126;
					continue;
				case '−':
					b = 45;
					continue;
				}
			}
			else
			{
				if (c < ' ')
				{
					b = 32;
					continue;
				}
				if (c < '\u007f')
				{
					b = (byte)c;
					continue;
				}
			}
			b = 63;
		}
		return array;
	}

	public static double TextWidth(string s, double size, bool bold = false, bool mono = false)
	{
		if (mono)
		{
			return (double)s.Length * 0.6 * size;
		}
		short[] array = (bold ? HelvBW : HelvW);
		double num = 0.0;
		byte[] array2 = WinAnsi(s);
		foreach (byte b in array2)
		{
			if (b >= 32 && b <= 126)
			{
				num += (double)array[b - 32];
			}
			else if (b >= 192)
			{
				int num2 = "ÀÁÂÃÄÅÇÈÉÊËÌÍÎÏÑÒÓÔÕÖÙÚÛÜÝàáâãäåçèéêëìíîïñòóôõöùúûüýÿ".IndexOf((char)b);
				num += (double)((num2 >= 0) ? array["AAAAAACEEEEIIIINOOOOOUUUUYaaaaaaceeeeiiiinooooouuuuyy"[num2] - 32] : 556);
			}
			else
			{
				num += (double)((b == 149) ? 350 : 556);
			}
		}
		return num * size / 1000.0;
	}

	private static List<string> Wrap(string text, double width, double size, bool bold, bool mono)
	{
		List<string> list = new List<string>();
		string[] array = text.Replace("\r", "").Split('\n');
		foreach (string obj in array)
		{
			StringBuilder stringBuilder = new StringBuilder();
			string[] array2 = obj.Split(' ');
			for (int j = 0; j < array2.Length; j++)
			{
				string text2 = array2[j];
				while (TextWidth(text2, size, bold, mono) > width && text2.Length > 1)
				{
					if (stringBuilder.Length > 0)
					{
						list.Add(stringBuilder.ToString());
						stringBuilder.Clear();
					}
					int num = text2.Length;
					while (num > 1 && TextWidth(text2.Substring(0, num), size, bold, mono) > width)
					{
						num--;
					}
					list.Add(text2.Substring(0, num));
					string text3 = text2;
					int num2 = num;
					text2 = text3.Substring(num2, text3.Length - num2);
				}
				string text4 = ((stringBuilder.Length == 0) ? text2 : (stringBuilder?.ToString() + " " + text2));
				if (stringBuilder.Length > 0 && TextWidth(text4, size, bold, mono) > width)
				{
					list.Add(stringBuilder.ToString());
					stringBuilder.Clear();
					stringBuilder.Append(text2);
				}
				else
				{
					stringBuilder.Clear();
					stringBuilder.Append(text4);
				}
			}
			list.Add(stringBuilder.ToString());
		}
		return list;
	}

	private static (double r, double g, double b) ColorFor(string status)
	{
		if (!StatusColor.TryGetValue(status.Trim(), out (double, double, double) value))
		{
			return (r: 0.357, g: 0.396, b: 0.459);
		}
		return value;
	}

	private static string F(double v)
	{
		return v.ToString("0.###", CultureInfo.InvariantCulture);
	}

	private static void Text(StringBuilder sb, string font, double size, double x, double y, string text, (double r, double g, double b)? color = null)
	{
		if (color.HasValue)
		{
			(double, double, double) valueOrDefault = color.GetValueOrDefault();
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(6, 3, sb);
			handler.AppendFormatted(F(valueOrDefault.Item1));
			handler.AppendLiteral(" ");
			handler.AppendFormatted(F(valueOrDefault.Item2));
			handler.AppendLiteral(" ");
			handler.AppendFormatted(F(valueOrDefault.Item3));
			handler.AppendLiteral(" rg\n");
			sb.Append(ref handler);
		}
		else
		{
			sb.Append("0.1 0.13 0.22 rg\n");
		}
		sb.Append("BT /").Append(font).Append(' ')
			.Append(F(size))
			.Append(" Tf ")
			.Append(F(x))
			.Append(' ')
			.Append(F(y))
			.Append(" Td ");
		AppendString(sb, text);
		sb.Append(" Tj ET\n");
	}

	private static void AppendString(StringBuilder sb, string text)
	{
		sb.Append('(');
		byte[] array = WinAnsi(text);
		foreach (byte b in array)
		{
			switch (b)
			{
			case 40:
			case 41:
			case 92:
				sb.Append('\\').Append((char)b);
				break;
			default:
				sb.Append('\\').Append(Convert.ToString(b, 8).PadLeft(3, '0'));
				break;
			case 32:
			case 33:
			case 34:
			case 35:
			case 36:
			case 37:
			case 38:
			case 39:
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
				sb.Append((char)b);
				break;
			}
		}
		sb.Append(')');
	}

	private static void Rect(StringBuilder sb, double x, double y, double w, double h, (double r, double g, double b) fill)
	{
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(15, 7, sb);
		handler.AppendFormatted(F(fill.r));
		handler.AppendLiteral(" ");
		handler.AppendFormatted(F(fill.g));
		handler.AppendLiteral(" ");
		handler.AppendFormatted(F(fill.b));
		handler.AppendLiteral(" rg ");
		handler.AppendFormatted(F(x));
		handler.AppendLiteral(" ");
		handler.AppendFormatted(F(y));
		handler.AppendLiteral(" ");
		handler.AppendFormatted(F(w));
		handler.AppendLiteral(" ");
		handler.AppendFormatted(F(h));
		handler.AppendLiteral(" re f\n");
		sb.Append(ref handler);
	}

	private static void Line(StringBuilder sb, double x1, double y1, double x2, double y2, double gray = 0.78)
	{
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(19, 5, sb);
		handler.AppendFormatted(F(gray));
		handler.AppendLiteral(" G 0.5 w ");
		handler.AppendFormatted(F(x1));
		handler.AppendLiteral(" ");
		handler.AppendFormatted(F(y1));
		handler.AppendLiteral(" m ");
		handler.AppendFormatted(F(x2));
		handler.AppendLiteral(" ");
		handler.AppendFormatted(F(y2));
		handler.AppendLiteral(" l S\n");
		sb.Append(ref handler);
	}

	private static void BadgeShape(StringBuilder sb, double x, double yBase, string status, double size)
	{
		(double, double, double) fill = ColorFor(status);
		string text = status.ToUpperInvariant();
		double w = TextWidth(text, size, bold: true) + 8.0;
		double h = size + 5.0;
		Rect(sb, x, yBase - 3.0, w, h, fill);
		sb.Append("1 1 1 rg\nBT /F2 ").Append(F(size)).Append(" Tf ")
			.Append(F(x + 4.0))
			.Append(' ')
			.Append(F(yBase))
			.Append(" Td ");
		AppendString(sb, text);
		sb.Append(" Tj ET\n");
	}

	private static double BadgeWidth(string status, double size)
	{
		return TextWidth(status.ToUpperInvariant(), size, bold: true) + 8.0;
	}

	public byte[] ToBytes()
	{
		List<PageBuilder> pages = new List<PageBuilder>();
		List<Img> list = new List<Img>();
		PageBuilder pg = null;
		double y = 0.0;
		double textW = 495.28;
		NewPage();
		foreach (Block block in _blocks)
		{
			Table table;
			double[] cw;
			List<string>[] hdrLines;
			if (!(block is Space space))
			{
				if (!(block is PageBreak))
				{
					if (!(block is Heading heading))
					{
						if (!(block is Para para))
						{
							if (!(block is Badge badge))
							{
								if (!(block is Img img))
								{
									table = block as Table;
									if ((object)table == null)
									{
										continue;
									}
									double sum = table.Widths.Sum();
									cw = table.Widths.Select((double w) => w / sum * textW).ToArray();
									hdrLines = table.Header.Select((string h, int c) => Wrap(h, cw[c] - 7.0, 8.5, bold: true, mono: false)).ToArray();
									Header();
									int num = 0;
									foreach (string[] row in table.Rows)
									{
										List<string>[] array = new List<string>[table.Header.Length];
										int num2 = 1;
										for (int i = 0; i < table.Header.Length; i++)
										{
											string text = ((i < row.Length) ? row[i] : "");
											array[i] = ((i == table.StatusColumn) ? new List<string> { text } : Wrap(text, cw[i] - 7.0, 8.5, bold: false, mono: false));
											num2 = Math.Max(num2, array[i].Count);
										}
										double num3 = (double)num2 * 10.625 + 7.0;
										if (y - num3 < 58.0)
										{
											NewPage();
											Header();
										}
										y -= num3;
										if (num % 2 == 1)
										{
											Rect(pg.Content, 50.0, y, textW, num3, (r: 0.955, g: 0.965, b: 0.98));
										}
										double num4 = 50.0;
										for (int j = 0; j < table.Header.Length; j++)
										{
											if (j == table.StatusColumn)
											{
												BadgeShape(pg.Content, num4 + 3.5, y + num3 - 3.5 - 8.5, array[j][0], 8.0);
											}
											else
											{
												for (int k = 0; k < array[j].Count; k++)
												{
													Text(pg.Content, (table.Header.All((string h) => h.Length == 0) && j == 0) ? "F2" : "F1", 8.5, num4 + 3.5, y + num3 - 3.5 - 8.5 - (double)k * 10.625 + 1.0, array[j][k]);
												}
											}
											num4 += cw[j];
										}
										Line(pg.Content, 50.0, y, 50.0 + textW, y);
										num++;
									}
									y -= 8.0;
								}
								else
								{
									double num5 = Math.Min(img.Width, textW);
									double num6 = num5 * (double)img.H / (double)img.W;
									if (num6 > 721.89)
									{
										num6 = 721.89;
										num5 = num6 * (double)img.W / (double)img.H;
									}
									Need(num6 + 6.0);
									y -= num6;
									list.Add(img);
									int num7 = list.Count - 1;
									pg.ImageIndexes.Add(num7);
									StringBuilder content = pg.Content;
									StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(22, 5, content);
									handler.AppendLiteral("q ");
									handler.AppendFormatted(F(num5));
									handler.AppendLiteral(" 0 0 ");
									handler.AppendFormatted(F(num6));
									handler.AppendLiteral(" ");
									handler.AppendFormatted(F(50.0));
									handler.AppendLiteral(" ");
									handler.AppendFormatted(F(y));
									handler.AppendLiteral(" cm /Im");
									handler.AppendFormatted(num7);
									handler.AppendLiteral(" Do Q\n");
									content.Append(ref handler);
									y -= 8.0;
								}
								continue;
							}
							double size = 10.0;
							double num8 = 15.0;
							Need(num8 + 4.0);
							y -= num8;
							double num9 = 50.0;
							if (badge.Label.Length > 0)
							{
								Text(pg.Content, "F2", size, num9, y, badge.Label);
								num9 += TextWidth(badge.Label, size, bold: true) + 8.0;
							}
							BadgeShape(pg.Content, num9, y, badge.Status, 9.0);
							num9 += BadgeWidth(badge.Status, 9.0) + 8.0;
							if (badge.Text.Length > 0)
							{
								List<string> list2 = Wrap(badge.Text, 545.28 - num9, size, bold: false, mono: false);
								Text(pg.Content, "F1", size, num9, y, list2[0]);
								for (int l = 1; l < list2.Count; l++)
								{
									Need(num8);
									y -= num8;
									Text(pg.Content, "F1", size, num9, y, list2[l]);
								}
							}
							y -= 4.0;
							continue;
						}
						string font = (para.Mono ? "F3" : (para.Bold ? "F2" : "F1"));
						double num10 = para.Size * 1.28;
						foreach (string item in Wrap(para.Text, textW, para.Size, para.Bold, para.Mono))
						{
							Need(num10);
							y -= num10;
							Text(pg.Content, font, para.Size, 50.0, y, item, para.Color);
						}
						y -= 4.0;
						continue;
					}
					double num11 = heading.Level switch
					{
						0 => 20.0, 
						1 => 14.0, 
						2 => 11.5, 
						_ => 10.5, 
					};
					List<string> list3 = Wrap(heading.Text, textW, num11, bold: true, mono: false);
					Need((double)list3.Count * (num11 + 3.0) + 90.0);
					y -= ((heading.Level == 0) ? 4 : 10);
					foreach (string item2 in list3)
					{
						y -= num11 + 1.0;
						Text(pg.Content, "F2", num11, 50.0, y, item2, (0.102, 0.133, 0.22));
						y -= 2.0;
					}
					if (heading.Level <= 1)
					{
						Line(pg.Content, 50.0, y - 2.0, 545.28, y - 2.0, 0.6);
					}
					y -= 6.0;
				}
				else
				{
					NewPage();
				}
			}
			else
			{
				y -= space.Height;
			}
			void Header()
			{
				if (!table.Header.All((string h) => h.Length == 0))
				{
					double num12 = (double)hdrLines.Max((List<string> x) => x.Count) * 10.625 + 7.0;
					Need(num12 + 35.25);
					y -= num12;
					Rect(pg.Content, 50.0, y, textW, num12, (r: 0.102, g: 0.133, b: 0.22));
					double num13 = 50.0;
					for (int n = 0; n < table.Header.Length; n++)
					{
						for (int num14 = 0; num14 < hdrLines[n].Count; num14++)
						{
							Text(pg.Content, "F2", 8.5, num13 + 3.5, y + num12 - 3.5 - 8.5 - (double)num14 * 10.625 + 1.0, hdrLines[n][num14], (1.0, 1.0, 1.0));
						}
						num13 += cw[n];
					}
				}
			}
		}
		for (int m = 0; m < pages.Count; m++)
		{
			StringBuilder content2 = pages[m].Content;
			Text(content2, "F1", 8.0, 50.0, 805.89, (HeaderText.Length > 0) ? HeaderText : Title, (0.357, 0.396, 0.459));
			string text2 = CreatedUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			Text(content2, "F1", 8.0, 545.28 - TextWidth(text2, 8.0), 805.89, text2, (0.357, 0.396, 0.459));
			Line(content2, 50.0, 799.89, 545.28, 799.89, 0.6);
			Line(content2, 50.0, 42.0, 545.28, 42.0, 0.6);
			string text3 = $"Page {m + 1} of {pages.Count}";
			Text(content2, "F1", 8.0, 545.28 - TextWidth(text3, 8.0), 30.0, text3, (0.357, 0.396, 0.459));
			if (FooterText.Length > 0)
			{
				List<string> list4 = Wrap(FooterText, textW - 90.0, 8.0, bold: false, mono: false);
				Text(content2, "F1", 8.0, 50.0, 30.0, list4[0], (0.357, 0.396, 0.459));
			}
		}
		return Serialize(pages, list);
		void Need(double h)
		{
			if (pg == null || y - h < 58.0)
			{
				NewPage();
			}
		}
		void NewPage()
		{
			pg = new PageBuilder();
			pages.Add(pg);
			y = 779.89;
		}
	}

	private byte[] Serialize(List<PageBuilder> pages, List<Img> images)
	{
		List<byte[]> list = new List<byte[]>();
		int imgBase = 7;
		int pageBase = imgBase + images.Count;
		string value = string.Join(" ", from i in Enumerable.Range(0, pages.Count)
			select $"{pageBase + 2 * i} 0 R");
		list.Add(Str("<< /Type /Catalog /Pages 2 0 R /PageMode /UseNone >>"));
		list.Add(Str($"<< /Type /Pages /Kids [{value}] /Count {pages.Count} >>"));
		list.Add(Str("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));
		list.Add(Str("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>"));
		list.Add(Str("<< /Type /Font /Subtype /Type1 /BaseFont /Courier /Encoding /WinAnsiEncoding >>"));
		string value2 = "D:" + CreatedUtc.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + "Z";
		StringBuilder stringBuilder = new StringBuilder("<< /Title ");
		AppendString(stringBuilder, Title);
		stringBuilder.Append(" /Author ");
		AppendString(stringBuilder, Author);
		stringBuilder.Append(" /Creator (Terrain Builder PDF writer) /Producer (Terrain Builder) /CreationDate (").Append(value2).Append(") >>");
		list.Add(Str(stringBuilder.ToString()));
		foreach (Img image in images)
		{
			byte[] array = Deflate(image.Rgb);
			byte[] array2 = Str($"<< /Type /XObject /Subtype /Image /Width {image.W} /Height {image.H} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /Length {array.Length} >>\nstream\n");
			list.Add(Concat(array2, array, Str("\nendstream")));
		}
		for (int j = 0; j < pages.Count; j++)
		{
			string value3 = ((pages[j].ImageIndexes.Count == 0) ? "" : (" /XObject << " + string.Join(" ", pages[j].ImageIndexes.Select((int k) => $"/Im{k} {imgBase + k} 0 R")) + " >>"));
			list.Add(Str($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {F(595.28)} {F(841.89)}] /Resources << /Font << /F1 3 0 R /F2 4 0 R /F3 5 0 R >>{value3} >> /Contents {pageBase + 2 * j + 1} 0 R >>"));
			byte[] array3 = Deflate(Compat.Latin1.GetBytes(pages[j].Content.ToString()));
			list.Add(Concat(Str($"<< /Filter /FlateDecode /Length {array3.Length} >>\nstream\n"), array3, Str("\nendstream")));
		}
		MemoryStream ms = new MemoryStream();
		try
		{
			W(Str("%PDF-1.4\n%âãÏÓ\n"));
			long[] array4 = new long[list.Count];
			for (int l = 0; l < list.Count; l++)
			{
				array4[l] = ms.Position;
				W(Str($"{l + 1} 0 obj\n"));
				W(list[l]);
				W(Str("\nendobj\n"));
			}
			long position = ms.Position;
			StringBuilder stringBuilder2 = new StringBuilder($"xref\n0 {list.Count + 1}\n0000000000 65535 f \n");
			long[] array5 = array4;
			foreach (long num in array5)
			{
				stringBuilder2.Append(num.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
			}
			W(Str(stringBuilder2.ToString()));
			string value4 = Compat.ToHexString(Compat.Md5(ms.ToArray())).ToLowerInvariant();
			W(Str($"trailer\n<< /Size {list.Count + 1} /Root 1 0 R /Info 6 0 R /ID [<{value4}> <{value4}>] >>\nstartxref\n{position}\n%%EOF\n"));
			return ms.ToArray();
		}
		finally
		{
			if (ms != null)
			{
				((IDisposable)ms).Dispose();
			}
		}
		static byte[] Str(string s)
		{
			return Compat.Latin1.GetBytes(s);
		}
		void W(byte[] b)
		{
			ms.Write(b, 0, b.Length);
		}
	}

	public void Save(string path)
	{
		File.WriteAllBytes(path, ToBytes());
	}

	private static byte[] Concat(params byte[][] parts)
	{
		byte[] array = new byte[parts.Sum((byte[] p) => p.Length)];
		int num = 0;
		foreach (byte[] array2 in parts)
		{
			Buffer.BlockCopy(array2, 0, array, num, array2.Length);
			num += array2.Length;
		}
		return array;
	}

	private static byte[] Deflate(byte[] data)
	{
		using MemoryStream memoryStream = new MemoryStream();
		using (ZLibStream zLibStream = new ZLibStream(memoryStream, CompressionLevel.Optimal, leaveOpen: true))
		{
			zLibStream.Write(data, 0, data.Length);
		}
		return memoryStream.ToArray();
	}
}
