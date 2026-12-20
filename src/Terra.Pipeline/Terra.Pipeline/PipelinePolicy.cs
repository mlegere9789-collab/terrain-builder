using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Audit;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.Pipeline;

public static class PipelinePolicy
{
	private static readonly JobAuditOptions Defaults = new JobAuditOptions();

	public static AuditOptions ApplyJob(AuditOptions ao, Job job)
	{
		JobAuditOptions audit = job.Audit;
		ao.Attribution = job.Verify.EffectiveAttribution() ?? "";
		if (audit.PlacementTolerance != Defaults.PlacementTolerance)
		{
			ao.PlacementTolerance = audit.PlacementTolerance;
		}
		if (audit.SpikeThreshold != Defaults.SpikeThreshold)
		{
			ao.SpikeThreshold = audit.SpikeThreshold;
		}
		if (audit.WaterFlatArea != Defaults.WaterFlatArea)
		{
			ao.WaterFlatArea = audit.WaterFlatArea;
		}
		if (!audit.AcceptedProducts.SequenceEqual<string>(Defaults.AcceptedProducts, StringComparer.OrdinalIgnoreCase))
		{
			ao.AcceptedProducts = audit.AcceptedProducts.Select((string p) => p.Trim().ToUpperInvariant()).ToArray();
		}
		if (ao.AoiBox == null && job.Aoi != null)
		{
			ao.AoiBox = new double[4]
			{
				job.Aoi.XMin,
				job.Aoi.YMin,
				job.Aoi.XMax,
				job.Aoi.YMax
			};
		}
		RhinoEnv rhino = ao.Rhino;
		if ((object)rhino != null && rhino.OriginDistanceKm == 0.0)
		{
			double? num = OriginDistanceKm(job);
			if (num.HasValue)
			{
				double valueOrDefault = num.GetValueOrDefault();
				ao.Rhino = rhino with
				{
					OriginDistanceKm = valueOrDefault
				};
			}
		}
		return ao;
	}

	public static AuditReport ApplyWarnPolicy(AuditReport audit, Job job)
	{
		if (job.Audit.WarnPolicy != WarnPolicy.Block || audit.Warnings.Count == 0)
		{
			return audit;
		}
		List<AuditItem> items = audit.Items.Select((AuditItem i) => (!(i.Status == "WARN")) ? i : i with
		{
			Status = "BLOCK",
			Message = PolicyMessages.E051(1, $"{i.Id} {i.Name}: {i.Evidence}")
		}).ToList();
		return audit with
		{
			Items = items
		};
	}

	public static double? OriginDistanceKm(Job job, ModelTransform? transform = null)
	{
		if (job.Aoi == null)
		{
			return null;
		}
		try
		{
			ModelTransform modelTransform = transform ?? job.OriginChoice?.Build(job.Aoi, job.Origin).Transform ?? ((job.Origin.OriginX == 0.0 && job.Origin.OriginY == 0.0) ? job.Origin with
			{
				OriginX = PipelineRunner.DefaultOrigin(job.Aoi).OriginX,
				OriginY = PipelineRunner.DefaultOrigin(job.Aoi).OriginY
			} : job.Origin);
			return ModelCrs.FarthestCornerKm(job.Aoi.XMin, job.Aoi.YMin, job.Aoi.XMax, job.Aoi.YMax, modelTransform.OriginX, modelTransform.OriginY);
		}
		catch (TerraException)
		{
			return null;
		}
	}

	public static double ToSingle(double v)
	{
		return (float)v;
	}

	public static double SingleRoundingBound(double magnitude)
	{
		if (magnitude <= 0.0)
		{
			return 0.0;
		}
		return Math.Pow(2.0, Math.Floor(Math.Log(magnitude) / Math.Log(2.0)) - 23.0) * 0.5 * 1.0000001;
	}
}
