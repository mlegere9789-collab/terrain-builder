using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.Surface;

public static class StackBuilder
{
	public const string Documentation = "Stack of sheets for laser cutting. Sheet k lies between z = base + k*T and base + (k+1)*T, where T is the layer thickness; its outline is the boundary of the cells in which the stepped base is at least that high AND the terrain stays above the sheet's top. The exact terrain surface above the last full sheet of each cell (the cap) is not a sheet: it is the verified top surface of the solid. Outer outlines run counter-clockwise, holes clockwise.";

	public static StackResult Build(SurfaceResult top, SolidOptions opt, double? baseElevation = null, bool meshes = true)
	{
		double[] vertices = top.Vertices;
		int[] triangles = top.Triangles;
		List<int> loop = SolidBoundary.Loop(vertices, triangles);
		double num = double.MaxValue;
		for (int i = 2; i < vertices.Length; i += 3)
		{
			num = Math.Min(num, vertices[i]);
		}
		double num2 = baseElevation ?? opt.ResolveBase(num);
		if (!(num2 < num))
		{
			throw new TerraException(new Msg("E410", Severity.Block, "The base elevation must be below the lowest terrain point.", $"base {num2}, lowest {num}", "Choose a lower base."));
		}
		return Build(SteppedPlan.Build(vertices, triangles, loop, num2, opt.Extras.LayerThickness, opt.Extras.StepMinThickness), meshes);
	}

	public static StackResult Build(SteppedPlan plan, bool meshes = true)
	{
		CellLattice lattice = plan.Lattice;
		int nX = lattice.NX;
		int nY = lattice.NY;
		int num = 0;
		int[,] level = plan.Level;
		foreach (int val in level)
		{
			num = Math.Max(num, val);
		}
		List<StackLayer> list = new List<StackLayer>();
		double num2 = 0.0;
		int num3 = 0;
		while (true)
		{
			double z0 = plan.FloorZ(num3);
			double z1 = plan.FloorZ(num3 + 1);
			bool[,] array = new bool[nX, nY];
			int num4 = 0;
			for (int k = 0; k < nX; k++)
			{
				for (int l = 0; l < nY; l++)
				{
					if (lattice.Covered[k, l] && plan.Level[k, l] <= num3 && lattice.MinZ[k, l] >= z1)
					{
						array[k, l] = true;
						num4++;
					}
				}
			}
			if (num4 == 0 && num3 >= num)
			{
				break;
			}
			if (num4 != 0)
			{
				double num5 = CellSets.Area(array, lattice.Xs, lattice.Ys);
				List<Outline2D> outlines = CellSets.Outlines(array, lattice.Xs, lattice.Ys);
				double[] vertices = Array.Empty<double>();
				int[] triangles = Array.Empty<int>();
				if (meshes)
				{
					(vertices, triangles) = CellSets.Prism(array, lattice.Xs, lattice.Ys, (int _, int _) => z1, (int _, int _) => z0);
				}
				list.Add(new StackLayer(num3, z0, z1, plan.Sheet, num4, num5, outlines, vertices, triangles));
				num2 += num5 * plan.Sheet;
			}
			num3++;
		}
		return new StackResult(list, plan.Sheet, plan.BaseZ, num2, double.NaN, "Stack of sheets for laser cutting. Sheet k lies between z = base + k*T and base + (k+1)*T, where T is the layer thickness; its outline is the boundary of the cells in which the stepped base is at least that high AND the terrain stays above the sheet's top. The exact terrain surface above the last full sheet of each cell (the cap) is not a sheet: it is the verified top surface of the solid. Outer outlines run counter-clockwise, holes clockwise.");
	}

	public static string ToSvg(StackLayer layer, double unitsToMm = 1000.0)
	{
		List<(double, double)> list = layer.Outlines.SelectMany((Outline2D o) => o.Points).ToList();
		if (list.Count == 0)
		{
			return "<svg xmlns=\"http://www.w3.org/2000/svg\"/>";
		}
		double num = list.Min<(double, double)>(((double x, double y) p) => p.x);
		double num2 = list.Max<(double, double)>(((double x, double y) p) => p.x);
		double num3 = list.Min<(double, double)>(((double x, double y) p) => p.y);
		double num4 = list.Max<(double, double)>(((double x, double y) p) => p.y);
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(80, 4, stringBuilder2);
		handler.AppendLiteral("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"");
		handler.AppendFormatted(((num2 - num) * unitsToMm).ToString("R", invariantCulture));
		handler.AppendLiteral("mm\" height=\"");
		handler.AppendFormatted(((num4 - num3) * unitsToMm).ToString("R", invariantCulture));
		handler.AppendLiteral("mm\" viewBox=\"0 0 ");
		handler.AppendFormatted(((num2 - num) * unitsToMm).ToString("R", invariantCulture));
		handler.AppendLiteral(" ");
		handler.AppendFormatted(((num4 - num3) * unitsToMm).ToString("R", invariantCulture));
		handler.AppendLiteral("\">\n");
		stringBuilder3.Append(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(113, 4, stringBuilder2);
		handler.AppendLiteral("<!-- layer ");
		handler.AppendFormatted(layer.Index);
		handler.AppendLiteral(": z ");
		handler.AppendFormatted(layer.Z0.ToString("R", invariantCulture));
		handler.AppendLiteral(" to ");
		handler.AppendFormatted(layer.Z1.ToString("R", invariantCulture));
		handler.AppendLiteral(", thickness ");
		handler.AppendFormatted((layer.Thickness * unitsToMm).ToString("R", invariantCulture));
		handler.AppendLiteral(" mm -->\n<path fill-rule=\"evenodd\" fill=\"none\" stroke=\"red\" stroke-width=\"0.01\" d=\"");
		stringBuilder4.Append(ref handler);
		foreach (Outline2D outline in layer.Outlines)
		{
			for (int i = 0; i < outline.Points.Count; i++)
			{
				(double, double) tuple = outline.Points[i];
				stringBuilder.Append((i == 0) ? "M" : "L").Append(((tuple.Item1 - num) * unitsToMm).ToString("R", invariantCulture)).Append(' ')
					.Append(((num4 - tuple.Item2) * unitsToMm).ToString("R", invariantCulture))
					.Append(' ');
			}
			stringBuilder.Append("Z ");
		}
		stringBuilder.Append("\"/>\n</svg>\n");
		return stringBuilder.ToString();
	}
}
