using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.IO;

public sealed class Drawing2D
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	public string? Credit { get; set; }

	public List<DrawLayer> Layers { get; } = new List<DrawLayer>();


	public List<DrawItem> Items { get; } = new List<DrawItem>();


	private static string D(double v)
	{
		return v.ToString("R", Inv);
	}

	public Drawing2D WithCredit(string? attribution)
	{
		Credit = attribution;
		return this;
	}

	public Drawing2D Layer(string name, int aci = 7, string hex = "#000000")
	{
		string name2 = name;
		ValidateName(name2);
		if (!Layers.Any((DrawLayer l) => l.Name == name2))
		{
			Layers.Add(new DrawLayer(name2, aci, hex));
		}
		return this;
	}

	private static void ValidateName(string name)
	{
		if (string.IsNullOrEmpty(name) || name.Length > 255 || name.IndexOfAny(new char[15]
		{
			'<', '>', '/', '\\', '"', ':', ';', '?', '*', '|',
			',', '=', '`', '\n', '\r'
		}) >= 0)
		{
			throw new ArgumentException("invalid layer name '" + name + "'");
		}
	}

	public Drawing2D Add(DrawItem item)
	{
		DrawItem item2 = item;
		if (!Layers.Any((DrawLayer l) => l.Name == item2.Layer))
		{
			Layer(item2.Layer);
		}
		Items.Add(item2);
		return this;
	}

	public Drawing2D Polyline(string layer, IEnumerable<(double x, double y)> pts, bool closed = false, double elevation = 0.0)
	{
		return Add(new DrawPolyline(layer, pts.ToList(), closed, elevation));
	}

	public Drawing2D Polyline3D(string layer, IEnumerable<(double x, double y, double z)> pts, bool closed = false)
	{
		List<(double, double, double)> source = pts.ToList();
		return Add(new DrawPolyline(layer, source.Select<(double, double, double), (double, double)>(((double x, double y, double z) p) => (x: p.x, y: p.y)).ToList(), closed, 0.0, source.Select<(double, double, double), double>(((double x, double y, double z) p) => p.z).ToList()));
	}

	public Drawing2D Line(string layer, double x0, double y0, double x1, double y1)
	{
		return Add(new DrawLine(layer, x0, y0, x1, y1));
	}

	public Drawing2D Text(string layer, double x, double y, double h, double rot, string text, bool centered = false)
	{
		return Add(new DrawText(layer, x, y, h, rot, text, centered));
	}

	public (double x0, double y0, double x1, double y1) Bounds()
	{
		double x2 = double.MaxValue;
		double y2 = double.MaxValue;
		double x3 = double.MinValue;
		double y3 = double.MinValue;
		foreach (DrawItem item in Items)
		{
			if (!(item is DrawPolyline drawPolyline))
			{
				if (!(item is DrawLine drawLine))
				{
					if (item is DrawText drawText)
					{
						P(drawText.X, drawText.Y);
					}
				}
				else
				{
					P(drawLine.X0, drawLine.Y0);
					P(drawLine.X1, drawLine.Y1);
				}
				continue;
			}
			foreach (var point in drawPolyline.Points)
			{
				P(point.x, point.y);
			}
		}
		if (!(x2 > x3))
		{
			return (x0: x2, y0: y2, x1: x3, y1: y3);
		}
		return (x0: 0.0, y0: 0.0, x1: 1.0, y1: 1.0);
		void P(double x, double y)
		{
			x2 = Math.Min(x2, x);
			x3 = Math.Max(x3, x);
			y2 = Math.Min(y2, y);
			y3 = Math.Max(y3, y);
		}
	}

	public void WriteDxf(string path, DxfVersion version = DxfVersion.R2000)
	{
		using StreamWriter streamWriter = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
		{
			NewLine = "\n"
		};
		streamWriter.Write(ToDxf(version));
	}

	public string ToDxf(DxfVersion version = DxfVersion.R2000)
	{
		StringBuilder sb = new StringBuilder();
		List<DrawLayer> list = ((Layers.Count > 0) ? Layers.ToList() : new List<DrawLayer>
		{
			new DrawLayer("0", 7, "#000000")
		});
		if (Credit != null && !list.Any((DrawLayer l) => l.Name == "CREDIT"))
		{
			list.Add(new DrawLayer("CREDIT", 8, "#666666"));
		}
		if (!list.Any((DrawLayer l) => l.Name == "0"))
		{
			list.Insert(0, new DrawLayer("0", 7, "#000000"));
		}
		(double x0, double y0, double x1, double y1) tuple = Bounds();
		double item = tuple.x0;
		double item2 = tuple.y0;
		double item3 = tuple.x1;
		double item4 = tuple.y1;
		bool flag = version == DxfVersion.R2000;
		int handle = 48;
		G(0, "SECTION");
		G(2, "HEADER");
		G(9, "$ACADVER");
		G(1, flag ? "AC1015" : "AC1009");
		if (flag)
		{
			G(9, "$HANDSEED");
			G(5, "FFFFF");
		}
		G(9, "$INSUNITS");
		G(70, "6");
		G(9, "$EXTMIN");
		G(10, D(item));
		G(20, D(item2));
		G(30, "0");
		G(9, "$EXTMAX");
		G(10, D(item3));
		G(20, D(item4));
		G(30, "0");
		G(0, "ENDSEC");
		if (flag)
		{
			G(0, "SECTION");
			G(2, "CLASSES");
			G(0, "ENDSEC");
		}
		G(0, "SECTION");
		G(2, "TABLES");
		if (flag)
		{
			G(0, "TABLE");
			G(2, "VPORT");
			G(5, "8");
			G(100, "AcDbSymbolTable");
			G(70, "0");
			G(0, "ENDTAB");
		}
		G(0, "TABLE");
		G(2, "LTYPE");
		if (flag)
		{
			G(5, "5");
			G(100, "AcDbSymbolTable");
		}
		G(70, "1");
		G(0, "LTYPE");
		if (flag)
		{
			G(5, "14");
			G(100, "AcDbSymbolTableRecord");
			G(100, "AcDbLinetypeTableRecord");
		}
		G(2, "CONTINUOUS");
		G(70, "0");
		G(3, "Solid line");
		G(72, "65");
		G(73, "0");
		G(40, "0.0");
		G(0, "ENDTAB");
		G(0, "TABLE");
		G(2, "LAYER");
		if (flag)
		{
			G(5, "2");
			G(100, "AcDbSymbolTable");
		}
		G(70, list.Count.ToString(Inv));
		foreach (DrawLayer item5 in list)
		{
			G(0, "LAYER");
			if (flag)
			{
				G(5, H());
				G(100, "AcDbSymbolTableRecord");
				G(100, "AcDbLayerTableRecord");
			}
			G(2, item5.Name);
			G(70, "0");
			G(62, item5.Aci.ToString(Inv));
			G(6, "CONTINUOUS");
		}
		G(0, "ENDTAB");
		G(0, "TABLE");
		G(2, "STYLE");
		if (flag)
		{
			G(5, "3");
			G(100, "AcDbSymbolTable");
		}
		G(70, "1");
		G(0, "STYLE");
		if (flag)
		{
			G(5, "15");
			G(100, "AcDbSymbolTableRecord");
			G(100, "AcDbTextStyleTableRecord");
		}
		G(2, "STANDARD");
		G(70, "0");
		G(40, "0.0");
		G(41, "1.0");
		G(50, "0.0");
		G(71, "0");
		G(42, "2.5");
		G(3, "txt");
		G(4, "");
		G(0, "ENDTAB");
		if (flag)
		{
			G(0, "TABLE");
			G(2, "VIEW");
			G(5, "6");
			G(100, "AcDbSymbolTable");
			G(70, "0");
			G(0, "ENDTAB");
			G(0, "TABLE");
			G(2, "UCS");
			G(5, "7");
			G(100, "AcDbSymbolTable");
			G(70, "0");
			G(0, "ENDTAB");
			G(0, "TABLE");
			G(2, "APPID");
			G(5, "9");
			G(100, "AcDbSymbolTable");
			G(70, "1");
			G(0, "APPID");
			G(5, "16");
			G(100, "AcDbSymbolTableRecord");
			G(100, "AcDbRegAppTableRecord");
			G(2, "ACAD");
			G(70, "0");
			G(0, "ENDTAB");
			G(0, "TABLE");
			G(2, "DIMSTYLE");
			G(5, "A");
			G(100, "AcDbSymbolTable");
			G(70, "0");
			G(100, "AcDbDimStyleTable");
			G(0, "ENDTAB");
			G(0, "TABLE");
			G(2, "BLOCK_RECORD");
			G(5, "1");
			G(100, "AcDbSymbolTable");
			G(70, "2");
			G(0, "BLOCK_RECORD");
			G(5, "17");
			G(100, "AcDbSymbolTableRecord");
			G(100, "AcDbBlockTableRecord");
			G(2, "*Model_Space");
			G(0, "BLOCK_RECORD");
			G(5, "18");
			G(100, "AcDbSymbolTableRecord");
			G(100, "AcDbBlockTableRecord");
			G(2, "*Paper_Space");
			G(0, "ENDTAB");
		}
		G(0, "ENDSEC");
		G(0, "SECTION");
		G(2, "BLOCKS");
		if (flag)
		{
			G(0, "BLOCK");
			G(5, "19");
			G(100, "AcDbEntity");
			G(8, "0");
			G(100, "AcDbBlockBegin");
			G(2, "*Model_Space");
			G(70, "0");
			G(10, "0");
			G(20, "0");
			G(30, "0");
			G(3, "*Model_Space");
			G(1, "");
			G(0, "ENDBLK");
			G(5, "1A");
			G(100, "AcDbEntity");
			G(8, "0");
			G(100, "AcDbBlockEnd");
			G(0, "BLOCK");
			G(5, "1B");
			G(100, "AcDbEntity");
			G(67, "1");
			G(8, "0");
			G(100, "AcDbBlockBegin");
			G(2, "*Paper_Space");
			G(70, "0");
			G(10, "0");
			G(20, "0");
			G(30, "0");
			G(3, "*Paper_Space");
			G(1, "");
			G(0, "ENDBLK");
			G(5, "1C");
			G(100, "AcDbEntity");
			G(67, "1");
			G(8, "0");
			G(100, "AcDbBlockEnd");
		}
		G(0, "ENDSEC");
		G(0, "SECTION");
		G(2, "ENTITIES");
		foreach (DrawItem item6 in Items)
		{
			if (!(item6 is DrawPolyline drawPolyline))
			{
				if (!(item6 is DrawLine drawLine))
				{
					if (item6 is DrawText drawText)
					{
						G(0, "TEXT");
						if (flag)
						{
							G(5, H());
							G(330, "17");
							G(100, "AcDbEntity");
						}
						G(8, drawText.Layer);
						if (flag)
						{
							G(100, "AcDbText");
						}
						G(10, D(drawText.X));
						G(20, D(drawText.Y));
						G(30, "0");
						G(40, D(drawText.Height));
						G(1, Clean(drawText.Text));
						if (drawText.RotationDeg != 0.0)
						{
							G(50, D(drawText.RotationDeg));
						}
						G(7, "STANDARD");
						if (drawText.Centered)
						{
							G(72, "1");
							G(11, D(drawText.X));
							G(21, D(drawText.Y));
							G(31, "0");
						}
						if (flag)
						{
							G(100, "AcDbText");
						}
						_ = drawText.Centered && flag;
					}
				}
				else
				{
					G(0, "LINE");
					if (flag)
					{
						G(5, H());
						G(330, "17");
						G(100, "AcDbEntity");
					}
					G(8, drawLine.Layer);
					if (flag)
					{
						G(100, "AcDbLine");
					}
					G(10, D(drawLine.X0));
					G(20, D(drawLine.Y0));
					G(30, "0");
					G(11, D(drawLine.X1));
					G(21, D(drawLine.Y1));
					G(31, "0");
				}
				continue;
			}
			if (flag)
			{
				G(0, "LWPOLYLINE");
				G(5, H());
				G(330, "17");
				G(100, "AcDbEntity");
				G(8, drawPolyline.Layer);
				G(100, "AcDbPolyline");
				G(90, drawPolyline.Points.Count.ToString(Inv));
				G(70, drawPolyline.Closed ? "1" : "0");
				G(43, "0.0");
				if (drawPolyline.Elevation != 0.0)
				{
					G(38, D(drawPolyline.Elevation));
				}
				foreach (var point in drawPolyline.Points)
				{
					G(10, D(point.x));
					G(20, D(point.y));
				}
				continue;
			}
			DrawPolyline drawPolyline2 = drawPolyline;
			bool flag2 = drawPolyline2.Z != null;
			G(0, "POLYLINE");
			G(8, drawPolyline2.Layer);
			G(66, "1");
			G(10, "0");
			G(20, "0");
			G(30, flag2 ? "0" : D(drawPolyline2.Elevation));
			G(70, ((flag2 ? 8 : 0) | (drawPolyline2.Closed ? 1 : 0)).ToString(Inv));
			for (int i = 0; i < drawPolyline2.Points.Count; i++)
			{
				G(0, "VERTEX");
				G(8, drawPolyline2.Layer);
				G(10, D(drawPolyline2.Points[i].x));
				G(20, D(drawPolyline2.Points[i].y));
				G(30, D(flag2 ? drawPolyline2.Z[i] : drawPolyline2.Elevation));
				if (flag2)
				{
					G(70, "32");
				}
			}
			G(0, "SEQEND");
			G(8, drawPolyline2.Layer);
		}
		if (Credit != null)
		{
			double val = Math.Max(item3 - item, 1E-09);
			double val2 = Math.Max(item4 - item2, 1E-09);
			double num = Math.Max(val, val2) * 0.012;
			G(0, "TEXT");
			if (flag)
			{
				G(5, H());
				G(330, "17");
				G(100, "AcDbEntity");
			}
			G(8, "CREDIT");
			if (flag)
			{
				G(100, "AcDbText");
			}
			G(10, D(item));
			G(20, D(item2 - num * 3.0));
			G(30, "0");
			G(40, D(num));
			G(1, Terra.Core.Credit.Ascii(Credit));
			G(7, "STANDARD");
			if (flag)
			{
				G(100, "AcDbText");
			}
		}
		G(0, "ENDSEC");
		if (flag)
		{
			G(0, "SECTION");
			G(2, "OBJECTS");
			G(0, "DICTIONARY");
			G(5, "1D");
			G(100, "AcDbDictionary");
			G(281, "1");
			G(3, "ACAD_GROUP");
			G(350, "1E");
			G(0, "DICTIONARY");
			G(5, "1E");
			G(330, "1D");
			G(100, "AcDbDictionary");
			G(281, "1");
			G(0, "ENDSEC");
		}
		G(0, "EOF");
		if (Credit == null)
		{
			return sb.ToString();
		}
		return Terra.Core.Credit.DxfComment(sb.ToString(), Credit);
		void G(int code, string v)
		{
			sb.Append(code.ToString(Inv).PadLeft(3)).Append('\n').Append(v)
				.Append('\n');
		}
		string H()
		{
			return handle++.ToString("X", Inv);
		}
	}

	private static string Clean(string s)
	{
		return s.Replace("\r", " ").Replace("\n", " ");
	}

	public string ToSvg(double marginFraction = 0.05, int widthPx = 800, double? strokePx = 1.0)
	{
		(double x0, double y0, double x1, double y1) tuple = Bounds();
		double item = tuple.x0;
		double item2 = tuple.y0;
		double item3 = tuple.x1;
		double item4 = tuple.y1;
		double num = Math.Max(item3 - item, 1E-09);
		double num2 = Math.Max(item4 - item2, 1E-09);
		double num3 = Math.Max(num, num2) * marginFraction;
		double v = item - num3;
		double v2 = 0.0 - (item4 + num3);
		double num4 = num + 2.0 * num3;
		double num5 = num2 + 2.0 * num3;
		int value = Math.Max(1, (int)Math.Round((double)widthPx * num5 / num4));
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(74, 6, stringBuilder2);
		handler.AppendLiteral("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"");
		handler.AppendFormatted(widthPx);
		handler.AppendLiteral("\" height=\"");
		handler.AppendFormatted(value);
		handler.AppendLiteral("\" viewBox=\"");
		handler.AppendFormatted(D(v));
		handler.AppendLiteral(" ");
		handler.AppendFormatted(D(v2));
		handler.AppendLiteral(" ");
		handler.AppendFormatted(D(num4));
		handler.AppendLiteral(" ");
		handler.AppendFormatted(D(num5));
		handler.AppendLiteral("\">\n");
		stringBuilder3.Append(ref handler);
		string value2 = (strokePx.HasValue ? (" stroke-width=\"" + D(strokePx.Value) + "\" vector-effect=\"non-scaling-stroke\"") : (" stroke-width=\"" + D(Math.Max(num, num2) / 1000.0) + "\""));
		foreach (DrawLayer layer in Layers)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(46, 3, stringBuilder2);
			handler.AppendLiteral("<g id=\"");
			handler.AppendFormatted(Xml(layer.Name));
			handler.AppendLiteral("\" data-layer=\"");
			handler.AppendFormatted(Xml(layer.Name));
			handler.AppendLiteral("\" stroke=\"");
			handler.AppendFormatted(layer.Hex);
			handler.AppendLiteral("\" fill=\"none\">\n");
			stringBuilder4.Append(ref handler);
			foreach (DrawItem item5 in Items.Where((DrawItem i) => i.Layer == layer.Name))
			{
				if (!(item5 is DrawPolyline drawPolyline))
				{
					if (!(item5 is DrawLine drawLine))
					{
						if (item5 is DrawText drawText)
						{
							stringBuilder2 = stringBuilder;
							StringBuilder stringBuilder5 = stringBuilder2;
							handler = new StringBuilder.AppendInterpolatedStringHandler(108, 7, stringBuilder2);
							handler.AppendLiteral("<text transform=\"translate(");
							handler.AppendFormatted(D(drawText.X));
							handler.AppendLiteral(" ");
							handler.AppendFormatted(D(0.0 - drawText.Y));
							handler.AppendLiteral(") rotate(");
							handler.AppendFormatted(D(0.0 - drawText.RotationDeg));
							handler.AppendLiteral(")\" font-size=\"");
							handler.AppendFormatted(D(drawText.Height));
							handler.AppendLiteral("\" font-family=\"sans-serif\" fill=\"");
							handler.AppendFormatted(layer.Hex);
							handler.AppendLiteral("\" stroke=\"none\"");
							handler.AppendFormatted(drawText.Centered ? " text-anchor=\"middle\" dominant-baseline=\"central\"" : "");
							handler.AppendLiteral(">");
							handler.AppendFormatted(Xml(drawText.Text));
							handler.AppendLiteral("</text>\n");
							stringBuilder5.Append(ref handler);
						}
					}
					else
					{
						stringBuilder2 = stringBuilder;
						StringBuilder stringBuilder6 = stringBuilder2;
						handler = new StringBuilder.AppendInterpolatedStringHandler(32, 5, stringBuilder2);
						handler.AppendLiteral("<line x1=\"");
						handler.AppendFormatted(D(drawLine.X0));
						handler.AppendLiteral("\" y1=\"");
						handler.AppendFormatted(D(0.0 - drawLine.Y0));
						handler.AppendLiteral("\" x2=\"");
						handler.AppendFormatted(D(drawLine.X1));
						handler.AppendLiteral("\" y2=\"");
						handler.AppendFormatted(D(0.0 - drawLine.Y1));
						handler.AppendLiteral("\"");
						handler.AppendFormatted(value2);
						handler.AppendLiteral("/>\n");
						stringBuilder6.Append(ref handler);
					}
				}
				else
				{
					stringBuilder.Append(drawPolyline.Closed ? "<polygon" : "<polyline").Append(" points=\"").Append(string.Join(" ", drawPolyline.Points.Select(((double x, double y) q) => D(q.x) + "," + D(0.0 - q.y))))
						.Append('"')
						.Append(value2)
						.Append("/>\n");
				}
			}
			stringBuilder.Append("</g>\n");
		}
		if (Credit != null)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder7 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(111, 4, stringBuilder2);
			handler.AppendLiteral("<text x=\"");
			handler.AppendFormatted(D(item));
			handler.AppendLiteral("\" y=\"");
			handler.AppendFormatted(D(0.0 - (item2 - num3 * 0.5)));
			handler.AppendLiteral("\" font-size=\"");
			handler.AppendFormatted(D(Math.Max(num, num2) * 0.012));
			handler.AppendLiteral("\" font-family=\"sans-serif\" fill=\"#666666\" stroke=\"none\" data-layer=\"CREDIT\">");
			handler.AppendFormatted(Xml(Terra.Core.Credit.Line(Credit)));
			handler.AppendLiteral("</text>\n");
			stringBuilder7.Append(ref handler);
		}
		string text = stringBuilder.Append("</svg>\n").ToString();
		if (Credit == null)
		{
			return text;
		}
		return Terra.Core.Credit.SvgDesc(text, Credit);
	}

	public void WriteSvg(string path, int widthPx = 800)
	{
		File.WriteAllText(path, ToSvg(0.05, widthPx, 1.0), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
	}

	private static string Xml(string s)
	{
		return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
			.Replace("\"", "&quot;");
	}
}
