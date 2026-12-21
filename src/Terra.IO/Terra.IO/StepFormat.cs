using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Core;

namespace Terra.IO;

public static class StepFormat
{
	private sealed class Emitter
	{
		public readonly StringBuilder Sb = new StringBuilder();

		public int Next = 1;

		public int Add(string text)
		{
			int result = Next++;
			Sb.Append('#').Append(result.ToString(Inv)).Append('=')
				.Append(text)
				.Append(";\n");
			return result;
		}

		public static string Ref(int id)
		{
			return "#" + id.ToString(Inv);
		}

		public static string Refs(IEnumerable<int> ids)
		{
			return "(" + string.Join(",", ids.Select(Ref)) + ")";
		}
	}

	public sealed class Node
	{
		public string Kind = "";

		public string Text = "";

		public double Num;

		public int Ref;

		private List<Node>? _items;

		public List<Node> Items
		{
			get
			{
				return _items ?? (_items = new List<Node>());
			}
			set
			{
				_items = value;
			}
		}

		public int Int => (int)Num;
	}

	public sealed record Entity(int Id, List<(string Type, List<Node> Args)> Parts)
	{
		public string Type => Parts[0].Type;

		public List<Node> Args => Parts[0].Args;

		public bool Is(string t)
		{
			foreach (var part in Parts)
			{
				if (part.Type == t)
				{
					return true;
				}
			}
			return false;
		}

		public List<Node>? ArgsOf(string t)
		{
			string t2 = t;
			return Parts.FirstOrDefault<(string, List<Node>)>(((string Type, List<Node> Args) p) => p.Type == t2).Item2;
		}
	}

	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	[ThreadStatic]
	private static string?[]? _names;

	public static string R(double v)
	{
		if (v == 0.0)
		{
			return "0.";
		}
		string text = v.ToString("R", Inv);
		int num = text.IndexOf('E');
		if (num < 0)
		{
			if (!text.Contains('.'))
			{
				return text + ".";
			}
			return text;
		}
		string text2 = text.Substring(0, num);
		string text3 = text;
		int num2 = num + 1;
		string text4 = text3.Substring(num2, text3.Length - num2);
		if (!text2.Contains('.'))
		{
			text2 += ".";
		}
		if (text4.StartsWith('+'))
		{
			text3 = text4;
			text4 = text3.Substring(1, text3.Length - 1);
		}
		return text2 + "E" + text4;
	}

	public static string Str(string s)
	{
		StringBuilder stringBuilder = new StringBuilder("'");
		foreach (char c in s)
		{
			if (c == '\'')
			{
				stringBuilder.Append("''");
				continue;
			}
			if (c == '\\')
			{
				stringBuilder.Append("\\\\");
				continue;
			}
			if (c < ' ')
			{
				stringBuilder.Append(' ');
				continue;
			}
			if (c < '\u007f')
			{
				stringBuilder.Append(c);
				continue;
			}
			StringBuilder stringBuilder2 = stringBuilder.Append("\\X2\\");
			int num = c;
			stringBuilder2.Append(num.ToString("X4", Inv)).Append("\\X0\\");
		}
		return stringBuilder.Append('\'').ToString();
	}

	private static string SchemaName(StepSchema s)
	{
		return s switch
		{
			StepSchema.Ap203 => "CONFIG_CONTROL_DESIGN", 
			StepSchema.Ap242 => "AP242_MANAGED_MODEL_BASED_3D_ENGINEERING_MIM_LF { 1 0 10303 442 1 1 4 }", 
			_ => "AUTOMOTIVE_DESIGN { 1 0 10303 214 1 1 1 1 }", 
		};
	}

	private static string Header(StepOptions o, string[] extraDescription)
	{
		List<string> list = new List<string>
		{
			"Terrain Builder export",
			o.Units.Stamp
		};
		if (o.Description.Length > 0)
		{
			list.AddRange(o.Description.Split('\n'));
		}
		list.AddRange(extraDescription);
		string s = ((o.Schema == StepSchema.Ap203) ? "2;1" : "2;1");
		return $"ISO-10303-21;\nHEADER;\nFILE_DESCRIPTION(({string.Join(",", list.Select(Str))}),{Str(s)});\nFILE_NAME({Str(o.ProductName + ".stp")},{Str(o.Timestamp)},({Str(o.Author)}),({Str("")}),{Str("Terrain Builder STEP writer")},{Str("Terrain Builder")},{Str("")});\nFILE_SCHEMA(({Str(SchemaName(o.Schema))}));\nENDSEC;\nDATA;\n";
	}

	private static (int ctx, int pds) Product(Emitter e, StepOptions o, out int lengthUnit)
	{
		string s = ((o.Schema == StepSchema.Ap203) ? "config_control_design" : ((o.Schema == StepSchema.Ap242) ? "ap242_managed_model_based_3d_engineering" : "automotive_design"));
		string value = ((o.Schema == StepSchema.Ap203) ? "1994" : ((o.Schema == StepSchema.Ap242) ? "2014" : "2000"));
		int id = e.Add("APPLICATION_CONTEXT(" + Str((o.Schema == StepSchema.Ap203) ? "configuration controlled 3D designs of mechanical parts and assemblies" : "core data for automotive mechanical design processes") + ")");
		e.Add($"APPLICATION_PROTOCOL_DEFINITION({Str("international standard")},{Str(s)},{value},{Emitter.Ref(id)})");
		int id2 = e.Add($"MECHANICAL_CONTEXT({Str("none")},{Emitter.Ref(id)},{Str("mechanical")})");
		int id3 = e.Add($"PRODUCT({Str(o.ProductName)},{Str(o.ProductName)},{Str("")},({Emitter.Ref(id2)}))");
		int id4 = ((o.Schema == StepSchema.Ap203) ? e.Add($"PRODUCT_DEFINITION_FORMATION({Str("")},{Str("")},{Emitter.Ref(id3)})") : e.Add($"PRODUCT_DEFINITION_FORMATION_WITH_SPECIFIED_SOURCE({Str("")},{Str("")},{Emitter.Ref(id3)},.NOT_KNOWN.)"));
		int id5 = e.Add($"PRODUCT_DEFINITION_CONTEXT({Str("part definition")},{Emitter.Ref(id)},{Str("design")})");
		int id6 = e.Add($"PRODUCT_DEFINITION({Str("design")},{Str("")},{Emitter.Ref(id4)},{Emitter.Ref(id5)})");
		int item = e.Add($"PRODUCT_DEFINITION_SHAPE({Str("")},{Str("")},{Emitter.Ref(id6)})");
		e.Add($"PRODUCT_RELATED_PRODUCT_CATEGORY({Str("part")},$,({Emitter.Ref(id3)}))");
		if (o.Schema == StepSchema.Ap203)
		{
			e.Add($"DESIGN_CONTEXT({Str("")},{Emitter.Ref(id)},{Str("design")})");
		}
		string stepSiPrefix = o.Units.StepSiPrefix;
		int num;
		if (stepSiPrefix != null)
		{
			num = e.Add("(LENGTH_UNIT() NAMED_UNIT(*) SI_UNIT(" + ((stepSiPrefix == "$") ? "$" : stepSiPrefix) + ",.METRE.))");
		}
		else
		{
			int id7 = e.Add("(LENGTH_UNIT() NAMED_UNIT(*) SI_UNIT(.MILLI.,.METRE.))");
			int id8 = e.Add($"LENGTH_MEASURE_WITH_UNIT(LENGTH_MEASURE({R(o.Units.MetersPerUnit * 1000.0)}),{Emitter.Ref(id7)})");
			int id9 = e.Add("DIMENSIONAL_EXPONENTS(1.,0.,0.,0.,0.,0.,0.)");
			num = e.Add($"(CONVERSION_BASED_UNIT({Str((o.Units.Name == "in") ? "INCH" : "FOOT")},{Emitter.Ref(id8)}) LENGTH_UNIT() NAMED_UNIT({Emitter.Ref(id9)}))");
		}
		lengthUnit = num;
		int id10 = e.Add("(NAMED_UNIT(*) PLANE_ANGLE_UNIT() SI_UNIT($,.RADIAN.))");
		int id11 = e.Add("(NAMED_UNIT(*) SI_UNIT($,.STERADIAN.) SOLID_ANGLE_UNIT())");
		int id12 = e.Add($"UNCERTAINTY_MEASURE_WITH_UNIT(LENGTH_MEASURE({R(1E-09 * o.Units.FromMeters)}),{Emitter.Ref(num)},{Str("distance_accuracy_value")},{Str("confusion accuracy")})");
		return (ctx: e.Add($"(GEOMETRIC_REPRESENTATION_CONTEXT(3) GLOBAL_UNCERTAINTY_ASSIGNED_CONTEXT(({Emitter.Ref(id12)})) GLOBAL_UNIT_ASSIGNED_CONTEXT(({Emitter.Ref(num)},{Emitter.Ref(id10)},{Emitter.Ref(id11)})) REPRESENTATION_CONTEXT({Str("Context3D")},{Str("3D")}))"), pds: item);
	}

	private static int PlaneOf(Emitter e, double[] v, int[] tris, int f)
	{
		int num = tris[3 * f];
		int num2 = tris[3 * f + 1];
		int num3 = tris[3 * f + 2];
		double num4 = v[3 * num2] - v[3 * num];
		double num5 = v[3 * num2 + 1] - v[3 * num + 1];
		double num6 = v[3 * num2 + 2] - v[3 * num + 2];
		double num7 = v[3 * num3] - v[3 * num];
		double num8 = v[3 * num3 + 1] - v[3 * num + 1];
		double num9 = v[3 * num3 + 2] - v[3 * num + 2];
		double num10 = num5 * num9 - num6 * num8;
		double num11 = num6 * num7 - num4 * num9;
		double num12 = num4 * num8 - num5 * num7;
		double num13 = Math.Sqrt(num10 * num10 + num11 * num11 + num12 * num12);
		double num14 = Math.Sqrt(num4 * num4 + num5 * num5 + num6 * num6);
		if (!(num13 > 1E-12 * num14 * num14))
		{
			throw new TerraException(FormatMessages.E432("STEP", $"face {f} has zero area"));
		}
		int id = e.Add($"CARTESIAN_POINT({Str("")},({R(v[3 * num])},{R(v[3 * num + 1])},{R(v[3 * num + 2])}))");
		int id2 = e.Add($"DIRECTION({Str("")},({R(num10 / num13)},{R(num11 / num13)},{R(num12 / num13)}))");
		int id3 = e.Add($"DIRECTION({Str("")},({R(num4 / num14)},{R(num5 / num14)},{R(num6 / num14)}))");
		int id4 = e.Add($"AXIS2_PLACEMENT_3D({Str("")},{Emitter.Ref(id)},{Emitter.Ref(id2)},{Emitter.Ref(id3)})");
		return e.Add($"PLANE({Str("")},{Emitter.Ref(id4)})");
	}

	public static void Write(string path, MeshData mesh, StepOptions? opt = null)
	{
		if (opt == null)
		{
			opt = new StepOptions();
		}
		int num = mesh.Triangles.Length / 3;
		if (num == 0)
		{
			throw new TerraException(FormatMessages.E432("STEP", "the model has no faces"));
		}
		if (num > opt.MaxFaces)
		{
			throw new TerraException(FormatMessages.E431(num, opt.MaxFaces, "STEP"));
		}
		(double volume, bool closedOriented, int edges) tuple = MeshWeld.VolumeAndClosure(mesh);
		double item = tuple.volume;
		bool item2 = tuple.closedOriented;
		int[] array = mesh.Triangles;
		int lengthUnit;
		if (item2 && item < 0.0)
		{
			array = (int[])array.Clone();
			for (int i = 0; i < array.Length; i += 3)
			{
				ref int reference = ref array[i + 1];
				ref int reference2 = ref array[i + 2];
				int num2 = array[i + 2];
				lengthUnit = array[i + 1];
				reference = num2;
				reference2 = lengthUnit;
			}
		}
		double[] v = mesh.Vertices;
		Emitter e = new Emitter();
		(int ctx, int pds) tuple2 = Product(e, opt, out lengthUnit);
		int item3 = tuple2.ctx;
		int item4 = tuple2.pds;
		int id = e.Add($"AXIS2_PLACEMENT_3D({Str("")},{Emitter.Ref(e.Add("CARTESIAN_POINT(" + Str("") + ",(0.,0.,0.))"))},{Emitter.Ref(e.Add("DIRECTION(" + Str("") + ",(0.,0.,1.))"))},{Emitter.Ref(e.Add("DIRECTION(" + Str("") + ",(1.,0.,0.))"))})");
		Dictionary<int, int> pointId = new Dictionary<int, int>();
		List<int> list = new List<int>();
		Dictionary<int, int> vertexId;
		Dictionary<long, int> edgeCurve;
		if (opt.Style == StepBrepStyle.FacetedBrep)
		{
			for (int j = 0; j < num; j++)
			{
				int id2 = e.Add($"POLY_LOOP({Str("")},{Emitter.Refs(new int[3]
				{
					Point(array[3 * j]),
					Point(array[3 * j + 1]),
					Point(array[3 * j + 2])
				})})");
				int id3 = e.Add($"FACE_OUTER_BOUND({Str("")},{Emitter.Ref(id2)},.T.)");
				int id4 = PlaneOf(e, v, array, j);
				list.Add(e.Add($"FACE_SURFACE({Str("")},({Emitter.Ref(id3)}),{Emitter.Ref(id4)},.T.)"));
			}
		}
		else
		{
			vertexId = new Dictionary<int, int>();
			edgeCurve = new Dictionary<long, int>(MixedLongComparer.Instance);
			for (int k = 0; k < num; k++)
			{
				int id5 = PlaneOf(e, v, array, k);
				List<int> list2 = new List<int>();
				for (int l = 0; l < 3; l++)
				{
					int num3 = array[3 * k + l];
					int num4 = array[3 * k + (l + 1) % 3];
					int lo2 = Math.Min(num3, num4);
					int hi2 = Math.Max(num3, num4);
					list2.Add(e.Add($"ORIENTED_EDGE({Str("")},*,*,{Emitter.Ref(Edge(lo2, hi2))},{((num3 < num4) ? ".T." : ".F.")})"));
				}
				int id6 = e.Add($"EDGE_LOOP({Str("")},{Emitter.Refs(list2)})");
				int id7 = e.Add($"FACE_OUTER_BOUND({Str("")},{Emitter.Ref(id6)},.T.)");
				list.Add(e.Add($"ADVANCED_FACE({Str("")},({Emitter.Ref(id7)}),{Emitter.Ref(id5)},.T.)"));
			}
		}
		int id9;
		string value;
		if (item2)
		{
			int id8 = e.Add($"CLOSED_SHELL({Str("")},{Emitter.Refs(list)})");
			if (opt.Style == StepBrepStyle.FacetedBrep)
			{
				id9 = e.Add($"FACETED_BREP({Str(opt.ProductName)},{Emitter.Ref(id8)})");
				value = "FACETED_BREP_SHAPE_REPRESENTATION";
			}
			else
			{
				id9 = e.Add($"MANIFOLD_SOLID_BREP({Str(opt.ProductName)},{Emitter.Ref(id8)})");
				value = "ADVANCED_BREP_SHAPE_REPRESENTATION";
			}
		}
		else
		{
			int id10 = e.Add($"OPEN_SHELL({Str("")},{Emitter.Refs(list)})");
			id9 = e.Add($"SHELL_BASED_SURFACE_MODEL({Str(opt.ProductName)},({Emitter.Ref(id10)}))");
			value = ((opt.Style == StepBrepStyle.FacetedBrep) ? "SHAPE_REPRESENTATION" : "MANIFOLD_SURFACE_SHAPE_REPRESENTATION");
		}
		int id11 = e.Add($"{value}({Str(opt.ProductName)},({Emitter.Ref(id)},{Emitter.Ref(id9)}),{Emitter.Ref(item3)})");
		e.Add($"SHAPE_DEFINITION_REPRESENTATION({Emitter.Ref(item4)},{Emitter.Ref(id11)})");
		File.WriteAllText(path, Header(opt, new string[1] { $"{(item2 ? "closed solid" : "open surface")}, {num} faces, {opt.Style}" }) + e.Sb?.ToString() + "ENDSEC;\nEND-ISO-10303-21;\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		int Edge(int lo, int hi)
		{
			long key = ((long)lo << 32) | (uint)hi;
			if (edgeCurve.TryGetValue(key, out var value3))
			{
				return value3;
			}
			double num5 = v[3 * hi] - v[3 * lo];
			double num6 = v[3 * hi + 1] - v[3 * lo + 1];
			double num7 = v[3 * hi + 2] - v[3 * lo + 2];
			double num8 = Math.Sqrt(num5 * num5 + num6 * num6 + num7 * num7);
			int id12 = e.Add($"DIRECTION({Str("")},({R(num5 / num8)},{R(num6 / num8)},{R(num7 / num8)}))");
			int id13 = e.Add($"VECTOR({Str("")},{Emitter.Ref(id12)},{R(num8)})");
			int id14 = e.Add($"LINE({Str("")},{Emitter.Ref(Point(lo))},{Emitter.Ref(id13)})");
			value3 = e.Add($"EDGE_CURVE({Str("")},{Emitter.Ref(Vertex(lo))},{Emitter.Ref(Vertex(hi))},{Emitter.Ref(id14)},.T.)");
			edgeCurve[key] = value3;
			return value3;
		}
		int Point(int vi)
		{
			if (pointId.TryGetValue(vi, out var value4))
			{
				return value4;
			}
			int num9 = e.Add($"CARTESIAN_POINT({Str("")},({R(v[3 * vi])},{R(v[3 * vi + 1])},{R(v[3 * vi + 2])}))");
			pointId[vi] = num9;
			return num9;
		}
		int Vertex(int vi)
		{
			if (!vertexId.TryGetValue(vi, out var value2))
			{
				value2 = e.Add($"VERTEX_POINT({Str("")},{Emitter.Ref(Point(vi))})");
				vertexId[vi] = value2;
			}
			return value2;
		}
	}

	public static void WriteSurfaces(string path, IReadOnlyList<NurbsSurfaceData> surfaces, StepOptions? opt = null)
	{
		if (opt == null)
		{
			opt = new StepOptions();
		}
		Emitter e = new Emitter();
		int lengthUnit;
		(int ctx, int pds) tuple = Product(e, opt, out lengthUnit);
		int item = tuple.ctx;
		int item2 = tuple.pds;
		List<int> list = new List<int>();
		foreach (NurbsSurfaceData surface in surfaces)
		{
			NurbsSurfaceData s = surface;
			List<string> list2 = new List<string>();
			for (int l = 0; l < s.CountU; l++)
			{
				List<int> list3 = new List<int>();
				for (int m = 0; m < s.CountV; m++)
				{
					int num = 3 * (l * s.CountV + m);
					list3.Add(e.Add($"CARTESIAN_POINT({Str("")},({R(s.Points[num])},{R(s.Points[num + 1])},{R(s.Points[num + 2])}))"));
				}
				list2.Add(Emitter.Refs(list3));
			}
			Group(s.KnotsU, out List<int> mult, out List<double> distinct);
			Group(s.KnotsV, out List<int> mult2, out List<double> distinct2);
			string value = "(" + string.Join(",", list2) + ")";
			string value2 = $"({string.Join(",", mult)}),({string.Join(",", mult2)}),({string.Join(",", distinct.Select(R))}),({string.Join(",", distinct2.Select(R))}),.UNSPECIFIED.";
			int id;
			if (s.Weights == null)
			{
				id = e.Add($"B_SPLINE_SURFACE_WITH_KNOTS({Str(s.Name)},{s.DegreeU},{s.DegreeV},{value},.UNSPECIFIED.,.F.,.F.,.F.,{value2})");
			}
			else
			{
				List<string> list4 = new List<string>();
				int k;
				for (k = 0; k < s.CountU; k++)
				{
					list4.Add("(" + string.Join(",", from j in Enumerable.Range(0, s.CountV)
						select R(s.Weights[k * s.CountV + j])) + ")");
				}
				id = e.Add($"(BOUNDED_SURFACE() B_SPLINE_SURFACE({s.DegreeU},{s.DegreeV},{value},.UNSPECIFIED.,.F.,.F.,.F.) B_SPLINE_SURFACE_WITH_KNOTS(({string.Join(",", mult)}),({string.Join(",", mult2)}),({string.Join(",", distinct.Select(R))}),({string.Join(",", distinct2.Select(R))}),.UNSPECIFIED.) GEOMETRIC_REPRESENTATION_ITEM() RATIONAL_B_SPLINE_SURFACE(({string.Join(",", list4)})) REPRESENTATION_ITEM({Str(s.Name)}) SURFACE())");
			}
			Dictionary<(int, int), int> cp = new Dictionary<(int, int), int>();
			int nu1 = s.CountU - 1;
			int nv1 = s.CountV - 1;
			Func<int, int, double> w2 = (int i, int j) => s.Weights[i * s.CountV + j];
			int id2 = Curve(from i in Enumerable.Range(0, s.CountU)
				select (i: i, 0), s.DegreeU, s.KnotsU, w2);
			int id3 = Curve(from j in Enumerable.Range(0, s.CountV)
				select (nu1: nu1, j: j), s.DegreeV, s.KnotsV, w2);
			int id4 = Curve(from i in Enumerable.Range(0, s.CountU)
				select (i: i, nv1: nv1), s.DegreeU, s.KnotsU, w2);
			int id5 = Curve(from j in Enumerable.Range(0, s.CountV)
				select (0, j: j), s.DegreeV, s.KnotsV, w2);
			int id6 = e.Add($"VERTEX_POINT({Str("")},{Emitter.Ref(Cp(0, 0))})");
			int id7 = e.Add($"VERTEX_POINT({Str("")},{Emitter.Ref(Cp(nu1, 0))})");
			int id8 = e.Add($"VERTEX_POINT({Str("")},{Emitter.Ref(Cp(nu1, nv1))})");
			int id9 = e.Add($"VERTEX_POINT({Str("")},{Emitter.Ref(Cp(0, nv1))})");
			int id10 = e.Add($"EDGE_CURVE({Str("")},{Emitter.Ref(id6)},{Emitter.Ref(id7)},{Emitter.Ref(id2)},.T.)");
			int id11 = e.Add($"EDGE_CURVE({Str("")},{Emitter.Ref(id7)},{Emitter.Ref(id8)},{Emitter.Ref(id3)},.T.)");
			int id12 = e.Add($"EDGE_CURVE({Str("")},{Emitter.Ref(id9)},{Emitter.Ref(id8)},{Emitter.Ref(id4)},.T.)");
			int id13 = e.Add($"EDGE_CURVE({Str("")},{Emitter.Ref(id6)},{Emitter.Ref(id9)},{Emitter.Ref(id5)},.T.)");
			int[] ids = new int[4]
			{
				e.Add($"ORIENTED_EDGE({Str("")},*,*,{Emitter.Ref(id10)},.T.)"),
				e.Add($"ORIENTED_EDGE({Str("")},*,*,{Emitter.Ref(id11)},.T.)"),
				e.Add($"ORIENTED_EDGE({Str("")},*,*,{Emitter.Ref(id12)},.F.)"),
				e.Add($"ORIENTED_EDGE({Str("")},*,*,{Emitter.Ref(id13)},.F.)")
			};
			int id14 = e.Add($"EDGE_LOOP({Str("")},{Emitter.Refs(ids)})");
			int id15 = e.Add($"FACE_OUTER_BOUND({Str("")},{Emitter.Ref(id14)},.T.)");
			list.Add(e.Add($"ADVANCED_FACE({Str(s.Name)},({Emitter.Ref(id15)}),{Emitter.Ref(id)},.T.)"));
			int Cp(int i, int j)
			{
				if (!cp.TryGetValue((i, j), out var value3))
				{
					value3 = cornerPt(i, j);
					cp[(i, j)] = value3;
				}
				return value3;
			}
			int Curve(IEnumerable<(int i, int j)> idx, int deg, double[] knots, Func<int, int, double> w)
			{
				Func<int, int, double> w3 = w;
				List<(int, int)> source = idx.ToList();
				List<int> ids2 = source.Select<(int, int), int>(((int i, int j) t) => Cp(t.i, t.j)).ToList();
				Group(knots, out List<int> mult3, out List<double> distinct3);
				if (s.Weights == null)
				{
					return e.Add($"B_SPLINE_CURVE_WITH_KNOTS({Str("")},{deg},{Emitter.Refs(ids2)},.UNSPECIFIED.,.F.,.F.,({string.Join(",", mult3)}),({string.Join(",", distinct3.Select(R))}),.UNSPECIFIED.)");
				}
				return e.Add($"(BOUNDED_CURVE() B_SPLINE_CURVE({deg},{Emitter.Refs(ids2)},.UNSPECIFIED.,.F.,.F.) B_SPLINE_CURVE_WITH_KNOTS(({string.Join(",", mult3)}),({string.Join(",", distinct3.Select(R))}),.UNSPECIFIED.) CURVE() GEOMETRIC_REPRESENTATION_ITEM() RATIONAL_B_SPLINE_CURVE(({string.Join(",", source.Select<(int, int), string>(((int i, int j) t) => R(w3(t.i, t.j))))})) REPRESENTATION_ITEM({Str("")}))");
			}
			int cornerPt(int i, int j)
			{
				int num2 = 3 * (i * s.CountV + j);
				return e.Add($"CARTESIAN_POINT({Str("")},({R(s.Points[num2])},{R(s.Points[num2 + 1])},{R(s.Points[num2 + 2])}))");
			}
		}
		int id16 = e.Add($"OPEN_SHELL({Str("")},{Emitter.Refs(list)})");
		list.Clear();
		list.Add(e.Add($"SHELL_BASED_SURFACE_MODEL({Str(opt.ProductName)},({Emitter.Ref(id16)}))"));
		int id17 = e.Add($"AXIS2_PLACEMENT_3D({Str("")},{Emitter.Ref(e.Add("CARTESIAN_POINT(" + Str("") + ",(0.,0.,0.))"))},{Emitter.Ref(e.Add("DIRECTION(" + Str("") + ",(0.,0.,1.))"))},{Emitter.Ref(e.Add("DIRECTION(" + Str("") + ",(1.,0.,0.))"))})");
		int id18 = e.Add($"MANIFOLD_SURFACE_SHAPE_REPRESENTATION({Str(opt.ProductName)},({Emitter.Ref(id17)},{string.Join(",", list.Select(Emitter.Ref))}),{Emitter.Ref(item)})");
		e.Add($"SHAPE_DEFINITION_REPRESENTATION({Emitter.Ref(item2)},{Emitter.Ref(id18)})");
		File.WriteAllText(path, Header(opt, new string[1] { $"{surfaces.Count} B-spline surface(s)" }) + e.Sb?.ToString() + "ENDSEC;\nEND-ISO-10303-21;\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
	}

	private static void Group(double[] knots, out List<int> mult, out List<double> distinct)
	{
		mult = new List<int>();
		distinct = new List<double>();
		foreach (double num in knots)
		{
			if (distinct.Count > 0)
			{
				List<double> obj = distinct;
				if (Math.Abs(obj[obj.Count - 1] - num) < 1E-14)
				{
					List<int> obj2 = mult;
					obj2[obj2.Count - 1]++;
					continue;
				}
			}
			distinct.Add(num);
			mult.Add(1);
		}
	}

	public static Dictionary<int, Entity> Parse(string text, List<string> errors, out string header)
	{
		if (text.Contains("/*", StringComparison.Ordinal))
		{
			StringBuilder stringBuilder = new StringBuilder(text.Length);
			for (int i = 0; i < text.Length; i++)
			{
				if (text[i] == '/' && i + 1 < text.Length && text[i + 1] == '*')
				{
					int num = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
					if (num < 0)
					{
						errors.Add("unterminated comment");
						break;
					}
					i = num + 1;
				}
				else
				{
					stringBuilder.Append(text[i]);
				}
			}
			text = stringBuilder.ToString();
		}
		int num2 = text.IndexOf("\nDATA;", StringComparison.Ordinal);
		if (!text.AsSpan().TrimStart().StartsWith("ISO-10303-21;", StringComparison.Ordinal))
		{
			errors.Add("file does not start with ISO-10303-21;");
		}
		if (!text.AsSpan().TrimEnd().EndsWith("END-ISO-10303-21;", StringComparison.Ordinal))
		{
			errors.Add("file does not end with END-ISO-10303-21;");
		}
		if (num2 < 0)
		{
			errors.Add("missing DATA section");
			header = text;
			return new Dictionary<int, Entity>();
		}
		header = text.Substring(0, num2);
		string[] array = new string[4] { "HEADER;", "FILE_DESCRIPTION", "FILE_NAME", "FILE_SCHEMA" };
		foreach (string text2 in array)
		{
			if (!header.Contains(text2))
			{
				errors.Add("header lacks " + text2);
			}
		}
		int num3 = text.IndexOf("ENDSEC;", num2 + 6, StringComparison.Ordinal);
		if (num3 < 0)
		{
			errors.Add("DATA section is not closed by ENDSEC;");
			return new Dictionary<int, Entity>();
		}
		string data = text.Substring(num2 + 6, num3 - num2 - 6);
		List<(int a, int b)> ranges = SplitStatementRanges(data);
		Entity?[] parsed = new Entity[ranges.Count];
		string?[] perErr = new string[ranges.Count];
		Par.ForBlocks(ranges.Count, 4096, delegate(long k0, long k1)
		{
			for (int m = (int)k0; m < k1; m++)
			{
				int n = ranges[m].a;
				int num4;
				for (num4 = ranges[m].b; n < num4 && char.IsWhiteSpace(data[n]); n++)
				{
				}
				while (num4 > n && char.IsWhiteSpace(data[num4 - 1]))
				{
					num4--;
				}
				parsed[m] = ParseStatement(data.Substring(n, num4 - n), out perErr[m]);
			}
		});
		Dictionary<int, Entity> dictionary = new Dictionary<int, Entity>(ranges.Count);
		for (int l = 0; l < parsed.Length; l++)
		{
			if (perErr[l] != null)
			{
				errors.Add(perErr[l]);
			}
			Entity entity = parsed[l];
			if ((object)entity != null && !dictionary.TryAdd(entity.Id, entity))
			{
				errors.Add($"duplicate entity #{entity.Id}");
			}
		}
		return dictionary;
	}

	private static string Trunc(string s)
	{
		if (s.Length <= 60)
		{
			return s;
		}
		return s.Substring(0, 60) + "...";
	}

	private static List<(int a, int b)> SplitStatementRanges(string data)
	{
		List<(int, int)> list = new List<(int, int)>(data.Length / 48 + 4);
		bool flag = false;
		int num = 0;
		for (int i = 0; i < data.Length; i++)
		{
			switch (data[i])
			{
			case '\'':
				flag = !flag;
				break;
			case ';':
				if (!flag)
				{
					if (i > num)
					{
						list.Add((num, i));
					}
					num = i + 1;
				}
				break;
			}
		}
		if (num < data.Length && data.AsSpan(num).Trim().Length > 0)
		{
			list.Add((num, data.Length));
		}
		return list;
	}

	private static Entity? ParseStatement(string s, out string? error)
	{
		error = null;
		if (s.Length == 0)
		{
			return null;
		}
		int num = s.IndexOf('=');
		if (!s.StartsWith('#') || num < 0)
		{
			error = "malformed statement '" + Trunc(s) + "'";
			return null;
		}
		if (!Compat.TryParseInt32(s.AsSpan(1, num - 1).Trim(), NumberStyles.Integer, Inv, out var result))
		{
			error = "bad entity id in '" + Trunc(s) + "'";
			return null;
		}
		try
		{
			int p = num + 1;
			List<(string, List<Node>)> list = new List<(string, List<Node>)>();
			SkipWs(s, ref p);
			if (s[p] == '(')
			{
				p++;
				while (true)
				{
					SkipWs(s, ref p);
					if (s[p] == ')')
					{
						break;
					}
					list.Add(ParseTyped(s, ref p));
				}
				p++;
			}
			else
			{
				list.Add(ParseTyped(s, ref p));
			}
			return new Entity(result, list);
		}
		catch (Exception ex) when (((ex is IndexOutOfRangeException || ex is FormatException || ex is ArgumentOutOfRangeException) ? 1 : 0) != 0)
		{
			error = $"cannot parse #{result}: {Trunc(s)}";
			return null;
		}
	}

	private static void SkipWs(string s, ref int p)
	{
		while (p < s.Length && char.IsWhiteSpace(s[p]))
		{
			p++;
		}
	}

	private static string Name(ReadOnlySpan<char> span)
	{
		string[] array = _names ?? (_names = new string[1024]);
		uint num = 2166136261u;
		bool flag = false;
		ReadOnlySpan<char> readOnlySpan = span;
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			char c = readOnlySpan[i];
			num = (num ^ (char.IsLower(c) ? char.ToUpperInvariant(c) : c)) * 16777619;
			flag |= char.IsLower(c);
		}
		int num2 = (int)(num & 0x3FF);
		string text = array[num2];
		if (text != null && text.Length == span.Length)
		{
			bool flag2 = true;
			for (int j = 0; j < span.Length && flag2; j++)
			{
				flag2 = (flag ? char.ToUpperInvariant(span[j]) : span[j]) == text[j];
			}
			if (flag2)
			{
				return text;
			}
		}
		return array[num2] = span.ToString().ToUpperInvariant();
	}

	private static (string, List<Node>) ParseTyped(string s, ref int p)
	{
		SkipWs(s, ref p);
		int num = p;
		while (p < s.Length && (char.IsLetterOrDigit(s[p]) || s[p] == '_'))
		{
			p++;
		}
		string text = Name(s.AsSpan(num, p - num));
		SkipWs(s, ref p);
		if (text.Length == 0)
		{
			throw new FormatException();
		}
		if (s[p] != '(')
		{
			throw new FormatException();
		}
		List<Node> items = ParseList(s, ref p).Items;
		return (text, items);
	}

	/// <summary>The deepest nesting of parenthesised lists in one entity. Real STEP entities nest 4 or 5 levels (a list of lists of references); the parser recurses once per level, so an unbounded depth overflows the stack of the host program.</summary>
	private const int MaxListDepth = 64;

	[ThreadStatic]
	private static int _listDepth;

	private static Node ParseList(string s, ref int p)
	{
		if (_listDepth >= MaxListDepth)
		{
			throw new FormatException("lists nested more than " + MaxListDepth + " levels deep");
		}
		_listDepth++;
		try
		{
			return ParseListCore(s, ref p);
		}
		finally
		{
			_listDepth--;
		}
	}

	private static Node ParseListCore(string s, ref int p)
	{
		Node node = new Node
		{
			Kind = "l"
		};
		p++;
		while (true)
		{
			SkipWs(s, ref p);
			if (s[p] == ')')
			{
				break;
			}
			if (s[p] == ',')
			{
				p++;
			}
			else
			{
				node.Items.Add(ParseValue(s, ref p));
			}
		}
		p++;
		return node;
	}

	private static Node ParseValue(string s, ref int p)
	{
		char c = s[p];
		switch (c)
		{
		case '(':
			return ParseList(s, ref p);
		case '\'':
		{
			StringBuilder stringBuilder = new StringBuilder();
			p++;
			while (true)
			{
				if (s[p] == '\'')
				{
					if (p + 1 >= s.Length || s[p + 1] != '\'')
					{
						break;
					}
					stringBuilder.Append('\'');
					p += 2;
				}
				else
				{
					stringBuilder.Append(s[p++]);
				}
			}
			p++;
			return new Node
			{
				Kind = "s",
				Text = stringBuilder.ToString()
			};
		}
		case '$':
			p++;
			return new Node
			{
				Kind = "u"
			};
		case '*':
			p++;
			return new Node
			{
				Kind = "a"
			};
		case '#':
		{
			int num4 = ++p;
			while (p < s.Length && char.IsDigit(s[p]))
			{
				p++;
			}
			return new Node
			{
				Kind = "r",
				Ref = Compat.ParseInt32(s.AsSpan(num4, p - num4), NumberStyles.Integer, Inv)
			};
		}
		case '.':
		{
			int num2 = p++;
			while (s[p] != '.')
			{
				p++;
			}
			p++;
			int num3 = num2;
			string text2 = s.Substring(num3, p - num3);
			if (text2.Length > 1 && char.IsDigit(text2[1]))
			{
				return new Node
				{
					Kind = "n",
					Num = double.Parse(text2, NumberStyles.Float, Inv)
				};
			}
			return new Node
			{
				Kind = "e",
				Text = text2.Trim('.')
			};
		}
		default:
			if (char.IsDigit(c) || c == '-' || c == '+')
			{
				int num = p;
				while (true)
				{
					bool flag = p < s.Length;
					if (flag)
					{
						bool flag2 = char.IsDigit(s[p]);
						if (!flag2)
						{
							bool flag3;
							switch (s[p])
							{
							case '+':
							case '-':
							case '.':
							case 'E':
							case 'e':
								flag3 = true;
								break;
							default:
								flag3 = false;
								break;
							}
							flag2 = flag3;
						}
						flag = flag2;
					}
					if (!flag)
					{
						break;
					}
					p++;
				}
				return new Node
				{
					Kind = "n",
					Num = Compat.ParseDouble(s.AsSpan(num, p - num), NumberStyles.Float, Inv)
				};
			}
			if (char.IsLetter(c))
			{
				var (text, items) = ParseTyped(s, ref p);
				return new Node
				{
					Kind = "t",
					Text = text,
					Items = items
				};
			}
			throw new FormatException();
		}
	}

	public static StepModel Read(string path)
	{
		string path2 = path;
		return ReaderGuard.Run("STEP", path2, () => ReadCore(path2));
	}

	private static StepModel ReadCore(string path)
	{
		List<string> errors = new List<string>();
		string header;
		Dictionary<int, Entity> ents = Parse(File.ReadAllText(path), errors, out header);
		string schema = "";
		Match match = Regex.Match(header, "FILE_SCHEMA\\(\\('([^']*)'", RegexOptions.CultureInvariant);
		if (match.Success)
		{
			schema = match.Groups[1].Value;
		}
		foreach (Entity value11 in ents.Values)
		{
			foreach (var part in value11.Parts)
			{
				List<Node> item = part.Args;
				CheckRefs(value11, item);
			}
		}
		string unitName = "m";
		double metersPerUnit = 1.0;
		List<Node> list = ents.Values.FirstOrDefault((Entity x) => x.Is("GLOBAL_UNIT_ASSIGNED_CONTEXT"))?.ArgsOf("GLOBAL_UNIT_ASSIGNED_CONTEXT");
		HashSet<int> unitIds = ((list != null && list.Count > 0) ? list[0].Items.Select((Node n) => n.Ref).ToHashSet() : null);
		using (IEnumerator<Entity> enumerator3 = ents.Values.Where((Entity x) => x.Is("LENGTH_UNIT") && (unitIds == null || unitIds.Contains(x.Id))).GetEnumerator())
		{
			if (enumerator3.MoveNext())
			{
				Entity current2 = enumerator3.Current;
				if (current2.Is("SI_UNIT"))
				{
					List<Node> list2 = current2.ArgsOf("SI_UNIT");
					(unitName, metersPerUnit) = ((list2[0].Kind == "e") ? list2[0].Text : "") switch
					{
						"MILLI" => ("mm", 0.001), 
						"CENTI" => ("cm", 0.01), 
						"KILO" => ("km", 1000.0), 
						_ => ("m", 1.0), 
					};
				}
				else if (current2.Is("CONVERSION_BASED_UNIT"))
				{
					List<Node> list3 = current2.ArgsOf("CONVERSION_BASED_UNIT");
					unitName = ((list3[0].Text.ToLowerInvariant() == "inch") ? "in" : ((list3[0].Text.ToLowerInvariant() == "foot") ? "ft" : list3[0].Text));
					if (ents.TryGetValue(list3[1].Ref, out Entity value))
					{
						metersPerUnit = value.Args[0].Items[0].Num * 0.001;
					}
				}
			}
		}
		List<double> verts = new List<double>();
		List<int> tris = new List<int>();
		int faceCount = 0;
		int loops = 0;
		int num = 0;
		int shells = 0;
		int openShells = 0;
		Dictionary<(double, double, double), int> vmap = new Dictionary<(double, double, double), int>();
		foreach (Entity item2 in ents.Values.OrderBy((Entity x) => x.Id))
		{
			string type = item2.Type;
			if ((type == "FACETED_BREP" || type == "MANIFOLD_SOLID_BREP") ? true : false)
			{
				num++;
				if (!ents.TryGetValue(item2.Args[1].Ref, out Entity value2) || value2.Type != "CLOSED_SHELL")
				{
					errors.Add($"#{item2.Id}: solid does not reference a CLOSED_SHELL");
				}
				else
				{
					ReadShell(value2);
				}
			}
			else
			{
				if (!(item2.Type == "SHELL_BASED_SURFACE_MODEL"))
				{
					continue;
				}
				foreach (Node item3 in item2.Args[1].Items)
				{
					Entity value3;
					bool flag = ents.TryGetValue(item3.Ref, out value3);
					if (flag)
					{
						type = value3.Type;
						bool flag2 = ((type == "OPEN_SHELL" || type == "CLOSED_SHELL") ? true : false);
						flag = flag2;
					}
					if (flag)
					{
						ReadShell(value3);
					}
				}
			}
		}
		int num2 = ents.Values.Count((Entity x) => x.Is("B_SPLINE_SURFACE_WITH_KNOTS"));
		if (num == 0 && num2 == 0 && shells == 0)
		{
			errors.Add("no solid, shell or B-spline surface found");
		}
		if (!ents.Values.Any((Entity x) => x.Type == "SHAPE_DEFINITION_REPRESENTATION"))
		{
			errors.Add("no SHAPE_DEFINITION_REPRESENTATION (the geometry is not attached to a product)");
		}
		MeshData meshData = new MeshData(verts.ToArray(), tris.ToArray());
		var (volume, flag3, _) = MeshWeld.VolumeAndClosure(meshData);
		if (num > 0 && !flag3)
		{
			errors.Add("the solid's faces do not close into an oriented manifold (an edge is not shared by exactly two faces in opposite directions)");
		}
		return new StepModel(meshData, new StepReport(schema, unitName, metersPerUnit, ents.Values.Count((Entity x) => x.Type == "CARTESIAN_POINT"), faceCount, loops, num, shells, openShells, ents.Count, num2, errors), volume);
		void CheckRefs(Entity en, IEnumerable<Node> nodes)
		{
			foreach (Node node in nodes)
			{
				if (node.Kind == "r" && !ents.ContainsKey(node.Ref))
				{
					errors.Add($"#{en.Id} refers to missing #{node.Ref}");
				}
				string kind = node.Kind;
				if ((kind == "l" || kind == "t") ? true : false)
				{
					CheckRefs(en, node.Items);
				}
			}
		}
		List<int>? LoopVertices(Entity loop)
		{
			if (loop.Type == "POLY_LOOP")
			{
				return loop.Args[1].Items.Select((Node r) => V(Pt(r.Ref))).ToList();
			}
			if (loop.Type == "EDGE_LOOP")
			{
				List<int> list4 = new List<int>();
				foreach (Node item4 in loop.Args[1].Items)
				{
					if (!ents.TryGetValue(item4.Ref, out Entity value6) || value6.Type != "ORIENTED_EDGE")
					{
						errors.Add($"#{loop.Id}: loop member #{item4.Ref} is not an ORIENTED_EDGE");
						return null;
					}
					if (!ents.TryGetValue(value6.Args[3].Ref, out Entity value7) || value7.Type != "EDGE_CURVE")
					{
						errors.Add($"#{value6.Id}: edge element is not an EDGE_CURVE");
						return null;
					}
					bool num3 = value6.Args[4].Text == "T";
					int @ref = value7.Args[1].Ref;
					int ref2 = value7.Args[2].Ref;
					int key2 = (num3 ? @ref : ref2);
					if (!ents.TryGetValue(key2, out Entity value8) || value8.Type != "VERTEX_POINT")
					{
						errors.Add($"#{value7.Id}: edge vertex is not a VERTEX_POINT");
						return null;
					}
					list4.Add(V(Pt(value8.Args[1].Ref)));
				}
				for (int i = 0; i < loop.Args[1].Items.Count; i++)
				{
					Entity entity = ents[loop.Args[1].Items[i].Ref];
					Entity entity2 = ents[entity.Args[3].Ref];
					int num4 = ((entity.Args[4].Text == "T") ? entity2.Args[2].Ref : entity2.Args[1].Ref);
					Entity entity3 = ents[loop.Args[1].Items[(i + 1) % loop.Args[1].Items.Count].Ref];
					Entity entity4 = ents[entity3.Args[3].Ref];
					int num5 = ((entity3.Args[4].Text == "T") ? entity4.Args[1].Ref : entity4.Args[2].Ref);
					if (num4 != num5)
					{
						errors.Add($"#{loop.Id}: edges do not chain at #{entity.Id}");
						break;
					}
				}
				return list4;
			}
			errors.Add($"#{loop.Id}: unsupported loop type {loop.Type}");
			return null;
		}
		double[] Pt(int id)
		{
			if (!ents.TryGetValue(id, out Entity value5) || value5.Type != "CARTESIAN_POINT")
			{
				errors.Add($"#{id} is not a CARTESIAN_POINT");
				return new double[3];
			}
			List<Node> items = value5.Args[1].Items;
			if (items.Count == 3)
			{
				return new double[3]
				{
					items[0].Num,
					items[1].Num,
					items[2].Num
				};
			}
			errors.Add($"#{id}: point does not have 3 coordinates");
			return new double[3];
		}
		void ReadFace(Entity face)
		{
			faceCount++;
			List<Node> items2 = face.Args[1].Items;
			List<Entity> list5 = (from b in items2
				select ents.GetValueOrDefault(b.Ref) into b
				where b != null && b.Type == "FACE_OUTER_BOUND"
				select b).ToList();
			if (list5.Count != 1 || items2.Count != 1)
			{
				errors.Add($"#{face.Id}: faces with holes are not produced by this writer ({items2.Count} bounds)");
			}
			else
			{
				Entity entity5 = list5[0];
				bool flag4 = entity5.Args[2].Text == "T";
				if (ents.TryGetValue(entity5.Args[1].Ref, out Entity value9))
				{
					loops++;
					List<int> list6 = LoopVertices(value9);
					if (list6 == null || list6.Count < 3)
					{
						errors.Add($"#{face.Id}: loop has fewer than 3 vertices");
					}
					else
					{
						bool flag5 = true;
						if (face.Type == "ADVANCED_FACE" || face.Type == "FACE_SURFACE")
						{
							flag5 = face.Args[3].Text == "T";
						}
						if (!flag4 ^ !flag5)
						{
							list6.Reverse();
						}
						for (int j = 1; j + 1 < list6.Count; j++)
						{
							tris.Add(list6[0]);
							tris.Add(list6[j]);
							tris.Add(list6[j + 1]);
						}
					}
				}
			}
		}
		void ReadShell(Entity shell)
		{
			shells++;
			if (shell.Type == "OPEN_SHELL")
			{
				openShells++;
			}
			foreach (Node item5 in shell.Args[1].Items)
			{
				if (!ents.TryGetValue(item5.Ref, out Entity value10) || (value10.Type != "FACE" && value10.Type != "ADVANCED_FACE" && value10.Type != "FACE_SURFACE"))
				{
					errors.Add($"#{shell.Id}: member #{item5.Ref} is not a face");
				}
				else
				{
					ReadFace(value10);
				}
			}
		}
		int V(double[] p)
		{
			(double, double, double) key = (p[0] + 0.0, p[1] + 0.0, p[2] + 0.0);
			if (!vmap.TryGetValue(key, out var value4))
			{
				value4 = verts.Count / 3;
				vmap[key] = value4;
				verts.Add(key.Item1);
				verts.Add(key.Item2);
				verts.Add(key.Item3);
			}
			return value4;
		}
	}

	public static List<NurbsSurfaceData> ReadSurfaces(string path)
	{
		List<string> errors = new List<string>();
		string header;
		Dictionary<int, Entity> dictionary = Parse(File.ReadAllText(path), errors, out header);
		List<NurbsSurfaceData> list = new List<NurbsSurfaceData>();
		foreach (Entity item in from x in dictionary.Values
			orderby x.Id
			where x.Is("B_SPLINE_SURFACE_WITH_KNOTS")
			select x)
		{
			double[] weights = null;
			string text = "";
			int @int;
			int int2;
			List<Node> items;
			List<Node> items2;
			List<Node> items3;
			List<Node> items4;
			List<Node> items5;
			if (item.Parts.Count == 1)
			{
				List<Node> args = item.Args;
				text = args[0].Text;
				@int = args[1].Int;
				int2 = args[2].Int;
				items = args[3].Items;
				items2 = args[8].Items;
				items3 = args[9].Items;
				items4 = args[10].Items;
				items5 = args[11].Items;
			}
			else
			{
				List<Node> list2 = item.ArgsOf("B_SPLINE_SURFACE");
				List<Node>? list3 = item.ArgsOf("B_SPLINE_SURFACE_WITH_KNOTS");
				@int = list2[0].Int;
				int2 = list2[1].Int;
				items = list2[2].Items;
				items2 = list3[0].Items;
				items3 = list3[1].Items;
				items4 = list3[2].Items;
				items5 = list3[3].Items;
				List<Node> list4 = item.ArgsOf("RATIONAL_B_SPLINE_SURFACE");
				if (list4 != null)
				{
					weights = list4[0].Items.SelectMany((Node r) => r.Items.Select((Node x) => x.Num)).ToArray();
				}
				text = item.ArgsOf("REPRESENTATION_ITEM")?[0].Text ?? "";
			}
			int count = items.Count;
			int count2 = items[0].Items.Count;
			double[] array = new double[3 * count * count2];
			for (int i = 0; i < count; i++)
			{
				for (int j = 0; j < count2; j++)
				{
					List<Node> items6 = dictionary[items[i].Items[j].Ref].Args[1].Items;
					for (int l = 0; l < 3; l++)
					{
						array[3 * (i * count2 + j) + l] = items6[l].Num;
					}
				}
			}
			list.Add(new NurbsSurfaceData(@int, int2, count, count2, Expand(items2, items4), Expand(items3, items5), array, weights, text));
		}
		return list;
		static double[] Expand(List<Node> m, List<Node> k)
		{
			List<double> list5 = new List<double>();
			for (int n = 0; n < m.Count; n++)
			{
				for (int num = 0; num < m[n].Int; num++)
				{
					list5.Add(k[n].Num);
				}
			}
			return list5.ToArray();
		}
	}
}
