using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Terra.Audit;
using Terra.Core;
using Terra.Verify;

namespace Terra.Pipeline;

public static class ContractReports
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	public static ContractMeta Meta(PipelineResult res, ModelPart part, string? rhinoVersion = null)
	{
		Job job = res.Job;
		Dictionary<string, string> portableSources = ProvenancePaths.MapFor(job, res.Source.Provenance.Paths);
		AuditReport audit = res.Audit;
		IReadOnlyList<TileInfo> tiles = audit.Tiles;
		Dictionary<string, IReadOnlyList<Metric>> dictionary = new Dictionary<string, IReadOnlyList<Metric>>();
		int num = tiles.Count((TileInfo t) => t.NameInfo != null);
		int num2 = tiles.Count((TileInfo t) => t.Sidecar != null);
		List<Metric> obj = new List<Metric>
		{
			new Metric("source files (tiles)", tiles.Count.ToString(Inv))
		};
		// the file-name scheme of the IGN is named only when tiles actually carry such a name (the data are IGN's); for any other data the row would say "0" about a scheme that has nothing to do with them
		if (num > 0)
		{
			obj.Add(new Metric("tiles with a parsed IGN file name", num.ToString(Inv)));
		}
		obj.Add(new Metric("tiles with a JSON sidecar", num2.ToString(Inv)));
		obj.Add(new Metric("placement cross-checks possible (name or sidecar present)", tiles.Count((TileInfo t) => t.NameInfo != null || t.Sidecar != null).ToString(Inv)));
		double? placementDeviation = audit.PlacementDeviation;
		obj.Add(new Metric("largest disagreement between embedded tags, name and sidecar", (!placementDeviation.HasValue) ? "no disagreement measurable (0 tiles with both name and sidecar)" : placementDeviation.GetValueOrDefault().ToString("R", Inv), (!audit.PlacementDeviation.HasValue) ? "" : "m"));
		obj.Add(new Metric("limit", "0.001", "m"));
		dictionary["AC-2"] = obj;
		int num3 = 0;
		for (int j = 0; j < tiles.Count; j++)
		{
			for (int k = j + 1; k < tiles.Count; k++)
			{
				GridInfo grid = tiles[j].Grid;
				GridInfo grid2 = tiles[k].Grid;
				if (grid.Cols != 0 && grid2.Cols != 0)
				{
					double num4 = grid.X0 + (double)grid.Cols * grid.Dx;
					double num5 = grid2.X0 + (double)grid2.Cols * grid2.Dx;
					double num6 = grid.Y0 + (double)grid.Rows * grid.Dy;
					double num7 = grid2.Y0 + (double)grid2.Rows * grid2.Dy;
					double num8 = Math.Abs(grid.Dx) * 0.01;
					bool num9 = Math.Abs(num4 - grid2.X0) < num8 && Math.Abs(grid.Y0 - grid2.Y0) < num8;
					bool flag = Math.Abs(num5 - grid.X0) < num8 && Math.Abs(grid.Y0 - grid2.Y0) < num8;
					bool flag2 = Math.Abs(num6 - grid2.Y0) < num8 && Math.Abs(grid.X0 - grid2.X0) < num8;
					bool flag3 = Math.Abs(num7 - grid.Y0) < num8 && Math.Abs(grid.X0 - grid2.X0) < num8;
					if (num9 || flag || flag2 || flag3)
					{
						num3++;
					}
				}
			}
		}
		List<Metric> obj2 = new List<Metric>
		{
			new Metric("tiles in the mosaic", tiles.Count.ToString(Inv)),
			new Metric("adjacent tile pairs (seams)", num3.ToString(Inv))
		};
		bool? seamsExact = audit.SeamsExact;
		obj2.Add(new Metric("seam node spacing equals the grid step exactly", (!seamsExact.HasValue) ? "not applicable (no seams)" : (seamsExact.GetValueOrDefault() ? "yes" : "NO")));
		obj2.Add(new Metric("grid step", res.Source.Info.Dx.ToString("R", Inv), "m"));
		obj2.Add(new Metric("seam check", (audit.SeamDetail.Length > 0) ? audit.SeamDetail : "single tile, nothing to join"));
		dictionary["AC-3"] = obj2;
		long num10 = part.Surface.FilledMask?.Count((bool b) => b) ?? 0;
		dictionary["AC-4"] = new List<Metric>
		{
			new Metric("nodata policy", job.Surface.Nodata.ToString()),
			new Metric("nodes filled and flagged by the build", num10.ToString("N0", Inv))
		};
		dictionary["AC-10"] = new List<Metric>
		{
			new Metric("source product(s)", string.Join(", ", job.Sources.Select((JobSource s) => s.Product).Distinct())),
			new Metric("ground point classes in an MNT", "2, 66, 9"),
			new Metric("sources that are surface models (MNS/MNH)", job.Sources.Count(delegate(JobSource s)
			{
				string product = s.Product;
				return (product == "MNS" || product == "MNH") ? true : false;
			}).ToString(Inv)),
			new Metric("audit warnings about non-ground products", audit.Items.Count((AuditItem i) => i.Id == "A-06b" && i.Status == "WARN").ToString(Inv))
		};
		dictionary["AC-7"] = new List<Metric>
		{
			new Metric("layer name carrying the stamp", part.LayerName)
		};
		string text = res.PreviousHash;
		if (text == null && job.ExpectedHashes != null && job.ExpectedHashes.TryGetValue(part.Name, out string value))
		{
			text = value;
		}
		return new ContractMeta
		{
			PluginVersion = job.Plugin,
			RhinoVersion = (rhinoVersion ?? ((job.Rhino.Length > 0) ? job.Rhino : "not running inside Rhino (headless build)")),
			Runtime = RuntimeInformation.FrameworkDescription,
			Machine = Reproducibility.Machine(),
			JobSha256 = GeometryFingerprint.JobHash(job),
			LayerName = part.LayerName,
			PartName = part.Name,
			Attribution = job.Verify.EffectiveAttribution(),
			CanonicalHash = Reproducibility.CanonicalHash(part),
			StoredHash = text,
			Sources = res.Source.Provenance.Paths.Zip(res.Source.Provenance.Sha256, (string p, string h) => (p: ProvenancePaths.Of(p, portableSources), h: h)).ToList(),
			BuildLog = res.Log.Lines.ToList(),
			Facts = dictionary,
			Acknowledged = AcknowledgedList(res),
			Capture = res.Capture,
			OriginDistanceKm = res.OriginDistanceKm
		};
	}

	public static List<string> AcknowledgedList(PipelineResult res)
	{
		Job job = res.Job;
		List<string> list = job.Acknowledged.ToList();
		string text = ((job.Audit.WarnPolicy == WarnPolicy.Ignore) ? "ignored by policy (Treat WARN as = Ignore)" : (job.AcknowledgeAllWarnings ? "acknowledged with 'acknowledge all'" : ""));
		if (text.Length > 0)
		{
			foreach (AuditItem warning in res.Audit.Warnings)
			{
				list.Add($"{warning.Id} {warning.Name}: {text}");
			}
		}
		return list;
	}

	public static string Html(PipelineResult res, ModelPart part)
	{
		return ContractReportWriter.ToHtml(part.Verification, Meta(res, part));
	}

	public static string Json(PipelineResult res, ModelPart part)
	{
		return ContractReportWriter.ToJson(part.Verification, Meta(res, part));
	}

	public static byte[] Pdf(PipelineResult res, ModelPart part)
	{
		return ContractReportWriter.ToPdf(part.Verification, Meta(res, part)).ToBytes();
	}

	public static List<string> Write(PipelineResult res, ModelPart part, string basePath, IEnumerable<string> formats)
	{
		List<string> list = new List<string>();
		if (part.Verification == null)
		{
			return list;
		}
		ContractMeta m = Meta(res, part);
		foreach (string item in formats.Select((string x) => x.Trim().ToLowerInvariant()).Distinct())
		{
			string text = basePath + ".contract." + item;
			switch (item)
			{
			case "html":
				File.WriteAllText(text, ContractReportWriter.ToHtml(part.Verification, m));
				break;
			case "json":
				File.WriteAllText(text, ContractReportWriter.ToJson(part.Verification, m));
				break;
			case "pdf":
				File.WriteAllBytes(text, ContractReportWriter.ToPdf(part.Verification, m).ToBytes());
				break;
			default:
				throw new TerraException(new Msg("E439", Severity.Block, "Unknown report format '" + item + "'.", item, "Use html, pdf or json."));
			}
			list.Add(text);
		}
		return list;
	}
}
