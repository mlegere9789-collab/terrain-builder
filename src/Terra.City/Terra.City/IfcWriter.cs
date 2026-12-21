using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Terra.City;

/// <summary>IFC4 (ISO 10303-21) writer: project, site, one building per object, and its roof, walls and floor as tessellated face sets. Georeferenced with IfcMapConversion.</summary>
public static class IfcWriter
{
	private sealed class Ent
	{
		private readonly List<string> _lines = new List<string>();

		public int Next => _lines.Count + 1;

		public int Add(string body)
		{
			_lines.Add(body);
			return _lines.Count;
		}

		public IEnumerable<string> Lines()
		{
			for (int i = 0; i < _lines.Count; i++)
			{
				yield return "#" + (i + 1).ToString(CultureInfo.InvariantCulture) + "=" + _lines[i] + ";";
			}
		}
	}

	private const string Chars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_$";

	/// <summary>A deterministic 22-character IFC GlobalId from a name.</summary>
	public static string Guid22(string name)
	{
		byte[] h;
		using (SHA256 sha = SHA256.Create())
		{
			h = sha.ComputeHash(Encoding.UTF8.GetBytes("terrain-builder-city:" + name));
		}
		// 128 bits -> 22 base-64 digits (the first holds two bits)
		System.Numerics.BigInteger v = new System.Numerics.BigInteger(h.Take(16).Concat(new byte[1]).ToArray());
		StringBuilder sb = new StringBuilder();
		for (int i = 0; i < 22; i++)
		{
			int d = (int)(v % 64);
			v /= 64;
			sb.Insert(0, Chars[d]);
		}
		return sb.ToString();
	}

	private static string S(string s)
	{
		StringBuilder sb = new StringBuilder("'");
		foreach (char ch in s ?? "")
		{
			if (ch == '\'')
			{
				sb.Append("''");
			}
			else if (ch == '\\')
			{
				sb.Append("\\\\");
			}
			else if (ch > 126 || ch < 32)
			{
				sb.Append("\\X2\\").Append(((int)ch).ToString("X4", CultureInfo.InvariantCulture)).Append("\\X0\\");
			}
			else
			{
				sb.Append(ch);
			}
		}
		return sb.Append('\'').ToString();
	}

	private static string D(double v)
	{
		string s = Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);
		if (!s.Contains("."))
		{
			s += ".";
		}
		return s;
	}

	/// <summary>A real with every digit that identifies it (the shortest round-trip form): the unit factor and the scale of the map conversion must not be rounded (QC-11 B-2: 0.304801 for the US survey foot put the origin 1.2 m east and 3.9 m north of its place in Texas).</summary>
	private static string Exact(double v)
	{
		string s = v.ToString("R", CultureInfo.InvariantCulture);
		if (s.IndexOf('E') >= 0 && s.IndexOf('.') < 0)
		{
			s = s.Replace("E", ".E");
		}
		else if (s.IndexOf('.') < 0)
		{
			s += ".";
		}
		return s;
	}

	/// <summary>The name of a length unit given as metres per unit, as the file states it: the international foot and the US survey foot differ by 2 parts per million, which is metres at the size of a state plane coordinate.</summary>
	internal static string MapUnitName(double metresPerUnit)
	{
		if (Math.Abs(metresPerUnit - 1200.0 / 3937.0) < 1E-9)
		{
			return "US survey foot";
		}
		if (Math.Abs(metresPerUnit - 0.3048) < 1E-9)
		{
			return "foot";
		}
		return "unit of " + metresPerUnit.ToString("R", CultureInfo.InvariantCulture) + " metres";
	}

	public static string ToIfc(CityModel m)
	{
		Ent e = new Ent();
		List<ExportItem> items = ExportCommon.Items(m);
		bool feet = Math.Abs(m.HorizontalToMetre - 1.0) > 1E-9;
		int org = e.Add("IFCCARTESIANPOINT((0.,0.,0.))");
		int axis = e.Add("IFCAXIS2PLACEMENT3D(#" + org.ToString(CultureInfo.InvariantCulture) + ",$,$)");
		int ctx = e.Add("IFCGEOMETRICREPRESENTATIONCONTEXT($,'Model',3,1.E-05,#" + axis.ToString(CultureInfo.InvariantCulture) + ",$)");
		int sub = e.Add("IFCGEOMETRICREPRESENTATIONSUBCONTEXT('Body','Model',*,*,*,*,#" + ctx.ToString(CultureInfo.InvariantCulture) + ",$,.MODEL_VIEW.,$)");
		int uLen = e.Add("IFCSIUNIT(*,.LENGTHUNIT.,$,.METRE.)");
		int uArea = e.Add("IFCSIUNIT(*,.AREAUNIT.,$,.SQUARE_METRE.)");
		int uVol = e.Add("IFCSIUNIT(*,.VOLUMEUNIT.,$,.CUBIC_METRE.)");
		int uAng = e.Add("IFCSIUNIT(*,.PLANEANGLEUNIT.,$,.RADIAN.)");
		int units = e.Add("IFCUNITASSIGNMENT((#" + uLen + ",#" + uArea + ",#" + uVol + ",#" + uAng + "))");
		int project = e.Add("IFCPROJECT('" + Guid22("project") + "',$," + S(m.Name) + ",$,$,$,$,(#" + ctx + "),#" + units + ")");
		int sitePlace = e.Add("IFCLOCALPLACEMENT($,#" + axis + ")");
		int site = e.Add("IFCSITE('" + Guid22("site") + "',$," + S(m.Name) + ",$,$,#" + sitePlace + ",$,$,.ELEMENT.,$,$,$,$,$)");
		e.Add("IFCRELAGGREGATES('" + Guid22("rel-project-site") + "',$,$,$,#" + project + ",(#" + site + "))");
		// georeference: map unit in the CRS's own unit (metre or foot)
		if (!string.IsNullOrEmpty(m.Crs))
		{
			int mapUnit = feet ? e.Add("IFCCONVERSIONBASEDUNIT(#" + e.Add("IFCDIMENSIONALEXPONENTS(1,0,0,0,0,0,0)") + ",.LENGTHUNIT.,'" + MapUnitName(m.HorizontalToMetre) + "',#" + e.Add("IFCMEASUREWITHUNIT(IFCLENGTHMEASURE(" + Exact(m.HorizontalToMetre) + "),#" + uLen + ")") + ")") : uLen;
			(string planId, string vertId, string vertName) = ExportCommon.CrsParts(m);
			// IfcProjectedCRS.VerticalDatum states the height system the heights are in (QC-11 m-3); its words go into the description
			string vDescription = vertId.Length == 0 ? "$" : S("Height system: " + (vertName.Length > 0 ? vertName + " (" + vertId + ")" : vertId));
			int crs = e.Add("IFCPROJECTEDCRS(" + S(planId) + "," + vDescription + ",$," + (vertId.Length == 0 ? "$" : S(vertId)) + ",$,$,#" + mapUnit + ")");
			double ex = m.OriginX / m.HorizontalToMetre;
			double ny = m.OriginY / m.HorizontalToMetre;
			// IfcMapConversion has ONE map unit (IfcProjectedCRS.MapUnit) for eastings, northings and height, and the scale applies to all three
			// local axes, so the height is given in that same unit: the model's z origin is in metres (F-10: it was written as metres next to
			// a foot map unit, which put the model 40 ft instead of 40 m high). With a vertical unit unlike the horizontal one the height is
			// still expressed in the map unit, which is the only unit the IFC can state.
			double h = m.OriginZ / m.HorizontalToMetre;
			// local coordinates are in metres, the map in CRS units: the scale is the factor from metres to map units
			e.Add("IFCMAPCONVERSION(#" + ctx + ",#" + crs + "," + D(ex) + "," + D(ny) + "," + D(h) + ",1.,0.," + Exact(1.0 / m.HorizontalToMetre) + ")");
		}
		List<int> buildings = new List<int>();
		List<(int building, List<int> elements)> contain = new List<(int, List<int>)>();
		foreach (ExportItem it in items)
		{
			CityObject o = it.Object;
			CityMesh mesh = it.Mesh;
			int bPlace = e.Add("IFCLOCALPLACEMENT(#" + sitePlace + ",#" + axis + ")");
			string pre = o.Kind == CityKind.Building || o.Kind == CityKind.Shed || o.Kind == CityKind.Tower ? "IFCBUILDING" : "IFCBUILDING";
			int b = e.Add(pre + "('" + Guid22("b-" + o.Id) + "',$," + S(o.Id) + "," + S(o.Kind.ToString() + ", roof " + o.Roof.Type) + ",$,#" + bPlace + ",$,$,.ELEMENT.,$,$,$)");
			buildings.Add(b);
			List<int> elements = new List<int>();
			for (byte s = 0; s <= 2; s++)
			{
				List<int> tris = new List<int>();
				for (int t = 0; t < mesh.TriangleCount; t++)
				{
					if (mesh.Surface[t] == s)
					{
						tris.Add(t);
					}
				}
				if (tris.Count == 0)
				{
					continue;
				}
				Dictionary<int, int> remap = new Dictionary<int, int>();
				List<int> used = new List<int>();
				foreach (int t in tris)
				{
					for (int k = 0; k < 3; k++)
					{
						int v = mesh.Tri[t * 3 + k];
						if (!remap.ContainsKey(v))
						{
							remap[v] = used.Count + 1;
							used.Add(v);
						}
					}
				}
				string pts = string.Join(",", used.Select((int v) => "(" + D(mesh.Pos[v * 3]) + "," + D(mesh.Pos[v * 3 + 1]) + "," + D(mesh.Pos[v * 3 + 2]) + ")"));
				string idx = string.Join(",", tris.Select((int t) => "(" + remap[mesh.Tri[t * 3]] + "," + remap[mesh.Tri[t * 3 + 1]] + "," + remap[mesh.Tri[t * 3 + 2]] + ")"));
				int plist = e.Add("IFCCARTESIANPOINTLIST3D((" + pts + "))");
				int fset = e.Add("IFCTRIANGULATEDFACESET(#" + plist + ",$,.F.,(" + idx + "),$)");
				int srep = e.Add("IFCSHAPEREPRESENTATION(#" + sub + ",'Body','Tessellation',(#" + fset + "))");
				int pshape = e.Add("IFCPRODUCTDEFINITIONSHAPE($,$,(#" + srep + "))");
				int ePlace = e.Add("IFCLOCALPLACEMENT(#" + bPlace + ",#" + axis + ")");
				string name = o.Id + " " + ExportCommon.SurfaceName(s);
				string guid = Guid22("e-" + o.Id + "-" + s.ToString(CultureInfo.InvariantCulture));
				int el;
				if (o.Kind == CityKind.Wall || o.Kind == CityKind.Fence)
				{
					el = e.Add("IFCWALL('" + guid + "',$," + S(name) + ",$,$,#" + ePlace + ",#" + pshape + ",$,.NOTDEFINED.)");
				}
				else if (o.Kind == CityKind.Bridge || o.Kind == CityKind.Tower)
				{
					el = e.Add("IFCBUILDINGELEMENTPROXY('" + guid + "',$," + S(name) + ",$,$,#" + ePlace + ",#" + pshape + ",$,.NOTDEFINED.)");
				}
				else if (s == Sem.Roof)
				{
					el = e.Add("IFCROOF('" + guid + "',$," + S(name) + ",$,$,#" + ePlace + ",#" + pshape + ",$,.NOTDEFINED.)");
				}
				else if (s == Sem.Wall)
				{
					el = e.Add("IFCWALL('" + guid + "',$," + S(name) + ",$,$,#" + ePlace + ",#" + pshape + ",$,.NOTDEFINED.)");
				}
				else
				{
					el = e.Add("IFCSLAB('" + guid + "',$," + S(name) + ",$,$,#" + ePlace + ",#" + pshape + ",$,.BASESLAB.)");
				}
				elements.Add(el);
			}
			contain.Add((b, elements));
		}
		if (buildings.Count > 0)
		{
			e.Add("IFCRELAGGREGATES('" + Guid22("rel-site-buildings") + "',$,$,$,#" + site + ",(" + string.Join(",", buildings.Select((int b) => "#" + b.ToString(CultureInfo.InvariantCulture))) + "))");
		}
		int n = 0;
		foreach ((int building, List<int> elements) c in contain)
		{
			if (c.elements.Count > 0)
			{
				e.Add("IFCRELCONTAINEDINSPATIALSTRUCTURE('" + Guid22("rel-contain-" + (n++).ToString(CultureInfo.InvariantCulture)) + "',$,$,$,(" + string.Join(",", c.elements.Select((int el) => "#" + el.ToString(CultureInfo.InvariantCulture))) + "),#" + c.building + ")");
			}
		}
		StringBuilder sb = new StringBuilder();
		sb.Append("ISO-10303-21;\nHEADER;\n");
		sb.Append("FILE_DESCRIPTION(('ViewDefinition [ReferenceView_V1.2]'),'2;1');\n");
		sb.Append("FILE_NAME(").Append(S(m.Name + ".ifc")).Append(",'2000-01-01T00:00:00',(''),(''),'Terrain Builder City','Terrain Builder','');\n");
		sb.Append("FILE_SCHEMA(('IFC4'));\nENDSEC;\nDATA;\n");
		foreach (string l in e.Lines())
		{
			sb.Append(l).Append('\n');
		}
		sb.Append("ENDSEC;\nEND-ISO-10303-21;\n");
		return sb.ToString();
	}
}
