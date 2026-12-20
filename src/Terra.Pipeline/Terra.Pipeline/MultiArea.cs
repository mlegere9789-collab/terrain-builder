using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Terra.Audit;
using Terra.Core;
using Terra.Verify;

namespace Terra.Pipeline;

public static class MultiArea
{
	private static readonly JsonSerializerOptions Js = new JsonSerializerOptions();

	private const string Policy = "Policy: independent solids (each area is its own verified closed solid; the context is not cut away under the inner area).";

	public static List<AreaSpec> Specs(Job job)
	{
		List<AreaSpec> list = new List<AreaSpec>();
		if (job.Aoi != null)
		{
			list.Add(new AreaSpec
			{
				Name = ((string.IsNullOrWhiteSpace(job.Aoi.Name) || job.Aoi.Name == "AOI") ? "Site" : job.Aoi.Name),
				Aoi = job.Aoi
			});
		}
		list.AddRange(job.DataOps.Areas);
		IGrouping<string, AreaSpec> grouping = list.GroupBy<AreaSpec, string>((AreaSpec a) => a.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault((IGrouping<string, AreaSpec> g) => g.Count() > 1);
		if (grouping != null)
		{
			throw new TerraException(new Msg("E190", Severity.Block, "Two areas are called '" + grouping.Key + "'.", grouping.Key, "Give every area its own name."));
		}
		foreach (AreaSpec item in list)
		{
			if (item.Aoi == null)
			{
				throw new TerraException(Messages.E130("area '" + item.Name + "' has no AOI"));
			}
		}
		return list;
	}

	public static Job CloneFor(Job job, AreaSpec spec, ModelTransform origin)
	{
		Job job2 = Job.FromJson(job.ToJson());
		job2.DataOps.Areas = new List<AreaSpec>();
		job2.DataOps.AoiFrom = new AoiRequest();
		job2.DataOps.PartName = Sanitise(spec.Name);
		job2.Aoi = spec.Aoi;
		if (spec.Surface != null)
		{
			job2.Surface = spec.Surface.Apply(job.Surface);
		}
		bool? solidEnabled = spec.SolidEnabled;
		if (solidEnabled.HasValue)
		{
			bool valueOrDefault = solidEnabled.GetValueOrDefault();
			job2.Solid.Enabled = valueOrDefault;
		}
		job2.Origin = origin;
		return job2;
	}

	private static string Sanitise(string n)
	{
		return new string(n.Select(delegate(char ch)
		{
			bool flag = char.IsLetterOrDigit(ch);
			if (!flag)
			{
				bool flag2 = ((ch == '-' || ch == '_') ? true : false);
				flag = flag2;
			}
			return (!flag) ? '_' : ch;
		}).ToArray());
	}

	public static MultiAreaResult Run(Job job, Progress? progress = null, AuditOptions? ao = null)
	{
		Progress progress2 = progress;
		List<AreaSpec> specs = Specs(job);
		if (specs.Count == 0)
		{
			throw new TerraException(Messages.E130("the job has no areas"));
		}
		ModelTransform origin = ((job.Origin.OriginX == 0.0 && job.Origin.OriginY == 0.0) ? job.Origin with
		{
			OriginX = Math.Floor(specs.Min((AreaSpec s) => s.Aoi.XMin) / 100.0) * 100.0,
			OriginY = Math.Floor(specs.Min((AreaSpec s) => s.Aoi.YMin) / 100.0) * 100.0
		} : job.Origin);
		MultiAreaResult multiAreaResult = new MultiAreaResult();
		using RedetailCoverage.Scope scope = ((job.Tin.Redetails.Count > 0) ? RedetailCoverage.Enter() : null);
		try
		{
			int num = 0;
			foreach (AreaSpec spec in specs)
			{
				int i = num++;
				Progress progress3 = new Progress
				{
					Report = delegate(string st, double f)
					{
						progress2?.Report?.Invoke(spec.Name + ": " + st, ((double)i + f) / (double)specs.Count);
					},
					Token = (progress2?.Token ?? default(CancellationToken))
				};
				PipelineResult pipelineResult = PipelineRunner.Run(CloneFor(job, spec, origin), progress3, ao);
				multiAreaResult.Areas.Add(new AreaResult
				{
					Name = spec.Name,
					Spec = spec,
					Result = pipelineResult
				});
				foreach (Msg item in pipelineResult.Messages.Where((Msg m) => m.Severity != Severity.Info))
				{
					multiAreaResult.Messages.Add(item with
					{
						Evidence = "[" + spec.Name + "] " + item.Evidence
					});
				}
			}
			scope?.Finish(job);
			for (int j = 0; j < multiAreaResult.Areas.Count; j++)
			{
				for (int k = 0; k < multiAreaResult.Areas.Count; k++)
				{
					if (j != k)
					{
						AreaSeamReport areaSeamReport = Seam(multiAreaResult.Areas[j], multiAreaResult.Areas[k]);
						if (areaSeamReport != null)
						{
							multiAreaResult.Seams.Add(areaSeamReport);
						}
					}
				}
			}
			foreach (AreaSeamReport seam in multiAreaResult.Seams)
			{
				multiAreaResult.Messages.Add(new Msg("I560", Severity.Info, seam.Describe(), seam.Inner + " in " + seam.Outer, ""));
			}
			return multiAreaResult;
		}
		catch
		{
			multiAreaResult.Dispose();
			throw;
		}
	}

	private static AreaSeamReport? Seam(AreaResult inner, AreaResult outer)
	{
		Aoi ia = inner.Spec.Aoi;
		Aoi oa = outer.Spec.Aoi;
		if (!new(double, double)[4]
		{
			(ia.XMin, ia.YMin),
			(ia.XMax, ia.YMin),
			(ia.XMin, ia.YMax),
			(ia.XMax, ia.YMax)
		}.All(((double, double) p) => oa.Contains(p.Item1, p.Item2)))
		{
			bool flag = new(double, double)[4]
			{
				(oa.XMin, oa.YMin),
				(oa.XMax, oa.YMin),
				(oa.XMin, oa.YMax),
				(oa.XMax, oa.YMax)
			}.All(((double, double) p) => ia.Contains(p.Item1, p.Item2));
			if (!(ia.XMin < oa.XMax) || !(oa.XMin < ia.XMax) || !(ia.YMin < oa.YMax) || !(oa.YMin < ia.YMax) || flag || string.CompareOrdinal(inner.Name, outer.Name) >= 0)
			{
				return null;
			}
			return new AreaSeamReport(inner.Name, outer.Name, Contained: false, 0L, 0.0, 0.0, "Policy: independent solids (each area is its own verified closed solid; the context is not cut away under the inner area).");
		}
		ModelPart modelPart = inner.Result.Parts[0];
		ModelPart modelPart2 = outer.Result.Parts[0];
		int[] t = modelPart2.Triangles.AsSpan(0, modelPart2.TopTriangleCount * 3).ToArray();
		TriangleIndex triangleIndex = new TriangleIndex(modelPart2.Vertices, t);
		Dictionary<long, int> edgeCount = new Dictionary<long, int>(MixedLongComparer.Instance);
		int[] triangles = modelPart.Triangles;
		for (int i = 0; i < modelPart.TopTriangleCount; i++)
		{
			E(triangles[3 * i], triangles[3 * i + 1]);
			E(triangles[3 * i + 1], triangles[3 * i + 2]);
			E(triangles[3 * i + 2], triangles[3 * i]);
		}
		SortedSet<int> sortedSet = new SortedSet<int>();
		foreach (KeyValuePair<long, int> item in edgeCount)
		{
			if (item.Value == 1)
			{
				sortedSet.Add((int)(item.Key >> 32));
				sortedSet.Add((int)(item.Key & 0xFFFFFFFFu));
			}
		}
		double num = 0.0;
		double num2 = 0.0;
		long num3 = 0L;
		foreach (int item2 in sortedSet)
		{
			if (triangleIndex.TrySample(modelPart.Vertices[3 * item2], modelPart.Vertices[3 * item2 + 1], out var z))
			{
				double num4 = Math.Abs(modelPart.Vertices[3 * item2 + 2] - z);
				num = Math.Max(num, num4);
				num2 += num4;
				num3++;
			}
		}
		return new AreaSeamReport(inner.Name, outer.Name, Contained: true, num3, num, (num3 > 0) ? (num2 / (double)num3) : 0.0, "Policy: independent solids (each area is its own verified closed solid; the context is not cut away under the inner area).");
		void E(int a, int b)
		{
			long key = ((a < b) ? (((long)a << 32) | (uint)b) : (((long)b << 32) | (uint)a));
			edgeCount[key] = ((!edgeCount.TryGetValue(key, out var value)) ? 1 : (value + 1));
		}
	}
}
