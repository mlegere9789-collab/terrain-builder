using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Terra.City;

/// <summary>CityJSON 1.1: objects as Solid geometries with semantic roof, wall and ground surfaces; vertices as integers in the CRS's own units.</summary>
public static class CityJsonWriter
{
	public const double Scale = 0.001;

	private static string Esc(string s)
	{
		StringBuilder sb = new StringBuilder();
		foreach (char ch in s ?? "")
		{
			if (ch == '"')
			{
				sb.Append("\\\"");
			}
			else if (ch == '\\')
			{
				sb.Append("\\\\");
			}
			else if (ch < ' ')
			{
				sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
			}
			else
			{
				sb.Append(ch);
			}
		}
		return sb.ToString();
	}

	public static string CityJsonType(CityKind k)
	{
		switch (k)
		{
		case CityKind.Bridge:
			return "Bridge";
		case CityKind.Wall:
		case CityKind.Fence:
			return "CityFurniture";
		default:
			return "Building";
		}
	}

	public static string ToCityJson(CityModel m)
	{
		List<ExportItem> items = ExportCommon.Items(m);
		// integer vertices in source CRS units
		Dictionary<(long, long, long), int> index = new Dictionary<(long, long, long), int>();
		List<(long, long, long)> verts = new List<(long, long, long)>();
		double tx = Math.Floor(m.ToSourceX(0.0));
		double ty = Math.Floor(m.ToSourceY(0.0));
		double tz = Math.Floor(m.ToSourceZ(0.0));
		Func<double, double, double, int> vid = delegate(double lx, double ly, double lz)
		{
			long ix = (long)Math.Round((m.ToSourceX(lx) - tx) / Scale);
			long iy = (long)Math.Round((m.ToSourceY(ly) - ty) / Scale);
			long iz = (long)Math.Round((m.ToSourceZ(lz) - tz) / Scale);
			(long, long, long) key = (ix, iy, iz);
			if (!index.TryGetValue(key, out int id))
			{
				id = verts.Count;
				index[key] = id;
				verts.Add(key);
			}
			return id;
		};
		StringBuilder objs = new StringBuilder();
		bool first = true;
		double minX = double.MaxValue;
		double minY = double.MaxValue;
		double minZ = double.MaxValue;
		double maxX = double.MinValue;
		double maxY = double.MinValue;
		double maxZ = double.MinValue;
		foreach (ExportItem it in items)
		{
			CityObject o = it.Object;
			CityMesh mesh = it.Mesh;
			List<MeshFace> faces = it.Faces();
			int[] map = new int[mesh.VertexCount];
			for (int i = 0; i < mesh.VertexCount; i++)
			{
				map[i] = vid(mesh.Pos[i * 3], mesh.Pos[i * 3 + 1], mesh.Pos[i * 3 + 2]);
				minX = Math.Min(minX, m.ToSourceX(mesh.Pos[i * 3]));
				minY = Math.Min(minY, m.ToSourceY(mesh.Pos[i * 3 + 1]));
				minZ = Math.Min(minZ, m.ToSourceZ(mesh.Pos[i * 3 + 2]));
				maxX = Math.Max(maxX, m.ToSourceX(mesh.Pos[i * 3]));
				maxY = Math.Max(maxY, m.ToSourceY(mesh.Pos[i * 3 + 1]));
				maxZ = Math.Max(maxZ, m.ToSourceZ(mesh.Pos[i * 3 + 2]));
			}
			if (!first)
			{
				objs.Append(',');
			}
			first = false;
			string type = CityJsonType(o.Kind);
			objs.Append('"').Append(Esc(o.Id)).Append("\":{\"type\":\"").Append(type).Append("\",\"attributes\":{");
			// the attributes are in the units of the vertices (the units of the CRS), so that a reader never mixes feet and metres; the model holds them in metres
			double vUnit = m.VerticalToMetre > 0.0 ? m.VerticalToMetre : 1.0;
			double hUnit = m.HorizontalToMetre > 0.0 ? m.HorizontalToMetre : 1.0;
			objs.Append("\"kind\":\"").Append(o.Kind.ToString()).Append("\",\"roofType\":\"").Append(o.Roof.Type.ToString()).Append("\",\"measuredHeight\":").Append(ExportCommon.N(o.Height / vUnit));
			objs.Append(",\"eaveHeight\":").Append(ExportCommon.N(o.EaveHeight / vUnit)).Append(",\"footprintArea\":").Append(ExportCommon.N(o.Area / (hUnit * hUnit)));
			objs.Append(",\"lod\":").Append(o.Lod.ToString(CultureInfo.InvariantCulture)).Append(",\"edited\":").Append(o.Edited ? "true" : "false");
			objs.Append(",\"confidence\":").Append(ExportCommon.N(o.Confidence));
			if (o.Thickness > 0.0)
			{
				objs.Append(",\"thickness\":").Append(ExportCommon.N(o.Thickness / hUnit));
			}
			objs.Append("}");
			objs.Append(",\"geometry\":[{\"type\":\"Solid\",\"lod\":\"").Append(o.Lod.ToString(CultureInfo.InvariantCulture)).Append("\",\"boundaries\":[[");
			bool ff = true;
			foreach (MeshFace f in faces)
			{
				if (!ff)
				{
					objs.Append(',');
				}
				ff = false;
				objs.Append('[');
				for (int r = 0; r < f.Rings.Count; r++)
				{
					if (r > 0)
					{
						objs.Append(',');
					}
					objs.Append('[').Append(string.Join(",", f.Rings[r].Select((int v) => map[v].ToString(CultureInfo.InvariantCulture)))).Append(']');
				}
				objs.Append(']');
			}
			objs.Append("]]");
			if (type != "CityFurniture")
			{
				objs.Append(",\"semantics\":{\"surfaces\":[{\"type\":\"RoofSurface\"},{\"type\":\"WallSurface\"},{\"type\":\"GroundSurface\"}],\"values\":[[");
				objs.Append(string.Join(",", faces.Select((MeshFace f) => f.Surface == Sem.Roof ? "0" : (f.Surface == Sem.Wall ? "1" : "2"))));
				objs.Append("]]}");
			}
			objs.Append("}]}");
		}
		if (items.Count == 0)
		{
			minX = minY = minZ = maxX = maxY = maxZ = 0.0;
		}
		StringBuilder sb = new StringBuilder();
		sb.Append("{\"type\":\"CityJSON\",\"version\":\"1.1\",\"transform\":{\"scale\":[").Append(ExportCommon.N(Scale)).Append(',').Append(ExportCommon.N(Scale)).Append(',').Append(ExportCommon.N(Scale)).Append("],\"translate\":[");
		sb.Append(tx.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(ty.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(tz.ToString("R", CultureInfo.InvariantCulture)).Append("]}");
		sb.Append(",\"metadata\":{\"title\":\"").Append(Esc(m.Name)).Append("\"");
		(string planId, string vertId, string vertName) = ExportCommon.CrsParts(m);
		string epsg = EpsgNumber(planId);
		string vEpsg = EpsgNumber(vertId);
		if (epsg.Length > 0)
		{
			const string Base = "https://www.opengis.net/def/crs/EPSG/0/";
			// a height system that is known goes into the reference system as the OGC compound URL (plan + height), never dropped
			sb.Append(",\"referenceSystem\":\"").Append(vEpsg.Length > 0 ? "https://www.opengis.net/def/crs-compound?1=" + Base + epsg + "&2=" + Base + vEpsg : Base + epsg).Append('"');
		}
		if (vertId.Length > 0)
		{
			sb.Append(",\"verticalReferenceSystem\":\"").Append(Esc(vertName.Length > 0 ? vertName + " (" + vertId + ")" : vertId)).Append('"');
		}
		sb.Append(",\"horizontalUnit\":\"").Append(ExportCommon.UnitName(m.HorizontalToMetre)).Append("\",\"verticalUnit\":\"").Append(ExportCommon.UnitName(m.VerticalToMetre)).Append("\",\"unitNote\":\"vertices, extent, heights and areas of the objects are in these units (heights and thicknesses in the vertical or horizontal unit, areas in the square of the horizontal unit)\"");
		sb.Append(",\"geographicalExtent\":[").Append(string.Join(",", new double[6] { minX, minY, minZ, maxX, maxY, maxZ }.Select((double v) => v.ToString("0.###", CultureInfo.InvariantCulture)))).Append(']');
		if (!string.IsNullOrEmpty(m.Credit))
		{
			sb.Append(",\"citation\":\"").Append(Esc(m.Credit)).Append('"');
		}
		if (!string.IsNullOrEmpty(m.Licence))
		{
			sb.Append(",\"licence\":\"").Append(Esc(m.Licence)).Append('"');
		}
		sb.Append(",\"generator\":\"").Append(Esc(m.Generator)).Append("\"}");
		sb.Append(",\"CityObjects\":{").Append(objs).Append("},\"vertices\":[");
		sb.Append(string.Join(",", verts.Select(((long x, long y, long z) v) => "[" + v.x.ToString(CultureInfo.InvariantCulture) + "," + v.y.ToString(CultureInfo.InvariantCulture) + "," + v.z.ToString(CultureInfo.InvariantCulture) + "]")));
		sb.Append("]}");
		return sb.ToString();
	}

	public static string EpsgNumber(string crs)
	{
		if (string.IsNullOrEmpty(crs))
		{
			return "";
		}
		string s = crs.Trim();
		if (s.StartsWith("EPSG:", StringComparison.OrdinalIgnoreCase))
		{
			s = s.Substring(5);
		}
		return s.Length > 0 && s.All(char.IsDigit) ? s : "";
	}
}
