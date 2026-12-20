using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Terra.Core;
using Terra.IO;
using Terra.Surface;

namespace Terra.Pipeline;

public static class PointCloudStage
{
	public static bool IsGroundOnly(IEnumerable<int> classes)
	{
		return classes.All((int c) => (c == 2 || c == 9 || c == 66) ? true : false);
	}

	public static PointTinModel BuildModel(PointCloudSet set, Aoi aoi, Job job, Progress? progress, BuildLog log)
	{
		PointCloudOptions points = job.Points;
		HashSet<int> classes = points.ClassSet();
		PointQuery pointQuery = PointQuery.ForAoi(aoi, classes, points.Margin);
		pointQuery.ExcludeWithheld = points.ExcludeWithheld;
		pointQuery.MaxCopcLevel = points.MaxCopcLevel;
		PointSet pointSet = set.Read(pointQuery, progress?.Token ?? default(CancellationToken));
		log.Add("points", System.FormattableString.Invariant($"{pointSet.Count:N0} points of classes {string.Join(",", points.Classes.OrderBy((int x) => x))} read in and within {points.Margin:G4} m of the area from {set.Files.Count} file(s); sha256 {string.Join(",", set.Infos.Select((CloudInfo i) => (i.Sha256.Length < 12) ? i.Sha256 : i.Sha256.Substring(0, 12)))}"));
		PointTinModel pointTinModel = PointTinModel.Build(pointSet, aoi, points, job.Surface.MaxError, job.Surface.FaceBudget, progress);
		PointTinReport report = pointTinModel.Report;
		string text = System.FormattableString.Invariant($"lattice {report.LatticeMetres * 1000.0:G4} mm (snap error max {report.SnapMaxXY * 1000.0:F3} mm, rms {report.SnapRmsXY * 1000.0:F3} mm); {report.InputPoints:N0} points, {report.Duplicates:N0} duplicates reduced, {report.WorkPoints:N0} used, {report.KeptVertices:N0} vertices, {pointTinModel.TriangleCount:N0} triangles; thinning {report.Thinning}");
		string text2;
		if (report.Thinning == PointThinning.Error)
		{
			text2 = System.FormattableString.Invariant($" to e={report.ErrorBound:G6} (residual {report.ResidualError:G6})");
		}
		else
		{
			PointThinning thinning = report.Thinning;
			bool flag = (uint)(thinning - 2) <= 1u;
			text2 = (flag ? System.FormattableString.Invariant($" ({report.ThinningParameter:G4} m)") : "");
		}
		log.Add("pointTin", text + text2);
		return pointTinModel;
	}

	public static ArraySource Rasterize(PointTinModel model, Aoi aoi, double step, PointCloudSet set)
	{
		if (!(step > 0.0))
		{
			throw new TerraException(new Msg("E175", Severity.Block, "The grid step for point-cloud input must be larger than zero.", step.ToString(CultureInfo.InvariantCulture), "Use 0.5 m like IGN's terrain model."));
		}
		int num = (int)Math.Ceiling(aoi.XMin / step - 1E-09) - 2;
		int num2 = (int)Math.Floor(aoi.XMax / step + 1E-09) + 2;
		int num3 = (int)Math.Ceiling(aoi.YMin / step - 1E-09) - 2;
		int num4 = (int)Math.Floor(aoi.YMax / step + 1E-09) + 2;
		long num5 = num2 - num + 1;
		long num6 = num4 - num3 + 1;
		if (num5 * num6 > 200000000)
		{
			throw new TerraException(Messages.E140(num5 * num6 * 2, 400000000L));
		}
		GridInfo gridInfo = new GridInfo((double)num * step, (double)num4 * step, step, -step, (int)num5, (int)num6, -9999f, set.Infos.FirstOrDefault((CloudInfo i) => i.Crs.Length > 0)?.Crs ?? "", set.Infos.FirstOrDefault((CloudInfo i) => i.Vertical.Length > 0)?.Vertical ?? "EPSG:5720");
		float[] values = model.Rasterize(gridInfo, gridInfo.Full);
		SourceProvenance prov = new SourceProvenance(set.Infos.Select((CloudInfo i) => i.Path).ToArray(), set.Infos.Select((CloudInfo i) => i.Sha256).ToArray(), new Dictionary<string, string> { ["pointCloudRaster"] = $"Delaunay of classified points, linear interpolation at nodes, step {step}" });
		return new ArraySource(gridInfo, values, prov);
	}
}
