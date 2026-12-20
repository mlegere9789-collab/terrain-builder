using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;
using Terra.Style;
using Terra.Surface;

namespace Terra.Pipeline;

public static class DerivedStage
{
	public static ColorRamp RampFor(StyleOptions style, double zmin, double zmax)
	{
		if (!string.IsNullOrWhiteSpace(style.CustomRampJson))
		{
			return RampDefinition.FromJson(style.CustomRampJson).ToRamp(zmin, zmax);
		}
		return ColorRamp.Preset(style.Ramp, zmin, zmax);
	}

	public static int[] TopColors(PipelineResult res, string partName, SurfaceResult top, ColorMode mode, double zmin, double zmax)
	{
		Job job = res.Job;
		int[] array;
		if ((uint)(mode - 5) <= 4u)
		{
			CurvatureOptions curvatureOptions = new CurvatureOptions
			{
				Kind = job.Derived.Curvature.Kind,
				Method = job.Derived.Curvature.Method,
				ClipPercentile = job.Derived.Curvature.ClipPercentile
			};
			CurvatureOptions curvatureOptions2 = curvatureOptions;
			curvatureOptions2.Kind = mode switch
			{
				ColorMode.ProfileCurvature => CurvatureKind.Profile, 
				ColorMode.PlanCurvature => CurvatureKind.Plan, 
				ColorMode.MeanCurvature => CurvatureKind.Mean, 
				ColorMode.TotalCurvature => CurvatureKind.Total, 
				_ => curvatureOptions.Kind, 
			};
			array = CurvatureColors.ForSurface(top, res.Source, curvatureOptions, ColorVision.Effective(job.Style));
		}
		else
		{
			array = VertexColors.Compute(top.Vertices, top.Triangles, job.Style, mode, zmin, zmax, string.IsNullOrWhiteSpace(job.Style.CustomRampJson) ? null : RampFor(job.Style, zmin, zmax));
		}
		WaterStyleOptions water = job.Style.Water;
		if (water.Source != 0)
		{
			IWaterMask waterMask = WaterStyling.BuildMask(res.Source, top, water);
			if (waterMask != null)
			{
				int value = WaterStyling.Apply(array, top, res.Source.Info, waterMask, job.Style);
				res.Derived.WaterVertices[partName] = value;
				res.Log.Add("water", System.FormattableString.Invariant($"{value:N0} vertices coloured as water ({water.Source}, material '{water.MaterialName}')"));
			}
			else
			{
				res.Log.Add("water", "water styling is on but no mask was supplied; nothing coloured");
			}
		}
		return array;
	}

	public static ContourSet AddContours(PipelineResult res, SurfaceResult top, Aoi? clipTo = null)
	{
		Job job = res.Job;
		ContourSet contourSet = ContourBuilder.Build(top.Vertices, top.Triangles, job.Style.ContourInterval, job.Style.IndexInterval, job.Derived.Contours);
		if (clipTo != null)
		{
			contourSet = contourSet with
			{
				Lines = Buffering.Clip(contourSet.Lines, clipTo).ToList()
			};
		}
		res.Contours.AddRange(contourSet.Lines);
		res.Derived.ContourSets.Add(contourSet);
		res.Log.Add("contours", System.FormattableString.Invariant($"{contourSet.Count} lines, interval {contourSet.Interval:G6} m, start {contourSet.Start:G6}, smoothing {contourSet.Smoothing}; hash {contourSet.Hash().Substring(0, 16)}"));
		if (contourSet.Smoothed && !res.Messages.Any((Msg m) => m.Code == "W308"))
		{
			res.Messages.Add(Messages.W308());
		}
		return contourSet;
	}

	public static SurfaceResult ContourSurface(PipelineResult res, IElevationSource buildSource, Aoi aoi, SurfaceOptions surfOpt, SurfaceResult top, bool pointCloudOnly)
	{
		if (pointCloudOnly || top.ModeLabel == "EXACT")
		{
			return top;
		}
		long num = 2L * (long)Math.Max(0, top.Window.Cols - 1) * Math.Max(0, top.Window.Rows - 1);
		double num2 = ((res.Job.DataOps.MemoryBudgetMB > 0.0) ? res.Job.DataOps.MemoryBudgetMB : 8192.0) * 1048576.0;
		if ((double)num * 220.0 > 0.5 * num2)
		{
			Msg msg = ShellMessages.W396(num, (long)((double)num * 220.0 / 1048576.0));
			res.Log.Add("contours", msg.ToString());
			if (!res.Messages.Any((Msg x) => x.Code == "W396"))
			{
				res.Messages.Add(msg);
			}
			return top;
		}
		SurfaceOptions opt = new SurfaceOptions
		{
			Mode = SurfaceMode.ExactGrid,
			Diagonal = surfOpt.Diagonal,
			MaxError = 0.0,
			FaceBudget = long.MaxValue,
			Nodata = surfOpt.Nodata,
			FillConstant = surfOpt.FillConstant,
			MaxFillDistance = surfOpt.MaxFillDistance
		};
		SurfaceResult surfaceResult = ExactGrid.Build(buildSource, aoi, opt);
		res.Log.Add("contours", $"{top.ModeLabel} model: contours are extracted from the exact-grid surface of the same window ({surfaceResult.Window.Cols} x {surfaceResult.Window.Rows} nodes), not from the model's own mesh, so they match the data (DG-01)");
		return surfaceResult;
	}

	internal static string ModelCrsOf(PipelineResult res)
	{
		ModelCrs.RequireNamed(res.Source.Info.Horizontal);
		return res.Source.Info.Horizontal;
	}

	public static void Run(PipelineResult res)
	{
		Job job = res.Job;
		DerivedOptions derived = job.Derived;
		DerivedProducts derived2 = res.Derived;
		List<TerrainSampler> list = res.Parts.Select((ModelPart pt) => new TerrainSampler(pt.Surface.Vertices, pt.Surface.Triangles)).ToList();
		if (derived.Labels.Enabled)
		{
			for (int i = 0; i < res.Parts.Count && i < derived2.ContourSets.Count; i++)
			{
				derived2.Labels.AddRange(ContourLabeler.Place(derived2.ContourSets[i].Lines, job.Style.ContourInterval, derived.Labels, derived2.ContourSets[i].Smoothed ? null : list[i]));
			}
		}
		SectionStage.Run(res);
		if (derived.Spot.Enabled)
		{
			for (int j = 0; j < res.Parts.Count; j++)
			{
				derived2.Spots.AddRange(SpotHeightFinder.Find(res.Source, res.Parts[j].Surface.Window, derived.Spot, list[j]).Spots);
			}
		}
		if (derived.Grid.Enabled && res.Parts.Count > 0)
		{
			GridInfo info = res.Source.Info;
			double num = double.MaxValue;
			double num2 = double.MaxValue;
			double num3 = double.MinValue;
			double num4 = double.MinValue;
			foreach (ModelPart part2 in res.Parts)
			{
				GridWindow window = part2.Surface.Window;
				num = Math.Min(num, info.X(window.Col0));
				num3 = Math.Max(num3, info.X(window.Col1 - 1));
				num2 = Math.Min(num2, info.Y(window.Row1 - 1));
				num4 = Math.Max(num4, info.Y(window.Row0));
			}
			derived2.Grid = GridOverlay.Build(num, num2, num3, num4, derived.Grid);
		}
		foreach (string footprint in derived.Footprints)
		{
			foreach (FootprintPolygon item in FootprintReader.Read(footprint, ModelCrsOf(res)))
			{
				FootprintReport footprintReport = null;
				string part = "";
				for (int k = 0; k < res.Parts.Count; k++)
				{
					FootprintReport footprintReport2 = FootprintAnalyzer.Analyze(item, res.Parts[k].Surface.Vertices, res.Parts[k].Surface.Triangles, list[k]);
					if (footprintReport == null || (footprintReport2.FullyOnTerrain && !footprintReport.FullyOnTerrain) || (footprintReport2.FullyOnTerrain == footprintReport.FullyOnTerrain && footprintReport2.GroundPoints > footprintReport.GroundPoints))
					{
						footprintReport = footprintReport2;
						part = res.Parts[k].Name;
					}
				}
				if (footprintReport != null)
				{
					derived2.Footprints.Add(new FootprintResult(footprint, part, footprintReport));
					res.Log.Add("footprint", footprintReport.ToText().TrimEnd());
				}
			}
		}
	}
}
