using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Core;

namespace Terra.City;

/// <summary>
/// Reads and writes the city model in its own JSON format ("terra-city", schema 1). The text is deterministic: the same model always
/// gives the same bytes, so a model can be hashed, diffed and stored in a Rhino document.
/// </summary>
public static class CityModelIo
{
	public const string Format = "terra-city";

	private static string R(double v)
	{
		return v.ToString("R", CultureInfo.InvariantCulture);
	}

	private static void Str(StringBuilder sb, string s)
	{
		sb.Append('"');
		foreach (char ch in s ?? "")
		{
			switch (ch)
			{
			case '"':
				sb.Append("\\\"");
				break;
			case '\\':
				sb.Append("\\\\");
				break;
			case '\n':
				sb.Append("\\n");
				break;
			case '\r':
				sb.Append("\\r");
				break;
			case '\t':
				sb.Append("\\t");
				break;
			default:
				if (ch < ' ')
				{
					sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
				}
				else
				{
					sb.Append(ch);
				}
				break;
			}
		}
		sb.Append('"');
	}

	private static void Ring(StringBuilder sb, Pt[] ring)
	{
		sb.Append('[');
		for (int i = 0; i < ring.Length; i++)
		{
			if (i > 0)
			{
				sb.Append(',');
			}
			sb.Append('[').Append(R(ring[i].X)).Append(',').Append(R(ring[i].Y)).Append(']');
		}
		sb.Append(']');
	}

	public static string ToJson(CityModel m)
	{
		StringBuilder sb = new StringBuilder();
		sb.Append("{\"format\":\"").Append(Format).Append("\",\"schema\":").Append(m.Schema.ToString(CultureInfo.InvariantCulture));
		sb.Append(",\"name\":");
		Str(sb, m.Name);
		sb.Append(",\"crs\":");
		Str(sb, m.Crs);
		sb.Append(",\"verticalCrs\":");
		Str(sb, m.VerticalCrs);
		sb.Append(",\"horizontalToMetre\":").Append(R(m.HorizontalToMetre));
		sb.Append(",\"verticalToMetre\":").Append(R(m.VerticalToMetre));
		sb.Append(",\"origin\":[").Append(R(m.OriginX)).Append(',').Append(R(m.OriginY)).Append(',').Append(R(m.OriginZ)).Append(']');
		sb.Append(",\"credit\":");
		Str(sb, m.Credit);
		sb.Append(",\"licence\":");
		Str(sb, m.Licence);
		sb.Append(",\"generator\":");
		Str(sb, m.Generator);
		sb.Append(",\"objects\":[");
		bool first = true;
		foreach (CityObject o in m.Objects)
		{
			if (!first)
			{
				sb.Append(',');
			}
			first = false;
			sb.Append("{\"id\":");
			Str(sb, o.Id);
			sb.Append(",\"kind\":\"").Append(o.Kind.ToString()).Append("\",\"name\":");
			Str(sb, o.Name);
			sb.Append(",\"outer\":");
			Ring(sb, o.Footprint.Outer);
			sb.Append(",\"holes\":[");
			for (int h = 0; h < o.Footprint.Holes.Count; h++)
			{
				if (h > 0)
				{
					sb.Append(',');
				}
				Ring(sb, o.Footprint.Holes[h]);
			}
			sb.Append(']');
			if (o.Line.Length > 0)
			{
				sb.Append(",\"line\":");
				Ring(sb, o.Line);
			}
			sb.Append(",\"thickness\":").Append(R(o.Thickness));
			sb.Append(",\"baseZ\":").Append(R(o.BaseZ));
			sb.Append(",\"roof\":{\"type\":\"").Append(o.Roof.Type.ToString()).Append("\",\"source\":");
			Str(sb, o.Roof.Source);
			sb.Append(",\"fitRms\":").Append(R(o.Roof.FitRms)).Append(",\"coverage\":").Append(R(o.Roof.Coverage)).Append(",\"planes\":[");
			for (int p = 0; p < o.Roof.Planes.Count; p++)
			{
				if (p > 0)
				{
					sb.Append(',');
				}
				Plane3 pl = o.Roof.Planes[p];
				sb.Append('[').Append(R(pl.A)).Append(',').Append(R(pl.B)).Append(',').Append(R(pl.C)).Append(']');
			}
			sb.Append("]}");
			sb.Append(",\"lod\":").Append(o.Lod.ToString(CultureInfo.InvariantCulture));
			sb.Append(",\"confidence\":").Append(R(o.Confidence));
			sb.Append(",\"points\":").Append(o.PointCount.ToString(CultureInfo.InvariantCulture));
			sb.Append(",\"fingerprint\":");
			Str(sb, o.Fingerprint);
			sb.Append(",\"edited\":[").Append(o.EditedFootprint ? "true" : "false").Append(',').Append(o.EditedHeight ? "true" : "false").Append(',').Append(o.EditedRoof ? "true" : "false").Append(']');
			sb.Append(",\"locked\":").Append(o.Locked ? "true" : "false");
			sb.Append(",\"warnings\":[");
			for (int w = 0; w < o.Warnings.Count; w++)
			{
				if (w > 0)
				{
					sb.Append(',');
				}
				Str(sb, o.Warnings[w]);
			}
			sb.Append("],\"attributes\":{");
			bool fa = true;
			foreach (KeyValuePair<string, string> kv in o.Attributes)
			{
				if (!fa)
				{
					sb.Append(',');
				}
				fa = false;
				Str(sb, kv.Key);
				sb.Append(':');
				Str(sb, kv.Value);
			}
			sb.Append("}}");
		}
		sb.Append("]}");
		return sb.ToString();
	}

	public static CityModel FromJson(string json)
	{
		try
		{
			using (JsonDocument doc = JsonDocument.Parse(json))
			{
				JsonElement root = doc.RootElement;
				if (!root.TryGetProperty("format", out JsonElement fmt) || fmt.GetString() != Format)
				{
					throw new FormatException("not a terra-city file");
				}
				CityModel m = new CityModel
				{
					Schema = root.GetProperty("schema").GetInt32(),
					Name = root.GetProperty("name").GetString(),
					Crs = root.GetProperty("crs").GetString(),
					VerticalCrs = root.GetProperty("verticalCrs").GetString(),
					HorizontalToMetre = root.GetProperty("horizontalToMetre").GetDouble(),
					VerticalToMetre = root.GetProperty("verticalToMetre").GetDouble(),
					Credit = root.GetProperty("credit").GetString(),
					Licence = root.GetProperty("licence").GetString(),
					Generator = root.GetProperty("generator").GetString()
				};
				if (m.Schema > 1)
				{
					throw new FormatException("schema " + m.Schema.ToString(CultureInfo.InvariantCulture) + " is newer than this program");
				}
				JsonElement org = root.GetProperty("origin");
				m.OriginX = org[0].GetDouble();
				m.OriginY = org[1].GetDouble();
				m.OriginZ = org[2].GetDouble();
				foreach (JsonElement e in root.GetProperty("objects").EnumerateArray())
				{
					CityObject o = new CityObject
					{
						Id = e.GetProperty("id").GetString(),
						Kind = (CityKind)Enum.Parse(typeof(CityKind), e.GetProperty("kind").GetString()),
						Name = e.GetProperty("name").GetString(),
						Thickness = e.GetProperty("thickness").GetDouble(),
						BaseZ = e.GetProperty("baseZ").GetDouble(),
						Lod = e.GetProperty("lod").GetInt32(),
						Confidence = e.GetProperty("confidence").GetDouble(),
						PointCount = e.GetProperty("points").GetInt32(),
						Fingerprint = e.GetProperty("fingerprint").GetString(),
						Locked = e.GetProperty("locked").GetBoolean()
					};
					o.Footprint = new Polygon
					{
						Outer = ReadRing(e.GetProperty("outer"))
					};
					foreach (JsonElement h in e.GetProperty("holes").EnumerateArray())
					{
						o.Footprint.Holes.Add(ReadRing(h));
					}
					if (e.TryGetProperty("line", out JsonElement ln))
					{
						o.Line = ReadRing(ln);
					}
					JsonElement roof = e.GetProperty("roof");
					o.Roof = new RoofSpec
					{
						Type = (RoofType)Enum.Parse(typeof(RoofType), roof.GetProperty("type").GetString()),
						Source = roof.GetProperty("source").GetString(),
						FitRms = roof.GetProperty("fitRms").GetDouble(),
						Coverage = roof.GetProperty("coverage").GetDouble()
					};
					foreach (JsonElement pl in roof.GetProperty("planes").EnumerateArray())
					{
						o.Roof.Planes.Add(new Plane3(pl[0].GetDouble(), pl[1].GetDouble(), pl[2].GetDouble()));
					}
					JsonElement ed = e.GetProperty("edited");
					o.EditedFootprint = ed[0].GetBoolean();
					o.EditedHeight = ed[1].GetBoolean();
					o.EditedRoof = ed[2].GetBoolean();
					foreach (JsonElement w in e.GetProperty("warnings").EnumerateArray())
					{
						o.Warnings.Add(w.GetString());
					}
					foreach (JsonProperty a in e.GetProperty("attributes").EnumerateObject())
					{
						o.Attributes[a.Name] = a.Value.GetString();
					}
					m.Objects.Add(o);
				}
				return m;
			}
		}
		catch (Exception ex) when (ex is JsonException || ex is FormatException || ex is KeyNotFoundException || ex is InvalidOperationException || ex is ArgumentException || ex is IndexOutOfRangeException)
		{
			throw new TerraException(CityMessages.BadModelFile(ex.Message));
		}
	}

	private static Pt[] ReadRing(JsonElement e)
	{
		List<Pt> r = new List<Pt>();
		foreach (JsonElement p in e.EnumerateArray())
		{
			r.Add(new Pt(p[0].GetDouble(), p[1].GetDouble()));
		}
		return r.ToArray();
	}
}
