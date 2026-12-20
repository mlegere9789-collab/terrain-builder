using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Terra.Core;

public static class AreaTools
{
	public sealed record AreaInfo(string Name, Aoi Aoi, bool IsMain, SurfaceMode? Mode, double? MaxError, bool? SolidEnabled, string Describe);

	public const int MaxAreas = 32;

	private static Msg E190(string name, string why)
	{
		return new Msg("E190", Severity.Block, "Two areas are called '" + name + "'.", why, "Give every area its own name.");
	}

	public static string MainName(Job job)
	{
		if (job.Aoi != null)
		{
			if (!string.IsNullOrWhiteSpace(job.Aoi.Name) && !(job.Aoi.Name == "AOI"))
			{
				return job.Aoi.Name;
			}
			return "Site";
		}
		return "";
	}

	public static AreaSpec Add(Job job, string name, Aoi aoi, double? maxError = null, SurfaceMode? mode = null, DiagonalRule? diagonal = null, long? faceBudget = null, NodataPolicy? nodata = null, bool? solid = null, bool replace = false)
	{
		string name2 = name;
		name2 = name2?.Trim() ?? "";
		if (name2.Length == 0 || name2.Length > 60 || name2.Any(char.IsControl))
		{
			throw new TerraException(new Msg("E190", Severity.Block, "An area needs a name of 1 to 60 characters.", name2, "Give the area a short name such as Site or Context."));
		}
		if (aoi == null)
		{
			throw new TerraException(Messages.E130("area '" + name2 + "' has no AOI"));
		}
		if (maxError.HasValue)
		{
			double valueOrDefault = maxError.GetValueOrDefault();
			if (!(valueOrDefault >= 0.0) || !(valueOrDefault <= 5.0))
			{
				throw new TerraException(new Msg("E171", Severity.Block, "The maximum vertical error must be a number from 0 upward.", $"e = {valueOrDefault} m (allowed 0 to 5 m)", "Enter a finite error bound in metres."));
			}
		}
		if (faceBudget.HasValue)
		{
			long valueOrDefault2 = faceBudget.GetValueOrDefault();
			if (valueOrDefault2 < 10000 || valueOrDefault2 > 50000000)
			{
				throw new TerraException(new Msg("E140", Severity.Block, $"Estimated {valueOrDefault2} faces exceeds the hard budget of 50000000.", $"face budget {valueOrDefault2} (allowed 10,000 to 50,000,000)", "Use an adaptive mode, raise the error bound, reduce the area or raise the budget."));
			}
		}
		SurfaceMode? surfaceMode = mode;
		SurfaceMode? obj;
		if (!surfaceMode.HasValue)
		{
			if (maxError.HasValue)
			{
				double valueOrDefault3 = maxError.GetValueOrDefault();
				obj = ((valueOrDefault3 > 0.0) ? SurfaceMode.AdaptiveTin : SurfaceMode.ExactGrid);
			}
			else
			{
				obj = null;
			}
		}
		else
		{
			obj = surfaceMode;
		}
		SurfaceMode? surfaceMode2 = obj;
		if (surfaceMode2 == SurfaceMode.AdaptiveTin && aoi.Shape != 0)
		{
			throw new TerraException(new Msg("E170", Severity.Block, "Adaptive reconstruction needs a rectangular area.", $"area '{name2}' is a {aoi.Shape}", "Use the exact grid for polygon or circle areas."));
		}
		AreaSpec areaSpec = job.DataOps.Areas.FirstOrDefault((AreaSpec a) => string.Equals(a.Name, name2, StringComparison.OrdinalIgnoreCase));
		if (string.Equals(MainName(job), name2, StringComparison.OrdinalIgnoreCase))
		{
			throw new TerraException(E190(name2, "it is the name of the job's own area"));
		}
		if (areaSpec != null && !replace)
		{
			throw new TerraException(E190(name2, "remove it first or choose replace"));
		}
		if (areaSpec == null && job.DataOps.Areas.Count >= 32)
		{
			throw new TerraException(new Msg("E190", Severity.Block, "A job holds at most 32 additional areas.", name2, "Remove an area first."));
		}
		SurfaceOverride surface = ((surfaceMode2.HasValue || maxError.HasValue || diagonal.HasValue || faceBudget.HasValue || nodata.HasValue) ? new SurfaceOverride
		{
			Mode = surfaceMode2,
			MaxError = maxError,
			Diagonal = diagonal,
			FaceBudget = faceBudget,
			Nodata = nodata
		} : null);
		AreaSpec areaSpec2 = new AreaSpec
		{
			Name = name2,
			Aoi = AoiLibrary.Clone(aoi, name2),
			Surface = surface,
			SolidEnabled = solid
		};
		if (areaSpec != null)
		{
			job.DataOps.Areas[job.DataOps.Areas.IndexOf(areaSpec)] = areaSpec2;
		}
		else
		{
			job.DataOps.Areas.Add(areaSpec2);
		}
		return areaSpec2;
	}

	public static AreaSpec AddSaved(Job job, string name, string savedAoi, double? maxError = null, SurfaceMode? mode = null, bool? solid = null, bool replace = false)
	{
		NamedAoi namedAoi = AoiLibrary.Find(job, savedAoi) ?? throw new TerraException(Messages.E130("no saved area named '" + savedAoi + "'"));
		Aoi aoi = namedAoi.Aoi;
		bool replace2 = replace;
		return Add(job, name, aoi, maxError, mode, null, null, null, solid, replace2);
	}

	public static bool Remove(Job job, string name)
	{
		string name2 = name;
		AreaSpec areaSpec = job.DataOps.Areas.FirstOrDefault((AreaSpec a) => string.Equals(a.Name, name2?.Trim(), StringComparison.OrdinalIgnoreCase));
		if (areaSpec != null)
		{
			return job.DataOps.Areas.Remove(areaSpec);
		}
		return false;
	}

	public static IReadOnlyList<AreaInfo> List(Job job)
	{
		List<AreaInfo> list = new List<AreaInfo>();
		if (job.Aoi != null)
		{
			list.Add(new AreaInfo(MainName(job), job.Aoi, IsMain: true, null, null, null, Describe(job.Aoi, null, job)));
		}
		foreach (AreaSpec area in job.DataOps.Areas)
		{
			if (area.Aoi != null)
			{
				list.Add(new AreaInfo(area.Name, area.Aoi, IsMain: false, area.Surface?.Mode, area.Surface?.MaxError, area.SolidEnabled, Describe(area.Aoi, area, job)));
			}
		}
		return list;
	}

	public static string Describe(Aoi x, AreaSpec? spec, Job job)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		string text;
		DefaultInterpolatedStringHandler defaultInterpolatedStringHandler;
		switch (x.Shape)
		{
		case AoiShape.Rectangle:
			text = $"rectangle {x.XMin.ToString("F2", invariantCulture)},{x.YMin.ToString("F2", invariantCulture)} to {x.XMax.ToString("F2", invariantCulture)},{x.YMax.ToString("F2", invariantCulture)}";
			break;
		case AoiShape.Circle:
			text = $"circle centre {x.CenterX.ToString("F2", invariantCulture)},{x.CenterY.ToString("F2", invariantCulture)} radius {x.Radius.ToString("F2", invariantCulture)}";
			break;
		default:
		{
			defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(37, 5);
			defaultInterpolatedStringHandler.AppendLiteral("polygon with ");
			double[]? polygonXY = x.PolygonXY;
			defaultInterpolatedStringHandler.AppendFormatted(((polygonXY != null) ? polygonXY.Length : 0) / 2);
			defaultInterpolatedStringHandler.AppendLiteral(" vertices, bounds ");
			defaultInterpolatedStringHandler.AppendFormatted(x.XMin.ToString("F2", invariantCulture));
			defaultInterpolatedStringHandler.AppendLiteral(",");
			defaultInterpolatedStringHandler.AppendFormatted(x.YMin.ToString("F2", invariantCulture));
			defaultInterpolatedStringHandler.AppendLiteral(" to ");
			defaultInterpolatedStringHandler.AppendFormatted(x.XMax.ToString("F2", invariantCulture));
			defaultInterpolatedStringHandler.AppendLiteral(",");
			defaultInterpolatedStringHandler.AppendFormatted(x.YMax.ToString("F2", invariantCulture));
			text = defaultInterpolatedStringHandler.ToStringAndClear();
			break;
		}
		}
		string value = text;
		SurfaceOverride? obj = spec?.Surface;
		SurfaceMode surfaceMode = obj?.Mode ?? job.Surface.Mode;
		double num = obj?.MaxError ?? job.Surface.MaxError;
		defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(2, 4);
		defaultInterpolatedStringHandler.AppendFormatted(value);
		defaultInterpolatedStringHandler.AppendLiteral("; ");
		defaultInterpolatedStringHandler.AppendFormatted(surfaceMode);
		defaultInterpolatedStringHandler.AppendFormatted((surfaceMode == SurfaceMode.AdaptiveTin) ? (" e=" + num.ToString("0.###", invariantCulture) + " m") : "");
		bool? flag = spec?.SolidEnabled;
		defaultInterpolatedStringHandler.AppendFormatted((!flag.HasValue) ? "" : (flag.GetValueOrDefault() ? "; solid" : "; surface only"));
		return defaultInterpolatedStringHandler.ToStringAndClear();
	}
}
