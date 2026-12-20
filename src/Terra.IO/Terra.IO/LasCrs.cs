using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Geodesy;

namespace Terra.IO;

/// <summary>
/// The coordinate system a LAS / LAZ / COPC file declares: its OGC WKT record (2112) and its GeoKey records (34735 to 34737).
/// A definition is recognised by what it is (<see cref="CrsIdentify"/>): an EPSG identifier when it has one, otherwise the registry entry that has the same projection, parameters, ellipsoid and unit
/// (an ESRI-style WKT without any identifier is the common case), otherwise the definition itself, kept as a custom coordinate system. Nothing is assumed from a country or a place name.
/// </summary>
public static class LasCrs
{
	public static (string Horizontal, string Vertical, string Basis) Parse(IReadOnlyList<LasVlr> vlrs)
	{
		string horizontal = "";
		string vertical = "";
		string basis = "";
		LasVlr wktRecord = vlrs.FirstOrDefault((LasVlr x) => x.UserId == "LASF_Projection" && x.RecordId == 2112);
		if (wktRecord != null)
		{
			string wkt = Encoding.UTF8.GetString(wktRecord.Data).TrimEnd('\0');
			string? projected = Segment(wkt, new string[2] { "PROJCRS[", "PROJCS[" });
			string? geographic = projected == null ? Segment(wkt, new string[5] { "GEOGCRS[", "GEOGCS[", "GEODCRS[", "GEODETICCRS[", "GEOGRAPHICCRS[" }) : null;
			string? vert = Segment(wkt, new string[3] { "VERTCRS[", "VERT_CS[", "VERTICALCRS[" });
			string? horizontalText = projected ?? geographic;
			if (horizontalText != null)
			{
				CrsIdentification? id = CrsIdentify.FromWkt(horizontalText);
				if (id != null)
				{
					horizontal = id.Crs;
					basis = "WKT record" + (id.Matched ? (id.Basis.StartsWith("its own identifier", StringComparison.Ordinal) ? "" : " (" + id.Basis + ")") : " (" + id.Basis + ")");
				}
			}
			if (vert != null)
			{
				CrsIdentification? vid = CrsIdentify.VerticalFromWkt(vert);
				if (vid != null)
				{
					vertical = vid.Crs;
				}
			}
		}
		LasVlr keys = vlrs.FirstOrDefault((LasVlr x) => x.UserId == "LASF_Projection" && x.RecordId == 34735);
		if (keys != null && keys.Data.Length >= 8)
		{
			GeoKeyDirectory directory = GeoKeyDirectory.Parse(Shorts(keys.Data), Doubles(vlrs.FirstOrDefault((LasVlr x) => x.UserId == "LASF_Projection" && x.RecordId == 34736)), Ascii(vlrs.FirstOrDefault((LasVlr x) => x.UserId == "LASF_Projection" && x.RecordId == 34737)));
			int projectedCode = directory.Short(3072, 0);
			if (horizontal.Length == 0 && projectedCode > 0 && projectedCode != GeoKeyCrs.UserDefined)
			{
				horizontal = "EPSG:" + projectedCode;
				basis = "GeoKeyDirectory";
			}
			else if (horizontal.Length == 0 && GeoKeyCrs.IsUserDefinedProjected(directory))
			{
				CrsIdentification? id = GeoKeyCrs.Identify(directory, directory.Text(1026), out string _);
				if (id != null)
				{
					horizontal = id.Crs;
					basis = "GeoKeyDirectory (" + id.Basis + ")";
				}
			}
			int verticalCode = directory.Short(4096, 0);
			if (vertical.Length == 0 && verticalCode > 0 && verticalCode != GeoKeyCrs.UserDefined)
			{
				vertical = "EPSG:" + verticalCode;
			}
		}
		return (Horizontal: horizontal, Vertical: vertical, Basis: basis);
	}

	private static List<long> Shorts(byte[] data)
	{
		List<long> list = new List<long>(data.Length / 2);
		for (int i = 0; i + 1 < data.Length; i += 2)
		{
			list.Add(BitConverter.ToUInt16(data, i));
		}
		return list;
	}

	private static List<double> Doubles(LasVlr? record)
	{
		List<double> list = new List<double>();
		if (record != null)
		{
			for (int i = 0; i + 7 < record.Data.Length; i += 8)
			{
				list.Add(BitConverter.ToDouble(record.Data, i));
			}
		}
		return list;
	}

	private static string Ascii(LasVlr? record)
	{
		return record == null ? "" : Encoding.ASCII.GetString(record.Data);
	}

	private static string? Segment(string w, string[] keys)
	{
		foreach (string text in keys)
		{
			int num = w.IndexOf(text, StringComparison.OrdinalIgnoreCase);
			if (num < 0)
			{
				continue;
			}
			int num2 = 0;
			for (int j = num + text.Length - 1; j < w.Length; j++)
			{
				if (w[j] == '[')
				{
					num2++;
				}
				else if (w[j] == ']' && --num2 == 0)
				{
					return w.Substring(num, j - num + 1);
				}
			}
		}
		return null;
	}
}
