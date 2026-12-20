using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;
using Terra.IO.Imaging;

namespace Terra.Audit;

public static class NodataMaskImage
{
	public static bool IsNodata(TileInfo t, int col, int row)
	{
		byte[] array = t.Stats?.NodataBits;
		if (array == null || col < 0 || row < 0 || col >= t.Grid.Cols || row >= t.Grid.Rows)
		{
			return false;
		}
		return FlatAreaLabeller.Bit(array, (long)row * (long)t.Grid.Cols + col);
	}

	public static (byte[] rgba, int width, int height) Render(TileInfo t, int factor = 1)
	{
		if (factor < 1)
		{
			throw new ArgumentOutOfRangeException("factor");
		}
		int num = (t.Grid.Cols + factor - 1) / factor;
		int num2 = (t.Grid.Rows + factor - 1) / factor;
		byte[] array = new byte[(long)num * (long)num2 * 4];
		for (long num3 = 3L; num3 < array.Length; num3 += 4)
		{
			array[num3] = byte.MaxValue;
		}
		byte[] array2 = t.Stats?.NodataBits;
		if (array2 != null)
		{
			for (int i = 0; i < t.Grid.Rows; i++)
			{
				for (int j = 0; j < t.Grid.Cols; j++)
				{
					if (FlatAreaLabeller.Bit(array2, (long)i * (long)t.Grid.Cols + j))
					{
						long num4 = ((long)(i / factor) * (long)num + j / factor) * 4;
						nint num5;
						nint num6;
						checked
						{
							num5 = (nint)num4;
							num6 = (nint)unchecked(num4 + 1);
						}
						byte b;
						array[num4 + 2] = (b = byte.MaxValue);
						array[num5] = (array[num6] = b);
					}
				}
			}
		}
		return (rgba: array, width: num, height: num2);
	}

	public static byte[] ToPng(TileInfo t, int factor = 1)
	{
		var (rgba, w, h) = Render(t, factor);
		return PngEncoder.Encode(rgba, w, h, alpha: false, new(string, string)[2]
		{
			("Software", "Terrain Builder"),
			("Comment", $"nodata mask of {t.Name}: white = nodata, black = data; {t.Stats?.NodataCount ?? 0} nodes; one pixel per node, row 0 north")
		});
	}

	public static string WorldFile(TileInfo t, int factor = 1)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		GridInfo grid = t.Grid;
		double num = Math.Abs(grid.Dx) * (double)factor;
		double num2 = Math.Abs(grid.Dy) * (double)factor;
		double num3 = grid.X0 + (double)(factor - 1) * Math.Abs(grid.Dx) / 2.0;
		double num4 = grid.Y0 - (double)(factor - 1) * Math.Abs(grid.Dy) / 2.0;
		return string.Join("\n", num.ToString("R", invariantCulture), "0", "0", (-num2).ToString("R", invariantCulture), num3.ToString("R", invariantCulture), num4.ToString("R", invariantCulture)) + "\n";
	}

	internal static string JsonString(string s)
	{
		StringBuilder stringBuilder = new StringBuilder("\"");
		foreach (char c in s)
		{
			switch (c)
			{
			case '"':
				stringBuilder.Append("\\\"");
				continue;
			case '\\':
				stringBuilder.Append("\\\\");
				continue;
			case '\n':
				stringBuilder.Append("\\n");
				continue;
			case '\r':
				stringBuilder.Append("\\r");
				continue;
			case '\t':
				stringBuilder.Append("\\t");
				continue;
			}
			if (c < ' ')
			{
				StringBuilder stringBuilder2 = stringBuilder.Append("\\u");
				int num = c;
				stringBuilder2.Append(num.ToString("x4", CultureInfo.InvariantCulture));
			}
			else
			{
				stringBuilder.Append(c);
			}
		}
		return stringBuilder.Append('"').ToString();
	}

	public static string Summary(TileInfo t)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		TileStats stats = t.Stats;
		(int, int, int, int)? tuple = stats?.NodataBox;
		GridInfo grid = t.Grid;
		StringBuilder stringBuilder = new StringBuilder("{");
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		stringBuilder3.Append($"\"tile\":{JsonString(t.Name)},\"cols\":{grid.Cols},\"rows\":{grid.Rows},\"x0\":{grid.X0.ToString("R", invariantCulture)},\"y0\":{grid.Y0.ToString("R", invariantCulture)},\"step\":{grid.Step.ToString("R", invariantCulture)},\"nodata\":{(stats?.NodataCount ?? 0)},\"percent\":{((((grid.NodeCount > 0) ? (100.0 * (double)(stats?.NodataCount ?? 0) / (double)grid.NodeCount) : 0.0).ToString("R", invariantCulture)))}");
		if (tuple.HasValue)
		{
			(int, int, int, int) valueOrDefault = tuple.GetValueOrDefault();
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			stringBuilder4.Append($",\"box\":{{\"col0\":{valueOrDefault.Item1},\"row0\":{valueOrDefault.Item2},\"col1\":{valueOrDefault.Item3},\"row1\":{valueOrDefault.Item4}}}");
		}
		return stringBuilder.Append("}").ToString();
	}

	public static List<string> Write(AuditReport report, string dir, bool allTiles = false, int factor = 1)
	{
		Directory.CreateDirectory(dir);
		List<string> list = new List<string>();
		foreach (TileInfo item in report.Tiles.Where((TileInfo t) => t.LoadError == null && t.Stats != null && (allTiles || t.Stats.NodataCount > 0)))
		{
			string text = Path.Combine(dir, Path.GetFileNameWithoutExtension(item.Name) + "_nodata_mask");
			File.WriteAllBytes(text + ".png", ToPng(item, factor));
			File.WriteAllText(text + ".pgw", WorldFile(item, factor));
			File.WriteAllText(text + ".json", Summary(item) + "\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			list.Add(text + ".png");
		}
		return list;
	}
}
