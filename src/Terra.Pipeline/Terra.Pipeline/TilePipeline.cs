using System;
using System.Collections.Generic;
using Terra.Core;
using Terra.Surface;

namespace Terra.Pipeline;

internal static class TilePipeline
{
	public static List<SurfaceResult>? TryPartition(Job job, IElevationSource source, List<Aoi> parts, Progress? progress, (int Cols, int Rows)? grid = null)
	{
		int cols = grid?.Cols ?? job.Solid.SplitCols;
		int rows = grid?.Rows ?? job.Solid.SplitRows;
		if (parts.Count < 2 || job.Aoi == null || job.Aoi.Shape != 0)
		{
			return null;
		}
		if (job.Surface.Mode != 0 && job.Surface.Mode != SurfaceMode.NurbsPatches && (job.Surface.Mode != SurfaceMode.AdaptiveTin || !(job.Surface.MaxError <= 0.0)))
		{
			return null;
		}
		SurfaceResult surfaceResult = ExactGrid.Build(source, job.Aoi, job.Surface, progress);
		GridWindow gridWindow = job.Aoi.NodeWindow(source.Info);
		if (surfaceResult.Window != gridWindow)
		{
			return null;
		}
		return TileSplit.Partition(surfaceResult, source.Info, parts, cols, rows);
	}

	public static List<KeySpec>[]? PlanKeys(Job job, SolidOptions solidOpt, List<SurfaceResult> tops, double step, double globalMin, (int Cols, int Rows)? grid = null)
	{
		TileKeyOptions keys = job.Solid.Extras.Keys;
		if (keys.Mode == TileKeyMode.None || tops.Count < 2 || !job.Solid.Enabled)
		{
			return null;
		}
		if (solidOpt.Base != 0)
		{
			throw new TerraException(SolidMessages.E783("alignment keys need the flat base"));
		}
		double baseZ = solidOpt.ResolveBase(globalMin);
		return TileSplit.PlanKeys(tops, grid?.Cols ?? job.Solid.SplitCols, grid?.Rows ?? job.Solid.SplitRows, keys, baseZ, step);
	}

	public static SolidResult BuildSolid(SurfaceResult top, SolidOptions solidOpt, double globalMin, List<KeySpec>[]? plans, int k, ShellField? shellField = null)
	{
		if (plans == null || plans[k].Count == 0)
		{
			return SolidBuilder.Build(top, solidOpt, shellField, k);
		}
		double baseZ = solidOpt.ResolveBase(globalMin);
		return TileSplit.BuildTileSolid(top, baseZ, plans[k], solidOpt.CleanWalls, new BuildLog());
	}

	public static (int Cols, int Rows) SplitGrid(Job job, GridInfo g, double scale)
	{
		double splitSize = job.Solid.SplitSize;
		if (!(splitSize > 0.0) || job.Aoi == null || job.Aoi.Shape != 0)
		{
			return (Cols: job.Solid.SplitCols, Rows: job.Solid.SplitRows);
		}
		GridWindow gridWindow = job.Aoi.NodeWindow(g).Intersect(g.Full);
		double num = (double)Math.Max(0, gridWindow.Cols - 1) * g.Step * Math.Abs(scale);
		double num2 = (double)Math.Max(0, gridWindow.Rows - 1) * g.Step * Math.Abs(scale);
		return (Cols: Math.Max(1, (int)Math.Ceiling(num / splitSize - 1E-09)), Rows: Math.Max(1, (int)Math.Ceiling(num2 / splitSize - 1E-09)));
	}
}
