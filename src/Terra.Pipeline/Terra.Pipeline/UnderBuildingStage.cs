using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Core;
using Terra.IO;
using Terra.Surface;

namespace Terra.Pipeline;

public static class UnderBuildingStage
{
	public static void Run(PipelineResult res, IEnumerable<IDisposable> handles)
	{
		Job job = res.Job;
		UnderBuildingOptions underBuilding = job.Derived.UnderBuilding;
		if (!underBuilding.Enabled || job.Aoi == null)
		{
			return;
		}
		Aoi aoi = job.Aoi;
		PointCloudSet pointCloudSet = handles.OfType<PointCloudSet>().FirstOrDefault((PointCloudSet c) => c.Files.Count > 0);
		GridInfo info = res.Source.Info;
		GridWindow gridWindow = aoi.NodeWindow(info).Intersect(info.Full);
		if (gridWindow.IsEmpty)
		{
			res.Log.Add("underbuilding", "the area does not touch the elevation model: nothing analysed");
			return;
		}
		CoverageGrid grid = CoverageGrid.ForNodes(info, gridWindow, underBuilding.CellSize);
		UnderBuildingResult underBuildingResult;
		if (pointCloudSet != null)
		{
			HashSet<int> hashSet = job.Points.ClassSet();
			HashSet<int> classes = new HashSet<int>(hashSet) { underBuilding.BuildingClass };
			PointQuery pointQuery = PointQuery.ForAoi(aoi, classes);
			pointQuery.ExcludeWithheld = job.Points.ExcludeWithheld;
			pointQuery.MaxCopcLevel = job.Points.MaxCopcLevel;
			underBuildingResult = GroundCoverage.FromPoints(pointCloudSet.Read(pointQuery), hashSet, underBuilding.BuildingClass, grid, aoi.Contains, ModelHeights(res.Source, gridWindow, grid), underBuilding);
		}
		else
		{
			if (!underBuilding.IncludeNodata)
			{
				return;
			}
			IElevationSource originalSource = res.OriginalSource;
			float[] array = new float[gridWindow.Count];
			originalSource.Read(gridWindow, array);
			GridInfo info2 = originalSource.Info;
			underBuildingResult = GroundCoverage.FromNodata(CellValues(array, info2, gridWindow, grid, info2.NoData), info2.NoData, grid, aoi.Contains, underBuilding);
		}
		if (info.Horizontal.Length > 0)
		{
			underBuildingResult.Crs = info.Horizontal;
		}
		res.Derived.UnderBuilding = underBuildingResult;
		foreach (string item in underBuildingResult.ToLines())
		{
			res.Log.Add("underbuilding", item);
		}
		if (underBuildingResult.Regions.Count > 0)
		{
			res.Messages.Add(UnderBuildingMessages.I570(underBuildingResult.Regions.Count, underBuildingResult.GapArea, underBuildingResult.Regions.Count((UnderBuildingRegion x) => x.Kind == "UnderBuilding")));
		}
	}

	public static float[] ModelHeights(IElevationSource src, GridWindow win, CoverageGrid grid)
	{
		GridInfo info = src.Info;
		float[] array = new float[win.Count];
		src.Read(win, array);
		return CellValues(array, info, win, grid, info.NoData);
	}

	private static float[] CellValues(float[] z, GridInfo g, GridWindow win, CoverageGrid grid, float nodata)
	{
		float[] array = new float[grid.Count];
		for (int i = 0; i < grid.Rows; i++)
		{
			for (int j = 0; j < grid.Cols; j++)
			{
				int value = (int)Math.Round((grid.CenterX(j) - g.X0) / g.Dx) - win.Col0;
				int value2 = (int)Math.Round((grid.CenterY(i) - g.Y0) / g.Dy) - win.Row0;
				value = Compat.Clamp(value, 0, win.Cols - 1);
				value2 = Compat.Clamp(value2, 0, win.Rows - 1);
				float num = z[value2 * win.Cols + value];
				array[(long)i * (long)grid.Cols + j] = ((num == nodata || float.IsNaN(num)) ? float.NaN : num);
			}
		}
		return array;
	}

	public static string CrsName(string crs)
	{
		crs = (crs ?? "").Trim();
		if (crs.Length == 0)
		{
			return "urn:ogc:def:crs:EPSG::2154";
		}
		if (crs.StartsWith("EPSG:", StringComparison.OrdinalIgnoreCase) && crs.Length > 5 && crs.Skip(5).All(char.IsDigit))
		{
			return "urn:ogc:def:crs:EPSG::" + crs.Substring(5);
		}
		return crs;
	}

	public static string ToGeoJson(UnderBuildingResult r, string attribution = "")
	{
		CultureInfo inv = CultureInfo.InvariantCulture;
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("{\"type\":\"FeatureCollection\",\"name\":\"terrain_under_buildings\",\"crs\":{\"type\":\"name\",\"properties\":{\"name\":").Append(JsonSerializer.Serialize(CrsName(r.Crs))).Append("}}");
		if (attribution.Length > 0)
		{
			stringBuilder.Append(",\"attribution\":").Append(JsonSerializer.Serialize(attribution)).Append(",\"license\":")
				.Append(JsonSerializer.Serialize("Licence Ouverte / Etalab 2.0"));
		}
		stringBuilder.Append(",\"features\":[");
		bool flag = true;
		foreach (UnderBuildingRegion region in r.Regions)
		{
			if (!flag)
			{
				stringBuilder.Append(',');
			}
			flag = false;
			StringBuilder stringBuilder2 = stringBuilder.Append("{\"type\":\"Feature\",\"properties\":{");
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(90, 9, stringBuilder2);
			handler.AppendLiteral("\"id\":");
			handler.AppendFormatted(region.Id);
			handler.AppendLiteral(",\"kind\":\"");
			handler.AppendFormatted(region.Kind);
			handler.AppendLiteral("\",\"area\":");
			handler.AppendFormatted(N(region.Area));
			handler.AppendLiteral(",\"perimeter\":");
			handler.AppendFormatted(N(region.Perimeter));
			handler.AppendLiteral(",\"cells\":");
			handler.AppendFormatted(region.Cells);
			handler.AppendLiteral(",\"buildingFraction\":");
			handler.AppendFormatted(N(region.BuildingFraction));
			handler.AppendLiteral(",\"zMin\":");
			handler.AppendFormatted(N(region.ZMin));
			handler.AppendLiteral(",\"zMax\":");
			handler.AppendFormatted(N(region.ZMax));
			handler.AppendLiteral(",\"zMean\":");
			handler.AppendFormatted(N(region.ZMean));
			stringBuilder2.Append(ref handler).Append("},\"geometry\":{\"type\":\"MultiPolygon\",\"coordinates\":[");
			List<double[]> list = region.Rings.Where((double[] x) => !UnderBuildingRegion.IsHole(x)).ToList();
			List<double[]> list2 = region.Rings.Where(UnderBuildingRegion.IsHole).ToList();
			for (int i = 0; i < list.Count; i++)
			{
				if (i > 0)
				{
					stringBuilder.Append(',');
				}
				stringBuilder.Append('[').Append(Ring(list[i], inv));
				foreach (double[] item in list2)
				{
					if (Inside(item, list[i]))
					{
						stringBuilder.Append(',').Append(Ring(item, inv));
					}
				}
				stringBuilder.Append(']');
			}
			stringBuilder.Append("]}}");
		}
		stringBuilder.Append("]}");
		return stringBuilder.ToString();
		string N(double v)
		{
			if (!Compat.IsFinite(v))
			{
				return "null";
			}
			return v.ToString("R", inv);
		}
	}

	private static string Ring(double[] xy, CultureInfo inv)
	{
		StringBuilder stringBuilder = new StringBuilder("[");
		int num = xy.Length / 2;
		for (int i = 0; i <= num; i++)
		{
			int num2 = i % num;
			if (i > 0)
			{
				stringBuilder.Append(',');
			}
			stringBuilder.Append('[').Append(xy[2 * num2].ToString("R", inv)).Append(',')
				.Append(xy[2 * num2 + 1].ToString("R", inv))
				.Append(']');
		}
		return stringBuilder.Append(']').ToString();
	}

	private static bool Inside(double[] h, double[] outer)
	{
		double num = h[0];
		double num2 = h[1];
		double num3 = h[2];
		double num4 = h[3];
		double num5 = num3 - num;
		double num6 = num4 - num2;
		double num7 = Math.Sqrt(num5 * num5 + num6 * num6);
		double num8 = 1E-06;
		double num9 = (num + num3) / 2.0 - num6 / num7 * num8;
		double num10 = (num2 + num4) / 2.0 + num5 / num7 * num8;
		bool flag = false;
		int num11 = outer.Length / 2;
		int num12 = 0;
		int num13 = num11 - 1;
		while (num12 < num11)
		{
			double num14 = outer[2 * num12];
			double num15 = outer[2 * num12 + 1];
			double num16 = outer[2 * num13];
			double num17 = outer[2 * num13 + 1];
			if (num15 > num10 != num17 > num10 && num9 < (num16 - num14) * (num10 - num15) / (num17 - num15) + num14)
			{
				flag = !flag;
			}
			num13 = num12++;
		}
		return flag;
	}

	public static void WriteGeoJson(string path, UnderBuildingResult r, string attribution = "")
	{
		File.WriteAllText(path, ToGeoJson(r, attribution), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
	}

	public static string ToCsv(UnderBuildingResult r)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		StringBuilder stringBuilder = new StringBuilder("id,kind,area_m2,perimeter_m,cells,building_fraction,centroid_x,centroid_y,xmin,ymin,xmax,ymax,z_min,z_max,z_mean\n");
		foreach (UnderBuildingRegion region in r.Regions)
		{
			stringBuilder.Append(string.Join(",", region.Id.ToString(invariantCulture), region.Kind, region.Area.ToString("R", invariantCulture), region.Perimeter.ToString("R", invariantCulture), region.Cells.ToString(invariantCulture), region.BuildingFraction.ToString("R", invariantCulture), region.CentroidX.ToString("R", invariantCulture), region.CentroidY.ToString("R", invariantCulture), region.XMin.ToString("R", invariantCulture), region.YMin.ToString("R", invariantCulture), region.XMax.ToString("R", invariantCulture), region.YMax.ToString("R", invariantCulture), Compat.IsFinite(region.ZMin) ? region.ZMin.ToString("R", invariantCulture) : "", Compat.IsFinite(region.ZMax) ? region.ZMax.ToString("R", invariantCulture) : "", Compat.IsFinite(region.ZMean) ? region.ZMean.ToString("R", invariantCulture) : "")).Append('\n');
		}
		return stringBuilder.ToString();
	}

	public static Drawing2D ToDrawing(UnderBuildingResult r, double textHeight = 2.0)
	{
		Drawing2D drawing2D = new Drawing2D().Layer("UNDER_BUILDING", 1, "#B22222").Layer("NO_GROUND_POINTS", 30, "#C07000").Layer("NODATA", 5, "#1F4FBF")
			.Layer("UNDER_BUILDING_LABELS");
		foreach (UnderBuildingRegion region in r.Regions)
		{
			string kind = region.Kind;
			string text = ((kind == "UnderBuilding") ? "UNDER_BUILDING" : ((!(kind == "NoData")) ? "NO_GROUND_POINTS" : "NODATA"));
			string layer = text;
			foreach (double[] ring in region.Rings)
			{
				List<(double, double)> list = new List<(double, double)>();
				for (int i = 0; i < ring.Length; i += 2)
				{
					list.Add((ring[i], ring[i + 1]));
				}
				drawing2D.Add(new DrawPolyline(layer, list, Closed: true));
			}
			drawing2D.Text("UNDER_BUILDING_LABELS", region.CentroidX, region.CentroidY, textHeight, 0.0, $"#{region.Id} {region.Area:0} m2", centered: true);
		}
		return drawing2D;
	}
}
