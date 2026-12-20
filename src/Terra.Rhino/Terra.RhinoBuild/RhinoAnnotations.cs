using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.CompilerServices;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Core;
using Terra.Pipeline;
using Terra.Style;

namespace Terra.RhinoBuild;

public static class RhinoAnnotations
{
	public sealed class Options
	{
		public bool Legend { get; set; } = true;


		public bool ScaleBar { get; set; } = true;


		public bool NorthArrow { get; set; } = true;


		public bool TitleBlock { get; set; } = true;


		public string Title { get; set; } = "";


		public int LegendSteps { get; set; } = 8;


		public string FontName { get; set; } = "Arial";

	}

	private static class SurfaceModeLabel
	{
		public const SurfaceMode Exact = SurfaceMode.ExactGrid;
	}

	public static double NiceLength(double target)
	{
		if (target <= 0.0 || double.IsNaN(target))
		{
			return 1.0;
		}
		double num = Math.Pow(10.0, Math.Floor(Math.Log10(target)));
		double num2 = target / num;
		return (double)((num2 >= 5.0) ? 5 : ((!(num2 >= 2.0)) ? 1 : 2)) * num;
	}

	public static List<Guid> Add(RhinoDoc doc, PipelineResult res, Point3d at, Options? o = null, string? jobId = null)
	{
		//IL_0058: Unknown result type (might be due to invalid IL or missing references)
		//IL_005d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Expected O, but got Unknown
		//IL_084b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0850: Unknown result type (might be due to invalid IL or missing references)
		//IL_0871: Unknown result type (might be due to invalid IL or missing references)
		//IL_0873: Unknown result type (might be due to invalid IL or missing references)
		//IL_0877: Unknown result type (might be due to invalid IL or missing references)
		//IL_087c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0881: Unknown result type (might be due to invalid IL or missing references)
		//IL_0883: Unknown result type (might be due to invalid IL or missing references)
		//IL_0885: Unknown result type (might be due to invalid IL or missing references)
		//IL_0889: Unknown result type (might be due to invalid IL or missing references)
		//IL_0897: Unknown result type (might be due to invalid IL or missing references)
		//IL_089c: Unknown result type (might be due to invalid IL or missing references)
		//IL_08a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_08b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_08b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_08ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_08bc: Unknown result type (might be due to invalid IL or missing references)
		//IL_08c0: Unknown result type (might be due to invalid IL or missing references)
		//IL_08ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_08d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_08d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_08dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_08ea: Unknown result type (might be due to invalid IL or missing references)
		//IL_08ef: Unknown result type (might be due to invalid IL or missing references)
		//IL_08f4: Unknown result type (might be due to invalid IL or missing references)
		//IL_08fb: Unknown result type (might be due to invalid IL or missing references)
		//IL_08fd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0904: Unknown result type (might be due to invalid IL or missing references)
		//IL_0906: Unknown result type (might be due to invalid IL or missing references)
		//IL_090a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0918: Unknown result type (might be due to invalid IL or missing references)
		//IL_091d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0922: Unknown result type (might be due to invalid IL or missing references)
		//IL_0926: Unknown result type (might be due to invalid IL or missing references)
		//IL_0934: Unknown result type (might be due to invalid IL or missing references)
		//IL_0939: Unknown result type (might be due to invalid IL or missing references)
		//IL_093e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0945: Unknown result type (might be due to invalid IL or missing references)
		//IL_0947: Unknown result type (might be due to invalid IL or missing references)
		//IL_096f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0971: Unknown result type (might be due to invalid IL or missing references)
		//IL_0995: Unknown result type (might be due to invalid IL or missing references)
		//IL_0997: Unknown result type (might be due to invalid IL or missing references)
		//IL_099b: Unknown result type (might be due to invalid IL or missing references)
		//IL_09a9: Unknown result type (might be due to invalid IL or missing references)
		//IL_09ae: Unknown result type (might be due to invalid IL or missing references)
		//IL_0592: Unknown result type (might be due to invalid IL or missing references)
		//IL_0597: Unknown result type (might be due to invalid IL or missing references)
		//IL_059c: Unknown result type (might be due to invalid IL or missing references)
		//IL_05b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_05d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_064f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0654: Unknown result type (might be due to invalid IL or missing references)
		//IL_066e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0673: Unknown result type (might be due to invalid IL or missing references)
		//IL_069a: Unknown result type (might be due to invalid IL or missing references)
		//IL_069f: Unknown result type (might be due to invalid IL or missing references)
		//IL_06c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_06c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_06df: Unknown result type (might be due to invalid IL or missing references)
		//IL_06e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_0728: Unknown result type (might be due to invalid IL or missing references)
		//IL_07c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0524: Unknown result type (might be due to invalid IL or missing references)
		//IL_038a: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_03bc: Unknown result type (might be due to invalid IL or missing references)
		//IL_03fb: Unknown result type (might be due to invalid IL or missing references)
		//IL_0415: Unknown result type (might be due to invalid IL or missing references)
		//IL_041a: Unknown result type (might be due to invalid IL or missing references)
		//IL_041f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0424: Unknown result type (might be due to invalid IL or missing references)
		//IL_0434: Unknown result type (might be due to invalid IL or missing references)
		//IL_0444: Unknown result type (might be due to invalid IL or missing references)
		//IL_04ad: Unknown result type (might be due to invalid IL or missing references)
		//IL_04d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_04dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0bd6: Unknown result type (might be due to invalid IL or missing references)
		//IL_0bfa: Unknown result type (might be due to invalid IL or missing references)
		//IL_0bff: Unknown result type (might be due to invalid IL or missing references)
		RhinoDoc doc2 = doc;
		Options o2 = o;
		if (o2 == null)
		{
			o2 = new Options();
		}
		List<Guid> ids = new List<Guid>();
		int layerIndex = RhinoBuilders.EnsureLayer(doc2, RhinoBuilders.ExagLayer("Terrain::Annotations", res.Transform.Exaggeration), Color.DimGray);
		ObjectAttributes attrs = new ObjectAttributes
		{
			LayerIndex = layerIndex
		};
		ModelPart modelPart = res.Parts[0];
		double num = ((res.Transform.Scale == 0.0) ? 1.0 : res.Transform.Scale);
		double num2 = double.MaxValue;
		double num3 = double.MinValue;
		double num4 = double.MaxValue;
		double num5 = double.MinValue;
		double val = double.MaxValue;
		double val2 = double.MinValue;
		for (int i = 0; i + 2 < modelPart.Surface.Vertices.Length; i += 3)
		{
			(double X, double Y, double Z) tuple = res.Transform.Apply(modelPart.Surface.Vertices[i], modelPart.Surface.Vertices[i + 1], modelPart.Surface.Vertices[i + 2]);
			double item = tuple.X;
			double item2 = tuple.Y;
			double item3 = tuple.Z;
			num2 = Math.Min(num2, item);
			num3 = Math.Max(num3, item);
			num4 = Math.Min(num4, item2);
			num5 = Math.Max(num5, item2);
			val = Math.Min(val, item3);
			val2 = Math.Max(val2, item3);
		}
		double num6 = num3 - num2;
		double num7 = Math.Max(num6, num5 - num4) * 0.02;
		Point3d val3 = default(Point3d);
		((Point3d)(ref val3))._002Ector(num2, num4 - num7 * 3.0, ((Point3d)(ref at)).Z);
		StampInfo stamp = RhinoStamp.From(res, jobId ?? "");
		string text = VerticalLabel(res);
		if (o2.Legend)
		{
			double num8 = double.MaxValue;
			double num9 = double.MinValue;
			foreach (ModelPart part in res.Parts)
			{
				for (int k = 2; k < part.Surface.Vertices.Length; k += 3)
				{
					num8 = Math.Min(num8, part.Surface.Vertices[k]);
					num9 = Math.Max(num9, part.Surface.Vertices[k]);
				}
			}
			if (num8 > num9)
			{
				num8 = 0.0;
				num9 = 1.0;
			}
			double num10 = num7 * 1.5;
			Point3d val4 = default(Point3d);
			((Point3d)(ref val4))._002Ector(num3 + num7 * 3.0, num4, ((Point3d)(ref at)).Z);
			if (res.Job.ColorMode.Equals("Hypsometric", StringComparison.OrdinalIgnoreCase) || res.Job.ColorMode.Equals("HypsoHillshade", StringComparison.OrdinalIgnoreCase))
			{
				ColorRamp colorRamp = DerivedStage.RampFor(res.Job.Style, num8, num9);
				Txt(text + ((res.Transform.Exaggeration != 1.0) ? $"   vertical x{res.Transform.Exaggeration:0.###}" : ""), val4 + new Vector3d(0.0, num10 * ((double)o2.LegendSteps + 0.4), 0.0), num7, (TextJustification)65537);
				for (int l = 0; l < o2.LegendSteps; l++)
				{
					double z = num8 + (num9 - num8) * (double)l / (double)Math.Max(1, o2.LegendSteps - 1);
					Mesh val5 = Mesh.CreateFromPlane(new Plane(val4 + new Vector3d(0.0, (double)l * num10, 0.0), Vector3d.ZAxis), new Interval(0.0, num10), new Interval(0.0, num10), 1, 1);
					val5.VertexColors.CreateMonotoneMesh(Color.FromArgb(colorRamp.At(z).ToArgb()));
					Add(RhinoStamp.AddMesh(doc2, val5, attrs, stamp, "annotation"));
					Txt(z.ToString("0.0", CultureInfo.InvariantCulture), val4 + new Vector3d(num10 * 1.3, (double)l * num10 + num10 * 0.15, 0.0), num7, (TextJustification)65537);
				}
			}
			else
			{
				Txt("Colours show: " + res.Job.ColorMode + " (not a height ramp, so no height legend)", val4, num7, (TextJustification)65537);
			}
		}
		if (o2.ScaleBar)
		{
			double num11 = NiceLength(num6 / num / 5.0);
			double num12 = num11 * num;
			double y = ((Point3d)(ref val3)).Y;
			for (int m = 0; m < 4; m++)
			{
				Mesh val6 = Mesh.CreateFromPlane(new Plane(new Point3d(((Point3d)(ref val3)).X + (double)m * num12 / 4.0, y, ((Point3d)(ref at)).Z), Vector3d.ZAxis), new Interval(0.0, num12 / 4.0), new Interval(0.0, num7 * 0.6), 1, 1);
				val6.VertexColors.CreateMonotoneMesh((m % 2 == 0) ? Color.Black : Color.White);
				Add(RhinoStamp.AddMesh(doc2, val6, attrs, stamp, "annotation"));
			}
			Add(RhinoStamp.AddPolyline(doc2, (IEnumerable<Point3d>)(object)new Point3d[5]
			{
				new Point3d(((Point3d)(ref val3)).X, y, ((Point3d)(ref at)).Z),
				new Point3d(((Point3d)(ref val3)).X + num12, y, ((Point3d)(ref at)).Z),
				new Point3d(((Point3d)(ref val3)).X + num12, y + num7 * 0.6, ((Point3d)(ref at)).Z),
				new Point3d(((Point3d)(ref val3)).X, y + num7 * 0.6, ((Point3d)(ref at)).Z),
				new Point3d(((Point3d)(ref val3)).X, y, ((Point3d)(ref at)).Z)
			}, attrs, stamp, "annotation"));
			Txt("0", new Point3d(((Point3d)(ref val3)).X, y + num7 * 0.8, ((Point3d)(ref at)).Z), num7, (TextJustification)65538);
			Txt((num11 >= 1000.0) ? $"{num11 / 1000.0:0.###} km" : $"{num11:0.###} m", new Point3d(((Point3d)(ref val3)).X + num12, y + num7 * 0.8, ((Point3d)(ref at)).Z), num7, (TextJustification)65538);
		}
		if (o2.NorthArrow)
		{
			double ang2 = res.Transform.RotationDeg * Math.PI / 180.0;
			double num13 = num7 * 3.0;
			Point3d val7 = default(Point3d);
			((Point3d)(ref val7))._002Ector(num2 + num6 * 0.5, ((Point3d)(ref val3)).Y + num7 * 3.5, ((Point3d)(ref at)).Z);
			Vector3d val8 = Dir(ang2);
			Vector3d val9 = default(Vector3d);
			((Vector3d)(ref val9))._002Ector(((Vector3d)(ref val8)).Y, 0.0 - ((Vector3d)(ref val8)).X, 0.0);
			Point3d val10 = val7 + val8 * num13;
			Point3d val11 = val7 - val8 * num13 * 0.6;
			Add(RhinoStamp.AddPolyline(doc2, (IEnumerable<Point3d>)(object)new Point3d[5]
			{
				val10,
				val7 + val9 * num13 * 0.35 - val8 * num13 * 0.3,
				val11,
				val7 - val9 * num13 * 0.35 - val8 * num13 * 0.3,
				val10
			}, attrs, stamp, "annotation"));
			Add(RhinoStamp.AddLine(doc2, val11, val10, attrs, stamp, "annotation"));
			Txt("N", val10 + val8 * num7 * 0.4, num7 * 1.4, (TextJustification)65538);
		}
		if (o2.TitleBlock)
		{
			string text2 = ((o2.Title.Length > 0) ? o2.Title : (res.Job.Aoi?.Name ?? "Terrain"));
			Point3d val12 = default(Point3d);
			((Point3d)(ref val12))._002Ector(num2 + num6 * 0.6, ((Point3d)(ref val3)).Y, ((Point3d)(ref at)).Z);
			string[] obj = new string[5] { text2, null, null, null, null };
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(16, 4);
			string horizontal = res.Source.Info.Horizontal;
			defaultInterpolatedStringHandler.AppendFormatted((horizontal != null && horizontal.Length > 0 && horizontal != "EPSG:2154") ? horizontal : "Lambert-93 (EPSG:2154)");
			defaultInterpolatedStringHandler.AppendLiteral(", ");
			defaultInterpolatedStringHandler.AppendFormatted(text);
			defaultInterpolatedStringHandler.AppendLiteral("; origin X ");
			defaultInterpolatedStringHandler.AppendFormatted(res.Transform.OriginX, "0.###");
			defaultInterpolatedStringHandler.AppendLiteral(" Y ");
			defaultInterpolatedStringHandler.AppendFormatted(res.Transform.OriginY, "0.###");
			obj[1] = defaultInterpolatedStringHandler.ToStringAndClear();
			obj[2] = $"{((res.Job.Surface.Mode == SurfaceMode.ExactGrid) ? "Exact grid" : res.Job.Surface.Mode.ToString())}; vertical exaggeration {res.Transform.Exaggeration:0.###}";
			obj[3] = res.Job.Verify.Attribution;
			obj[4] = "Terrain Builder " + res.Job.Plugin + "; " + (res.Parts[0].Verification?.StatusBadge ?? "UNVERIFIED");
			string[] array = obj;
			for (int n = 0; n < array.Length; n++)
			{
				Txt(array[n], val12 - new Vector3d(0.0, (double)n * num7 * 1.5, 0.0), (n == 0) ? (num7 * 1.6) : (num7 * 0.9), (TextJustification)65537);
			}
		}
		doc2.Views.Redraw();
		return ids;
		void Add(Guid g)
		{
			if (g != Guid.Empty)
			{
				ids.Add(g);
			}
		}
		static Vector3d Dir(double ang)
		{
			//IL_0016: Unknown result type (might be due to invalid IL or missing references)
			return new Vector3d(0.0 - Math.Sin(ang), Math.Cos(ang), 0.0);
		}
		string Txt(string t, Point3d p, double h, TextJustification j = 65537)
		{
			//IL_0008: Unknown result type (might be due to invalid IL or missing references)
			//IL_0009: Unknown result type (might be due to invalid IL or missing references)
			//IL_000e: Unknown result type (might be due to invalid IL or missing references)
			//IL_0020: Unknown result type (might be due to invalid IL or missing references)
			Add(RhinoStamp.AddText(doc2, t, new Plane(p, Vector3d.ZAxis), h, o2.FontName, j, attrs, stamp, "annotation"));
			return t;
		}
	}

	private static string VerticalLabel(PipelineResult res)
	{
		DatumContext datum = res.Datum;
		string text = ((datum.Offset != 0.0) ? $", {datum.Offset:+0.###;-0.###} m offset" : "");
		if (datum.Mode != HeightMode.Ign69ToEllipsoidal)
		{
			return "altitudes " + (datum.Vertical.Contains("5720") ? "IGN69 (EPSG:5720)" : datum.Vertical) + text;
		}
		return "ellipsoidal heights (RGF93, converted from IGN69)" + text;
	}
}
