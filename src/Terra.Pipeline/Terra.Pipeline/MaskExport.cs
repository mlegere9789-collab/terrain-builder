using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Terra.Core;
using Terra.IO;

namespace Terra.Pipeline;

public static class MaskExport
{
	public static void WriteMaskGeoTiff(string path, GridInfo g, GridWindow win, bool[] mask, string? credit = null)
	{
		if (mask.Length != win.Count)
		{
			throw new ArgumentException("mask size does not match the window");
		}
		float[] array = new float[mask.Length];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = (mask[i] ? 1f : 0f);
		}
		GridInfo info = new GridInfo(g.X(win.Col0), g.Y(win.Row0), g.Dx, g.Dy, win.Cols, win.Rows, g.NoData, g.Horizontal, g.Vertical);
		GeoTiffWriter.Write(path, new ArraySource(info, array), info.Full, pixelIsArea: true, 0, credit);
	}

	public static void WriteObjWithGroups(string path, MeshData m, string header, bool[]? filledFace, bool[]? waterFace, string filledName = "filled", string waterName = "water")
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		using StreamWriter streamWriter = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
		{
			NewLine = "\n"
		};
		if (header.Length > 0)
		{
			string[] array = header.Split('\n');
			foreach (string text in array)
			{
				streamWriter.WriteLine("# " + text);
			}
		}
		streamWriter.WriteLine("# face groups: terrain = measured data; " + filledName + " = faces touching nodes that are NOT source data (filled); " + waterName + " = faces touching detected water");
		for (int j = 0; j < m.Vertices.Length; j += 3)
		{
			streamWriter.WriteLine($"v {m.Vertices[j].ToString("R", invariantCulture)} {m.Vertices[j + 1].ToString("R", invariantCulture)} {m.Vertices[j + 2].ToString("R", invariantCulture)}");
		}
		string text2 = "";
		for (int k = 0; k < m.Triangles.Length / 3; k++)
		{
			string text3 = ((filledFace != null && filledFace[k]) ? filledName : ((waterFace != null && waterFace[k]) ? waterName : "terrain"));
			if (text3 != text2)
			{
				streamWriter.WriteLine("g " + text3);
				text2 = text3;
			}
			streamWriter.WriteLine($"f {m.Triangles[3 * k] + 1} {m.Triangles[3 * k + 1] + 1} {m.Triangles[3 * k + 2] + 1}");
		}
	}

	public static Dictionary<string, List<int>> ReadObjGroups(string path)
	{
		Dictionary<string, List<int>> dictionary = new Dictionary<string, List<int>>();
		string key = "default";
		int num = 0;
		foreach (string item in File.ReadLines(path))
		{
			if (item.StartsWith("g "))
			{
				string text = item;
				key = text.Substring(2, text.Length - 2).Trim();
			}
			else if (item.StartsWith("f "))
			{
				if (!dictionary.TryGetValue(key, out var value))
				{
					value = (dictionary[key] = new List<int>());
				}
				value.Add(num++);
			}
		}
		return dictionary;
	}
}
