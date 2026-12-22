using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Terra.Audit;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;
using Terra.IO.Photos;
using Terra.Mosaic;
using Terra.Pipeline.Guards;
using Terra.Style;
using Terra.Surface;
using Terra.Verify;

namespace Terra.Pipeline;

public static class PipelineRunner
{
	public static ModelTransform DefaultOrigin(Aoi aoi, double roundTo = 100.0)
	{
		return new ModelTransform(Math.Floor(aoi.XMin / roundTo) * roundTo, Math.Floor(aoi.YMin / roundTo) * roundTo);
	}

	public static IngestResult ResolveInputs(Job job, string? cache = null)
	{
		IngestResult ingestResult = new IngestResult();
		List<JobSource> list = new List<JobSource>();
		foreach (JobSource source in job.Sources)
		{
			if (!File.Exists(source.Path) && !Directory.Exists(source.Path) && source.Origin.Length > 0 && Ingest.IsZip(source.Origin))
			{
				IngestResult res = new IngestResult();
				Ingest.ExtractZip(source.Origin, cache ?? Ingest.DefaultCache, res);
			}
			if (File.Exists(source.Path) && !Ingest.IsZip(source.Path) && source.Origin.Length > 0)
			{
				list.Add(source);
				continue;
			}
			IngestResult ingestResult2 = Ingest.Expand(new string[1] { source.Path }, cache);
			ingestResult.Items.AddRange(ingestResult2.Items);
			ingestResult.Messages.AddRange(ingestResult2.Messages);
			ingestResult.Zips.AddRange(ingestResult2.Zips);
			if (ingestResult2.Items.Count == 0 && ingestResult2.Messages.Count > 0)
			{
				list.Add(source);
				continue;
			}
			bool flag = File.Exists(source.Path) && !Ingest.IsZip(source.Path);
			foreach (IngestItem it in ingestResult2.Items)
			{
				InputKind kind = it.Kind;
				if ((kind == InputKind.Elevation || kind == InputKind.PointCloud) ? true : false)
				{
					list.Add(flag ? source : new JobSource
					{
						Path = it.Path,
						Origin = it.Origin,
						Product = source.Product,
						Crs = source.Crs,
						Vertical = source.Vertical,
						VerticalUnit = source.VerticalUnit
					});
					continue;
				}
				if (it.Kind == InputKind.Photo && !job.Images.Any((JobImage i) => i.Path == it.Path))
				{
					job.Images.Add(new JobImage
					{
						Path = it.Path,
						Origin = it.Origin
					});
					continue;
				}
				bool flag2 = flag;
				if (flag2)
				{
					kind = it.Kind;
					bool flag3 = ((kind == InputKind.Elevation || kind == InputKind.PointCloud) ? true : false);
					flag2 = !flag3;
				}
				if (flag2)
				{
					list.Add(source);
				}
			}
		}
		List<JobSource> list2 = new List<JobSource>();
		HashSet<string> hashSet = new HashSet<string>();
		foreach (JobSource item in list)
		{
			if (hashSet.Add(Path.GetFullPath(item.Path)))
			{
				list2.Add(item);
			}
		}
		job.Sources = list2;
		Msg msg = ingestResult.Messages.FirstOrDefault(delegate(Msg m)
		{
			bool flag4 = m.Severity == Severity.Block;
			if (flag4)
			{
				bool flag5;
				switch (m.Code)
				{
				case "E222":
				case "E223":
				case "E220":
				case "E221":
					flag5 = true;
					break;
				default:
					flag5 = false;
					break;
				}
				flag4 = flag5;
			}
			return flag4;
		});
		if (msg != null)
		{
			throw new TerraException(msg);
		}
		return ingestResult;
	}

	/// <summary>The text of the audit row "Mosaic" when the tiles cannot be joined: the message in the language of the run, with its evidence (fix round U: the row used the English text in a French run).</summary>
	internal static string MosaicRowText(Msg m)
	{
		Msg shown = MessageLocalization.Localize(m);
		return shown.Text + ((shown.Evidence.Length > 0) ? (" (" + shown.Evidence + ")") : "");
	}

	public static (IElevationSource source, AuditReport audit, List<IDisposable> handles) Prepare(Job job, AuditOptions? ao = null, CancellationToken ct = default(CancellationToken), Action<int, int>? onSource = null, Action<double>? onIndex = null)
	{
		AuditOptions ao2 = ao;
		JobValidator.Check(job);
		using (ct.CanBeCanceled ? Cancel.Scope(ct) : null)
		{
			OverlapRules.Require(job.OverlapRule);
			if (ao2 == null)
			{
				ao2 = new AuditOptions();
			}
			// credit from provenance: the record the data finder wrote beside each downloaded file, recomputed on every run (never stored in the setting)
			job.Verify.DerivedCredits().Clear();
			job.Verify.DerivedCredits().AddRange(ProvenanceFile.CreditsFor(job.Sources.Select((JobSource q) => q.Path)));
			ao2.AllowResampling = job.DataOps.Resample.Policy != ResamplePolicy.Block;
			PipelinePolicy.ApplyJob(ao2, job);
			AuditOptions auditOptions = ao2;
			if (auditOptions.AoiArea == null)
			{
				Aoi aoi2 = (auditOptions.AoiArea = job.Aoi);
			}
			IngestResult ingestResult = ResolveInputs(job);
			List<TileInfo> list = new List<TileInfo>();
			List<(IElevationSource, string)> list2 = new List<(IElevationSource, string)>();
			List<IDisposable> list3 = new List<IDisposable>();
			List<JobSource> list4 = new List<JobSource>();
			List<JobSource> cloudJs = new List<JobSource>();
			List<AuditItem> jp2Skipped = new List<AuditItem>();
			Dictionary<int, RasterOpened> dictionary = new Dictionary<int, RasterOpened>();
			string commonTarget = CommonGeographicTarget(job);
			// sources whose coordinate system counts in feet (or another unit than the metre) are presented in metres; what was converted is listed here for the audit and for the job's own coordinates
			List<(CrsUnitFactors Factors, string OriginalCrs, string Name)> converted = new List<(CrsUnitFactors, string, string)>();
			try
			{
				int num = 0;
				foreach (JobSource source2 in job.Sources)
				{
					ct.ThrowIfCancellationRequested();
					onSource?.Invoke(num++, job.Sources.Count);
					if (!File.Exists(source2.Path))
					{
						throw new TerraException(Messages.E101("missing file " + source2.Path));
					}
					FileKind fileKind = FileDetect.DetectFile(source2.Path);
					if ((fileKind == FileKind.Las || (uint)(fileKind - 8) <= 3u) ? true : false)
					{
						cloudJs.Add(source2);
						continue;
					}
					if (RasterOpener.IsExtraRaster(fileKind))
					{
						string fileName = Path.GetFileName(source2.Path);
						IgnNameParser.TryParse(fileName, out IgnName name);
						Sidecar sidecar = Sidecar.TryLoadFor(source2.Path);
						RasterOpened rasterOpened;
						try
						{
							rasterOpened = RasterOpener.Open(source2.Path, fileKind, (source2.Crs.Length > 0) ? source2.Crs : (job.Place.Crs ?? ""), source2.Vertical, job.Input, commonTarget, false, (fileKind == FileKind.Jp2) ? AreaBox(job.Aoi) : null, (fileKind == FileKind.Jp2) ? onIndex : null);
						}
						catch (TerraException e) when (fileKind == FileKind.Xyz && XyzGridSource.IsNotLattice(e))
						{
							cloudJs.Add(source2);
							continue;
						}
						catch (TerraException ex)
						{
							list4.Add(source2);
							list.Add(new TileInfo(source2.Path, fileName, default(GridInfo), null, name, sidecar, "", new FileInfo(source2.Path).Length, null, ex.Msg));
							continue;
						}
						list4.Add(source2);
						IElevationSource source = rasterOpened.Source;
						if (source is IDisposable item)
						{
							list3.Add(item);
						}
						if (rasterOpened.OutsideArea)
						{
							// a JPEG 2000 raster that does not touch the area: it is not read (its size may be billions of cells); the audit says so
							list4.RemoveAt(list4.Count - 1);
							if (rasterOpened.Jp2 != null)
							{
								Jp2Finding outside = rasterOpened.Jp2.OutsideAreaFinding(fileName);
								jp2Skipped.Add(new AuditItem(outside.Id, outside.Name, outside.Status, outside.Text));
							}
							continue;
						}
						IElevationSource metric = UnitScaledSource.Normalise(source, out CrsUnitFactors rasterUnits, source2.VerticalUnit);
						if (!ReferenceEquals(metric, source))
						{
							converted.Add((rasterUnits, source.Info.Horizontal, fileName));
						}
						list2.Add((metric, fileName));
						dictionary[list.Count] = rasterOpened;
						list.Add(new TileInfo(source2.Path, fileName, metric.Info, null, name, sidecar, source.Provenance.Sha256[0], new FileInfo(source2.Path).Length, TileLoader.ComputeStats(metric, ao2), null));
						continue;
					}
					list4.Add(source2);
					GeoTiffSource geoTiffSource;
					TileInfo tileInfo;
					(geoTiffSource, tileInfo) = TileLoader.Load(source2.Path, ao2, job.Input.Band);
					// a GeoTIFF that states no coordinate system takes the one the person named for the file or for the model (FixZ); it is said in the audit as "CRS assumed", never silently
					string namedTiffCrs = (source2.Crs.Length > 0) ? source2.Crs : (job.Place.Crs ?? "");
					bool tiffCrsNamed = false;
					if (geoTiffSource != null)
					{
						double[] affine = geoTiffSource.Header.Affine;
						if (affine != null)
						{
							string affineCrsCode = geoTiffSource.Header.CrsCode;
							if (string.IsNullOrEmpty(affineCrsCode) && tileInfo.Grid.Horizontal.Length == 0 && namedTiffCrs.Length > 0)
							{
								affineCrsCode = namedTiffCrs;
								tiffCrsNamed = true;
							}
							AffineSource affineSource = new AffineSource(geoTiffSource, affine, geoTiffSource.Header.RasterType == RasterType.PixelIsPoint, affineCrsCode, tileInfo.Grid.Vertical);
							IElevationSource affineMetric = UnitScaledSource.Normalise(affineSource, out CrsUnitFactors affineUnits, source2.VerticalUnit);
							if (!ReferenceEquals(affineMetric, affineSource))
							{
								converted.Add((affineUnits, affineSource.Info.Horizontal, tileInfo.Name));
							}
							tileInfo = tileInfo with
							{
								Grid = affineMetric.Info,
								Stats = TileLoader.ComputeStats(affineMetric, ao2)
							};
							list3.Add(geoTiffSource);
							list2.Add((affineMetric, tileInfo.Name));
							if (!affineSource.Exact || tiffCrsNamed)
							{
								dictionary[list.Count] = new RasterOpened(affineSource, "rotated GeoTIFF", tiffCrsNamed, tiffCrsNamed ? "named by the person (the file states none)" : "", affineSource.Exact ? null : affineSource.Description, tiffCrsNamed ? namedTiffCrs : System.FormattableString.Invariant($"a grid rotated by {affineSource.RotationDegrees:0.###} degrees"));
							}
							list.Add(tileInfo);
							continue;
						}
					}
					if (geoTiffSource != null)
					{
						IElevationSource tiffBase = geoTiffSource;
						if (tileInfo.Grid.Horizontal.Length == 0 && namedTiffCrs.Length > 0)
						{
							tiffBase = new CrsAssignedSource(geoTiffSource, namedTiffCrs, source2.Vertical);
							tileInfo = tileInfo with
							{
								Grid = tiffBase.Info
							};
							dictionary[list.Count] = new RasterOpened(tiffBase, "GeoTIFF", CrsAssumed: true, "named by the person (the file states none)", null, namedTiffCrs);
						}
						IElevationSource tiffMetric = UnitScaledSource.Normalise(tiffBase, out CrsUnitFactors tiffUnits, source2.VerticalUnit);
						if (!ReferenceEquals(tiffMetric, tiffBase))
						{
							converted.Add((tiffUnits, tiffBase.Info.Horizontal, tileInfo.Name));
							tileInfo = tileInfo with
							{
								Grid = tiffMetric.Info,
								Stats = TileLoader.ComputeStats(tiffMetric, ao2)
							};
						}
						list.Add(tileInfo);
						list3.Add(geoTiffSource);
						list2.Add((tiffMetric, tileInfo.Name));
					}
					else
					{
						list.Add(tileInfo);
					}
				}
				PointCloudSet clouds = null;
				if (cloudJs.Count > 0)
				{
					clouds = PointCloudSet.Open(cloudJs.Select((JobSource c) => c.Path), census: true, default(CancellationToken), job.Input, delegate(string p)
					{
						string p2 = p;
						JobSource jobSource3 = cloudJs.FirstOrDefault((JobSource c) => c.Path == p2);
						return (jobSource3 == null) ? (Crs: null, Vertical: null) : (Crs: (jobSource3.Crs.Length > 0) ? jobSource3.Crs : (job.Place.Crs ?? ""), Vertical: jobSource3.Vertical);
					}, delegate(string p)
					{
						string p3 = p;
						return cloudJs.FirstOrDefault((JobSource c) => c.Path == p3)?.VerticalUnit;
					});
					list3.Add(clouds);
					foreach (CloudUnits convertedCloud in clouds.Conversions)
					{
						converted.Add((new CrsUnitFactors(convertedCloud.Horizontal, convertedCloud.Vertical, VerticalStated: false), convertedCloud.OriginalCrs, Path.GetFileName(convertedCloud.Path)));
					}
				}
				// the job names the area, the origin and control points in the unit of the data's coordinate system: they become metres here, once (the job is marked)
				if (converted.Count > 0)
				{
					// kept with the handles so that a run that reuses this preparation (RunPrepared, with another copy of the job) converts the coordinates of its own job as well
					list3.Add(new UnitConversion(converted[0].Factors.Horizontal, converted[0].Factors.Vertical));
					Aoi areaBefore = job.Aoi;
					if (JobUnits.ToMetres(job, converted[0].Factors.Horizontal, converted[0].Factors.Vertical) && ReferenceEquals(ao2.AoiArea, areaBefore))
					{
						ao2.AoiArea = job.Aoi;
					}
				}
				MosaicSource mosaicSource = null;
				List<TileInfo> auditInfos;
				List<AuditItem> list5 = DuplicateTiles.Find(list, list2, out auditInfos);
				IElevationSource elevationSource;
				if (list.Where((TileInfo i) => i.LoadError != null).ToList().Count == 0 && list2.Count > 0)
				{
					OverlapRule overlap = OverlapRules.Require(job.OverlapRule);
					try
					{
						mosaicSource = new MosaicSource(list2, overlap, MosaicOptions.From(job.DataOps));
						elevationSource = mosaicSource;
					}
					catch (TerraException ex2)
					{
						AuditReport auditReport = Auditor.Run(auditInfos, null, ao2);
						List<AuditItem> items = auditReport.Items.Concat(list5).Append(new AuditItem("A-07", "Mosaic", "BLOCK", MosaicRowText(ex2.Msg), ex2.Msg)).ToList();
						return (source: null, audit: new AuditReport(items, list, auditReport.PlacementDeviation, auditReport.SeamsExact, auditReport.SeamRatioOk, auditReport.SeamDetail), handles: list3);
					}
				}
				else
				{
					elevationSource = null;
				}
				AuditReport auditReport2 = ((list.Count > 0) ? Auditor.Run(auditInfos, mosaicSource, ao2) : new AuditReport(new List<AuditItem>(), list, null, null, SeamRatioOk: true, ""));
				if (string.IsNullOrWhiteSpace(job.Verify.EffectiveAttribution()) && !string.IsNullOrWhiteSpace(auditReport2.Attribution))
				{
					job.Verify.DerivedCredits().Add(auditReport2.Attribution);
				}
				if (list5.Count > 0)
				{
					auditReport2 = auditReport2 with
					{
						Items = auditReport2.Items.Concat(list5).ToList()
					};
				}
				if (clouds != null)
				{
					List<AuditItem> second = PointCloudAudit.Items(clouds.Infos, ao2, job.Points.ClassSet());
					auditReport2 = auditReport2 with
					{
						Items = auditReport2.Items.Where((AuditItem i) => !(i.Id == "A-22") || clouds.Infos.Count <= 0).Concat(second).ToList(),
						Clouds = clouds.Infos
					};
				}
				if (clouds != null && clouds.NamedVerticalUnits.Count > 0)
				{
					// heights are never converted without saying so (FixZ): the unit the person named is one row of the audit
					List<AuditItem> namedUnits = new List<AuditItem>();
					foreach (IGrouping<string, (string Path, string Unit)> g in clouds.NamedVerticalUnits.GroupBy(n => n.Unit, StringComparer.Ordinal))
					{
						string files = string.Join(", ", g.Select(n => Path.GetFileName(n.Path)).Distinct(StringComparer.Ordinal));
						namedUnits.Add(new AuditItem("A-03", "Height unit named by you: " + g.Key, "INFO", Bi.T("the heights of " + files + " are counted in " + VerticalUnitChoice.Describe(g.Key, false) + " because you said so; they were converted to metres when read", "les altitudes de " + files + " sont comptées en " + VerticalUnitChoice.Describe(g.Key, true) + " parce que vous l'avez indiqué ; elles ont été converties en mètres à la lecture")));
					}
					auditReport2 = auditReport2 with
					{
						Items = auditReport2.Items.Concat(namedUnits).ToList()
					};
				}
				if (converted.Count > 0)
				{
					List<AuditItem> unitItems = new List<AuditItem>();
					foreach (IGrouping<string, (CrsUnitFactors Factors, string OriginalCrs, string Name)> group in converted.GroupBy(c => c.OriginalCrs, StringComparer.Ordinal))
					{
						CrsUnitFactors f = group.First().Factors;
						unitItems.Add(new AuditItem("A-02", "Length unit converted: " + ModelCrs.Describe(group.Key), "INFO", Bi.T("the coordinate system counts in " + LengthUnits.DescribeUnit(f.Horizontal) + "; heights in " + LengthUnits.DescribeUnit(f.Vertical) + (f.VerticalStated ? " (stated by the vertical coordinate system)" : " (no vertical coordinate system states another unit)") + ". " + string.Join(", ", group.Select(c => c.Name).Distinct(StringComparer.Ordinal)) + " " + (group.Count() == 1 ? "was" : "were") + " converted to metres when read, and the area, origin and control points of the job, given in that unit, were converted too; everything below is in metres of the same projection", "le système de coordonnées compte en " + FrenchPhrases.Translate(LengthUnits.DescribeUnit(f.Horizontal)) + " ; altitudes en " + FrenchPhrases.Translate(LengthUnits.DescribeUnit(f.Vertical)) + (f.VerticalStated ? " (indiqué par le système altimétrique)" : " (aucun système altimétrique n'indique une autre unité)") + ". " + string.Join(", ", group.Select(c => c.Name).Distinct(StringComparer.Ordinal)) + (group.Count() == 1 ? " a été converti" : " ont été convertis") + " en mètres à la lecture, et la zone, l'origine et les points de contrôle du job, donnés dans cette unité, l'ont été aussi ; tout ce qui suit est en mètres de la même projection")));
					}
					auditReport2 = auditReport2 with
					{
						Items = auditReport2.Items.Concat(unitItems).ToList()
					};
				}
				if (dictionary.Count > 0)
				{
					List<AuditItem> list6 = new List<AuditItem>();
					foreach (KeyValuePair<int, RasterOpened> item3 in dictionary.OrderBy((KeyValuePair<int, RasterOpened> k) => k.Key))
					{
						item3.Deconstruct(out var key, out var value);
						int index = key;
						RasterOpened rasterOpened2 = value;
						string name2 = list[index].Name;
						if (rasterOpened2.CrsAssumed)
						{
							list6.Add(new AuditItem("A-02", "CRS assumed: " + name2, "WARN", rasterOpened2.Format + Bi.T(": the file has no coordinate system; the job's ", " : le fichier n'a pas de système de coordonnées ; celui du job, ") + list[index].Grid.Horizontal + Bi.T(" is used", ", est utilisé"), InputMessages.W800(list[index].Grid.Horizontal, name2)));
						}
						if (rasterOpened2.Jp2 != null)
						{
							foreach (Jp2Finding jf in rasterOpened2.Jp2.Findings(name2))
							{
								list6.Add(new AuditItem(jf.Id, jf.Name, jf.Status, jf.Text));
							}
						}
						if (rasterOpened2.Regrid != null)
						{
							list6.Add(new AuditItem("A-07", "Raster re-gridded: " + name2, "WARN", rasterOpened2.Format + ": " + rasterOpened2.Regrid, InputMessages.W804(rasterOpened2.FileCrs, list[index].Grid.Horizontal, name2)));
						}
					}
					if (list6.Count > 0)
					{
						auditReport2 = auditReport2 with
						{
							Items = auditReport2.Items.Concat(list6).ToList()
						};
					}
				}
				if (jp2Skipped.Count > 0)
				{
					auditReport2 = auditReport2 with
					{
						Items = auditReport2.Items.Concat(jp2Skipped).ToList()
					};
				}
				List<AuditItem> list7 = new List<AuditItem>();
				List<(string Name, string Product)> list8 = new List<(string Name, string Product)>();
				for (int j = 0; j < list4.Count && j < list.Count; j++)
				{
					if (list[j].LoadError == null && list[j].NameInfo == null)
					{
						list8.Add((list[j].Name, (list4[j].Product ?? "MNT").Trim().ToUpperInvariant()));
					}
				}
				List<string> list9 = list8.Select<(string Name, string Product), string>(((string Name, string Product) d) => d.Product).Concat(from t in list
					where t.LoadError == null && t.NameInfo != null
					select t.NameInfo.Product.ToUpperInvariant()).Distinct()
					.OrderBy<string, string>((string x) => x, StringComparer.Ordinal)
					.ToList();
				if (list9.Count > 1 && !auditReport2.Items.Any((AuditItem x) => x.Id == "T-04"))
				{
					list7.Add(new AuditItem("T-04", "Mixed product types", "BLOCK", Bi.T("sources of ", "des sources de types ") + string.Join(", ", list9) + Bi.T(" are present: ", " sont présentes : ") + string.Join("; ", from g in (from d in list8
							group d by d.Product).OrderBy<IGrouping<string, (string Name, string Product)>, string>((IGrouping<string, (string Name, string Product)> g) => g.Key, StringComparer.Ordinal)
						select g.Key + ": " + string.Join(", ", g.Select(((string Name, string Product) d) => d.Name))), PolicyMessages.E206(string.Join(", ", list9))));
				}
				foreach (var item4 in list8.Where<(string Name, string Product)>(((string Name, string Product) d) => !ao2.AcceptedProducts.Contains<string>(d.Product, StringComparer.OrdinalIgnoreCase)))
				{
					list7.Add(new AuditItem("A-06b", "Product type: " + item4.Item1, "WARN", item4.Item2 + Bi.T(" is not bare earth (declared in the job)", " n'est pas du sol nu (déclaré dans le job)"), Messages.W303(item4.Item2)));
				}
				if (list7.Count > 0)
				{
					auditReport2 = auditReport2 with
					{
						Items = auditReport2.Items.Concat(list7).ToList()
					};
				}
				auditReport2 = RefineEstimate(auditReport2, job, elevationSource);
				if (ingestResult.Items.Count > 0 && (ingestResult.Zips.Count > 0 || ingestResult.Items.Count > list.Count))
				{
					auditReport2 = auditReport2 with
					{
						Items = (from x in Ingest.Inventory(ingestResult)
							select new AuditItem("A-00", x.Name, x.Status, x.Evidence)).Concat(auditReport2.Items).ToList()
					};
				}
				List<string> list10 = new List<string>();
				foreach (var (jobSource, tileInfo2) in list4.Zip(list, (JobSource a, TileInfo b) => (a: a, b: b)))
				{
					if (!(tileInfo2.LoadError != null) && tileInfo2.Sha256.Length != 0)
					{
						if (jobSource.Sha256.Length == 0)
						{
							jobSource.Sha256 = tileInfo2.Sha256;
						}
						else if (!string.Equals(jobSource.Sha256, tileInfo2.Sha256, StringComparison.OrdinalIgnoreCase))
						{
							list10.Add(tileInfo2.Name);
						}
					}
				}
				if (clouds != null)
				{
					foreach (var (jobSource2, cloudInfo) in from c in cloudJs
						where clouds.Infos.Any((CloudInfo i) => i.Path == c.Path)
						select (c: c, clouds.Infos.First((CloudInfo i) => i.Path == c.Path)))
					{
						if (!(cloudInfo.LoadError != null) && cloudInfo.Sha256.Length != 0)
						{
							if (jobSource2.Sha256.Length == 0)
							{
								jobSource2.Sha256 = cloudInfo.Sha256;
							}
							else if (!string.Equals(jobSource2.Sha256, cloudInfo.Sha256, StringComparison.OrdinalIgnoreCase))
							{
								list10.Add(cloudInfo.Name);
							}
						}
					}
				}
				if (list10.Count > 0)
				{
					auditReport2 = auditReport2 with
					{
						Items = auditReport2.Items.Append(new AuditItem("A-23", "Hash stability (job file)", "BLOCK", Bi.T("changed since the job was saved: ", "modifiés depuis l'enregistrement du job : ") + string.Join(", ", list10), new Msg("E103", Severity.Block, "A source file changed since the job was saved.", string.Join(", ", list10), "Check the files; update the job's hashes only if you intend to use the new data."))).ToList()
					};
				}
				auditReport2 = PipelinePolicy.ApplyWarnPolicy(auditReport2, job);
				return (source: elevationSource, audit: auditReport2, handles: list3);
			}
			catch
			{
				foreach (IDisposable item5 in list3)
				{
					item5.Dispose();
				}
				throw;
			}
		}
	}

	/// <summary>
	/// When a job holds several rasters in geographic coordinates (degrees), they must all be brought to ONE map system or the tiles would each get the zone of their own middle and the
	/// audit would refuse them as mixed (tiles on both sides of the antimeridian or of a zone border). The zone is chosen once, from all of them together. Empty = nothing to unify.
	/// </summary>
	internal static string CommonGeographicTarget(Job job)
	{
		if (job.Sources.Count < 2 || !string.IsNullOrWhiteSpace(job.Input.RegridCrs))
		{
			return "";
		}
		List<GridInfo> grids = new List<GridInfo>();
		foreach (JobSource s in job.Sources)
		{
			try
			{
				if (!File.Exists(s.Path))
				{
					continue;
				}
				FileKind kind = FileDetect.DetectFile(s.Path);
				if (!RasterOpener.IsExtraRaster(kind))
				{
					continue;
				}
				RasterOpened probe = RasterOpener.Open(s.Path, kind, (s.Crs.Length > 0) ? s.Crs : (job.Place.Crs ?? ""), s.Vertical, job.Input, "", probeOnly: true);
				try
				{
					if (WarpedSource.IsGeographic(probe.Source.Info.Horizontal))
					{
						grids.Add(probe.Source.Info);
					}
				}
				finally
				{
					(probe.Source as IDisposable)?.Dispose();
				}
			}
			catch (TerraException)
			{
				// a file that cannot be opened is reported by the real open that follows
			}
		}
		return grids.Count < 2 ? "" : WarpedSource.ChooseCommonTarget(grids, "");
	}

	/// <summary>The bounding box of the area of a job in its own coordinates (xmin, ymin, xmax, ymax), or null when no area is chosen.</summary>
	internal static double[]? AreaBox(Aoi? aoi)
	{
		if (aoi == null || !(aoi.XMax > aoi.XMin) || !(aoi.YMax > aoi.YMin))
		{
			return null;
		}
		return new[] { aoi.XMin, aoi.YMin, aoi.XMax, aoi.YMax };
	}

	private static PipelineResult RunCore(Job job, Progress? progress, AuditOptions? ao, string? previousHash, (IElevationSource source, AuditReport audit, List<IDisposable> handles)? prepared = null, string lodSuffix = "")
	{
		Job job2 = job;
		Progress progress2 = progress;
		if (job2.Aoi == null && !job2.DataOps.AoiFrom.IsSet)
		{
			throw new TerraException(Messages.E130(Messages.NoAreaEvidence));
		}
		DataOpsRanges.Check(job2);
		if (job2.Aoi != null)
		{
			AoiGeometry.Require(job2.Aoi);
		}
		foreach (AreaSpec area in job2.DataOps.Areas)
		{
			if (area.Aoi != null)
			{
				AoiGeometry.Require(area.Aoi);
			}
		}
		if (previousHash == null)
		{
			Dictionary<string, string> expectedHashes = job2.ExpectedHashes;
			previousHash = ((expectedHashes != null && expectedHashes.Count > 0) ? string.Join(";", expectedHashes.Select((KeyValuePair<string, string> kv) => kv.Key + "=" + kv.Value)) : null);
		}
		progress2?.Step("ingest", 0.02);
		(IElevationSource source, AuditReport audit, List<IDisposable> handles) obj = prepared ?? Prepare(job2, ao, default(CancellationToken), null, (progress2 == null) ? null : (Action<double>)((double f) => progress2.Step("jp2index", f)));
		IElevationSource elevationSource = obj.source;
		AuditReport item = obj.audit;
		List<IDisposable> item2 = obj.handles;
		// the data were converted from feet (or another unit) to metres when they were prepared: this job's own coordinates (area, origin, control points) are converted too, once
		UnitConversion unitConversion = item2.OfType<UnitConversion>().FirstOrDefault();
		if (unitConversion != null)
		{
			JobUnits.ToMetres(job2, unitConversion.Horizontal, unitConversion.Vertical);
		}
		bool flag = false;
		try
		{
			if (item.HasBlock)
			{
				AuditItem auditItem = item.Items.First((AuditItem i) => i.Status == "BLOCK");
				throw new TerraException(auditItem.Message ?? new Msg("E100", Severity.Block, auditItem.Name + ": " + auditItem.Evidence, "", "Resolve the BLOCK items in the audit."));
			}
			bool ignoreWarn = job2.Audit.WarnPolicy == WarnPolicy.Ignore;
			List<AuditItem> list = item.Warnings.Where((AuditItem w) => !ignoreWarn && !job2.AcknowledgeAllWarnings && !job2.Acknowledged.Contains(w.Id + ":" + w.Name) && !job2.Acknowledged.Contains(w.Id)).ToList();
			if (list.Count > 0)
			{
				throw new TerraException(new Msg("E050", Severity.Block, $"{list.Count} warning(s) need acknowledgement before building: " + string.Join("; ", list.Select((AuditItem u) => u.Id + " " + u.Name)), "", "Acknowledge each warning (it is recorded in the report) or fix its cause."));
			}
			progress2?.Step("audit", 0.1);
			IElevationSource elevationSource2 = elevationSource;
			PointTinModel pointTinModel = null;
			PointCloudSet pointCloudSet = item2.OfType<PointCloudSet>().FirstOrDefault();
			BuildLog buildLog = new BuildLog();
			if (pointCloudSet != null && pointCloudSet.Files.Count > 0 && (job2.Surface.Mode == SurfaceMode.PointCloudTin || elevationSource == null))
			{
				pointTinModel = PointCloudStage.BuildModel(pointCloudSet, job2.Aoi, job2, progress2, buildLog);
				ArraySource arraySource = PointCloudStage.Rasterize(pointTinModel, job2.Aoi, job2.Points.RasterStep, pointCloudSet);
				if (job2.Surface.Mode == SurfaceMode.PointCloudTin || elevationSource == null)
				{
					elevationSource = arraySource;
				}
				if (job2.Surface.Mode != SurfaceMode.PointCloudTin)
				{
					buildLog.Add("pointRaster", $"node grid {arraySource.Info.Cols} x {arraySource.Info.Rows}, step {arraySource.Info.Step} m, made from the classified points");
					pointTinModel = null;
				}
			}
			else if (pointCloudSet != null && pointCloudSet.Files.Count > 0)
			{
				buildLog.Add("pointcloud", "point-cloud files are not used: elevation grids are present and the surface mode is not PointCloudTin");
			}
			if (job2.Surface.Mode == SurfaceMode.PointCloudTin && pointTinModel == null)
			{
				throw new TerraException(PointMessages.E135());
			}
			if (elevationSource == null)
			{
				throw new TerraException(Messages.E101("no elevation grid or point cloud among the sources"));
			}
			List<Msg> list2 = new List<Msg>();
			if (job2.Aoi == null)
			{
				AoiTools.Resolve(job2, elevationSource, list2);
			}
			OriginResult originResult = job2.OriginChoice?.Build(job2.Aoi, job2.Origin);
			string statedVertical = elevationSource.Info.Vertical ?? "";
			HeightHandling.Applied applied = HeightHandling.Apply(job2.Height, elevationSource, job2.Aoi);
			elevationSource = applied.Source;
			ModelTransform modelTransform = originResult?.Transform ?? ((job2.Origin.OriginX == 0.0 && job2.Origin.OriginY == 0.0) ? job2.Origin with
			{
				OriginX = DefaultOrigin(job2.Aoi).OriginX,
				OriginY = DefaultOrigin(job2.Aoi).OriginY
			} : job2.Origin);
			string text = "";
			if (job2.PrintScale != 1.0 && Compat.IsFinite(job2.PrintScale) && job2.PrintScale > 0.0)
			{
				if (modelTransform.Scale == 1.0)
				{
					modelTransform = modelTransform with
					{
						Scale = 1.0 / job2.PrintScale
					};
					text = System.FormattableString.Invariant($"print scale 1:{job2.PrintScale.ToString("0.###", CultureInfo.InvariantCulture)} applied after verification as model scale {modelTransform.Scale:R}");
				}
				else
				{
					text = PolicyMessages.W384("1:" + job2.PrintScale.ToString("0.###", CultureInfo.InvariantCulture)).ToString();
				}
			}
			ModelCrs.RequireNamed(elevationSource.Info.Horizontal);
			string horizontal = elevationSource.Info.Horizontal;
			// the heights that are converted to ellipsoidal ones are those of the height system of the model that served the place (a national model or the world geoid that come with Terra); with a grid the person gives, the height system the data state
			string vertical = ((job2.Height.Mode == HeightMode.GeoidToEllipsoidal) ? ((applied.Converted != null) ? (HeightGrid.IsShipped(applied.Converted.Model.Name) ? applied.Converted.Model.VerticalCrsId : statedVertical) : statedVertical) : elevationSource.Info.Vertical);
			HeightMode mode = job2.Height.Mode;
			double offset = job2.Height.Offset;
			string model = applied.Converted?.Model.Name;
			double? separationMin = applied.Converted?.SeparationRange.Min;
			double? separationMax = applied.Converted?.SeparationRange.Max;
			OriginChoice? originChoice = job2.OriginChoice;
			DatumContext datum = new DatumContext(horizontal, vertical, mode, offset, model, separationMin, separationMax, null, (originChoice != null && originChoice.Mode == OriginMode.Custom) ? job2.OriginChoice.Z : 0.0);
			PipelineResult res = new PipelineResult
			{
				Job = job2,
				Source = elevationSource,
				OriginalSource = elevationSource,
				PointModel = pointTinModel,
				Audit = item,
				PreviousHash = previousHash,
				PreparedSource = ((pointCloudSet == null && elevationSource2 != null) ? new(IElevationSource, AuditReport)?((elevationSource2, item)) : null),
				Transform = modelTransform with
				{
					ZOffset = modelTransform.ZOffset + applied.ZOffset
				},
				OriginDescription = (originResult?.Description ?? Bi.T($"south-west corner of the area rounded down to 100 m = ({modelTransform.OriginX}, {modelTransform.OriginY})", $"angle sud-ouest de la zone arrondi vers le bas à 100 m = ({modelTransform.OriginX}, {modelTransform.OriginY})")),
				HeightDescription = applied.Description,
				Datum = datum
			};
			res.Log.Level = job2.Verify.LogLevel;
			if (text.Length > 0)
			{
				res.Log.Add("scale", text);
				if (text.StartsWith("[W384"))
				{
					res.Messages.Add(PolicyMessages.W384("1:" + job2.PrintScale.ToString("0.###", CultureInfo.InvariantCulture)));
				}
			}
			double? num = PipelinePolicy.OriginDistanceKm(job2, modelTransform);
			if (num.HasValue)
			{
				double valueOrDefault = num.GetValueOrDefault();
				res.OriginDistanceKm = valueOrDefault;
				res.Log.Debug("origin", System.FormattableString.Invariant($"farthest corner of the area is {valueOrDefault:F3} km from the model origin"));
				if (valueOrDefault * 1000.0 > 1000.0)
				{
					res.Messages.Add(Messages.W306());
				}
			}
			CaptureCensus census = item.Census;
			if ((object)census != null)
			{
				res.Messages.Add(Messages.W307(census.AcquisitionFrom, census.AcquisitionTo));
				res.Log.Add("capture", census.Describe());
			}
			if (originResult != null)
			{
				res.Messages.AddRange(originResult.Messages);
				res.Log.Add("origin", originResult.Description);
			}
			if (res.OriginDistanceKm > (ao?.FarFromOriginKm ?? 5.0) && !res.Messages.Any((Msg m) => m.Code == "W305"))
			{
				res.Messages.Add(Messages.W305(res.OriginDistanceKm));
			}
			res.Messages.AddRange(applied.Messages.Where((Msg m) => m.Severity != 0 || job2.Height.Mode != HeightMode.AsSupplied));
			res.Log.Add("heights", applied.Description + ((applied.Converted != null && applied.Converted.Model is HeightGrid heightGrid && heightGrid.Sha256.Length > 0) ? ("; grid sha256 " + heightGrid.Sha256.Substring(0, 16)) : ""));
			res.Messages.AddRange(list2);
			ImageryStage.Resolve(res, progress2);
			res.Log.Add("job", $"plugin {job2.Plugin}; sources {job2.Sources.Count}; hashes {string.Join(",", elevationSource.Provenance.Sha256.Select((string h) => h.Substring(0, 12)))}");
			foreach (AuditItem warning in item.Warnings)
			{
				res.Log.Warn(ignoreWarn ? "warning-ignored" : "warning-acknowledged", $"{warning.Id} {warning.Name}: {warning.Evidence}");
			}
			foreach (string line in buildLog.Lines)
			{
				res.Log.Add("pointcloud", line);
			}
			PreflightBudgets(job2, elevationSource, res);
			if (elevationSource is MosaicSource mosaicSource)
			{
				res.Messages.AddRange(mosaicSource.Messages);
				foreach (var (text2, text3) in mosaicSource.Resampled)
				{
					res.Log.Add("mosaic", text2 + ": " + text3);
				}
				foreach (SeamBlendStat blendStat in mosaicSource.BlendStats)
				{
					res.Log.Add("mosaic", System.FormattableString.Invariant($"seam blend {blendStat.A}|{blendStat.B}: width {blendStat.Width}, max change {blendStat.MaxChange:G6} m"));
				}
			}
			List<Msg> list3 = AoiGuard.Evaluate(elevationSource.Info, job2.Aoi, job2.Surface, SimpleBudget.FromJob(job2), job2.DataOps.BufferMeters);
			Msg msg = list3.FirstOrDefault((Msg m) => m.Severity == Severity.Block);
			if ((object)msg != null)
			{
				throw new TerraException(msg);
			}
			res.Messages.AddRange(list3);
			(int, int) value = TilePipeline.SplitGrid(job2, elevationSource.Info, modelTransform.Scale);
			if (job2.Solid.SplitSize > 0.0 && (value.Item1 > 1 || value.Item2 > 1))
			{
				res.Log.Add("split", $"blocks of {job2.Solid.SplitSize.ToString("R", CultureInfo.InvariantCulture)} model units: {value.Item1} x {value.Item2}");
			}
			List<Aoi> parts = SplitAois(job2.Aoi, elevationSource.Info, value.Item1, value.Item2);
			IElevationSource elevationSource3 = ((job2.Surface.Nodata == NodataPolicy.OtherSource) ? DataOpsStage.OpenOther(job2.DataOps.Fill) : null);
			if (elevationSource3 is IDisposable item3)
			{
				item2.Add(item3);
			}
			DataOpsState dataOpsState = DataOpsStage.Apply(job2, elevationSource, parts, res.Log, res.Messages, elevationSource3, progress2);
			res.DataOps = dataOpsState;
			IElevationSource elevationSource4 = dataOpsState?.BuildSource ?? elevationSource;
			if (dataOpsState != null)
			{
				res.Source = dataOpsState.VerifySource;
			}
			SurfaceOptions surfaceOptions = dataOpsState?.Adjust(job2.Surface) ?? job2.Surface;
			List<string> list4 = DataOpsReport.AllStamps(dataOpsState, elevationSource as MosaicSource);
			List<SurfaceResult> list5 = new List<SurfaceResult>();
			Dictionary<string, EdgeInterpolationInfo> dictionary = new Dictionary<string, EdgeInterpolationInfo>();
			List<SurfaceResult> list6 = TilePipeline.TryPartition(job2, elevationSource4, parts, progress2, value);
			using RedetailCoverage.Scope scope = ((job2.Tin.Redetails.Count > 0) ? RedetailCoverage.Enter() : null);
			int pi = 0;
			foreach (Aoi item6 in parts)
			{
				pi++;
				Progress progress3 = new Progress
				{
					Report = delegate(string st, double f)
					{
						progress2?.Report?.Invoke($"{st} ({pi}/{parts.Count})", 0.1 + 0.5 * (((double)(pi - 1) + f) / (double)parts.Count));
					},
					Token = (progress2?.Token ?? default(CancellationToken))
				};
				SurfaceResult surfaceResult = list6?[pi - 1];
				if ((object)surfaceResult == null)
				{
					SurfaceResult surfaceResult2;
					switch (job2.Surface.Mode)
					{
					case SurfaceMode.ExactGrid:
						surfaceResult2 = ExactOrChunked(elevationSource4, item6, job2, progress3, surfaceOptions);
						break;
					case SurfaceMode.AdaptiveTin:
						surfaceResult2 = ((!(job2.Surface.MaxError <= 0.0) || job2.Tin.ErrorMode != 0) ? BuildAdaptive(elevationSource4, item6, job2, progress3, res, surfaceOptions) : ExactOrChunked(elevationSource4, item6, job2, progress3, surfaceOptions));
						break;
					case SurfaceMode.NurbsPatches:
						surfaceResult2 = ExactGrid.Build(elevationSource4, item6, surfaceOptions, progress3);
						break;
					case SurfaceMode.PointCloudTin:
						if (pointTinModel != null)
						{
							surfaceResult2 = pointTinModel.Clip(item6, new BuildLog());
							break;
						}
						goto default;
					default:
						throw new NotSupportedException($"Surface mode {job2.Surface.Mode} is not implemented in this build (the manual lists the surface modes that are).");
					}
					surfaceResult = surfaceResult2;
				}
				SurfaceResult surfaceResult3 = surfaceResult;
				foreach (string line2 in surfaceResult3.Log.Lines)
				{
					res.Log.Add("surface", line2);
				}
				if (dataOpsState != null && (dataOpsState.FilledNode != null || dataOpsState.WaterNode != null))
				{
					bool[] aoiMask = item6.NodeMask(elevationSource.Info, surfaceResult3.Window);
					if (dataOpsState.NewFill)
					{
						surfaceResult3 = surfaceResult3 with
						{
							FilledMask = DataOpsState.Crop(dataOpsState.Window, dataOpsState.FilledNode, surfaceResult3.Window, aoiMask)
						};
					}
				}
				if (scope != null)
				{
					surfaceResult3 = RedetailStage.Apply(job2, elevationSource4, surfaceResult3, item6.Name, res.Log, res.Messages, progress3, scope.Coverage);
				}
				GridWindow gridWindow = item6.NodeWindow(elevationSource.Info);
				if (pointTinModel == null && surfaceResult3.Window != gridWindow)
				{
					res.Messages.Add(new Msg("W310", Severity.Warn, $"The area extends beyond the data and was clipped to the nodes that exist ({surfaceResult3.Window.Cols} x {surfaceResult3.Window.Rows} instead of {gridWindow.Cols} x {gridWindow.Rows}).", item6.Name, "Move the area or add the missing tiles."));
				}
				if (!job2.SnapToNodes)
				{
					if (item6.Shape != 0 || pointTinModel != null)
					{
						res.Messages.Add(PolicyMessages.W383((pointTinModel != null) ? "point-cloud" : item6.Shape.ToString().ToLowerInvariant()));
					}
					else
					{
						(SurfaceResult Top, EdgeInterpolationInfo? Info) tuple2 = EdgeInterpolation.Apply(surfaceResult3, elevationSource4, item6);
						SurfaceResult item4 = tuple2.Top;
						EdgeInterpolationInfo item5 = tuple2.Info;
						surfaceResult3 = item4;
						if (item5 != null)
						{
							dictionary[item6.Name] = item5;
							res.Log.Add("aoi", item5.Describe());
						}
					}
				}
				list5.Add(surfaceResult3);
			}
			scope?.Finish(job2);
			if (dictionary.Count > 0)
			{
				list4.Add("EDGE-INTERP");
			}
			double num2 = list5.Min(delegate(SurfaceResult tp)
			{
				double num14 = double.MaxValue;
				for (int num15 = 2; num15 < tp.Vertices.Length; num15 += 3)
				{
					num14 = Math.Min(num14, tp.Vertices[num15]);
				}
				return num14;
			});
			SolidOptions solidOptions = ((job2.Solid.Enabled && !job2.Solid.BaseElevation.HasValue && job2.Solid.Base != BaseType.Shell) ? new SolidOptions
			{
				Enabled = true,
				Base = job2.Solid.Base,
				BaseElevation = job2.Solid.ResolveBase(num2),
				ShellThickness = job2.Solid.ShellThickness,
				PlinthWidth = job2.Solid.PlinthWidth,
				PlinthHeight = job2.Solid.PlinthHeight,
				CleanWalls = job2.Solid.CleanWalls,
				Extras = job2.Solid.Extras
			} : job2.Solid);
			ShellField shellField = null;
			if (job2.Solid.Enabled && job2.Solid.Base == BaseType.Shell)
			{
				double num3 = ((job2.PrintScale >= 1.0 && Compat.IsFinite(job2.PrintScale)) ? job2.PrintScale : 1.0);
				double num4 = job2.Solid.ResolveShell(num3);
				if (job2.Solid.ShellThicknessPrintedMm > 0.0)
				{
					if (!(num4 >= 0.1) || !(num4 <= 500.0))
					{
						throw new TerraException(ShellMessages.E231(job2.Solid.ShellThicknessPrintedMm, num3, num4));
					}
					res.Log.Add("solid", $"shell thickness: {job2.Solid.ShellThicknessPrintedMm.ToString("R", CultureInfo.InvariantCulture)} mm printed at 1:{num3.ToString("R", CultureInfo.InvariantCulture)} = {num4.ToString("R", CultureInfo.InvariantCulture)} m of terrain");
				}
				solidOptions = job2.Solid.ForShellBuild(num4, res.Transform.Exaggeration);
				if (solidOptions.ShellOffset == ShellOffset.Normal)
				{
					shellField = ShellField.Build(list5, solidOptions.ShellThickness, res.Transform.Exaggeration);
					res.Log.Add("solid", shellField.Describe());
					if (shellField.Iterations > 0)
					{
						res.Messages.Add(ShellMessages.W391(shellField.Iterations, shellField.MaxAngleDegrees));
					}
				}
			}
			if (job2.Solid.Enabled && job2.Solid.Base != BaseType.Shell)
			{
				res.BaseSuggestion = BaseSuggestion.Line(num2, solidOptions.ResolveBase(num2));
				res.Log.Add("solid", res.BaseSuggestion);
			}
			List<KeySpec>[] plans = TilePipeline.PlanKeys(job2, solidOptions, list5, elevationSource.Info.Step, num2, value);
			List<GeoImage> list7 = null;
			List<CameraPhoto> list8 = null;
			double zmin = double.MaxValue;
			double zmax = double.MinValue;
			foreach (SurfaceResult item7 in list5)
			{
				for (int j = 2; j < item7.Vertices.Length; j += 3)
				{
					zmin = Math.Min(zmin, item7.Vertices[j]);
					zmax = Math.Max(zmax, item7.Vertices[j]);
				}
			}
			for (int k = 0; k < list5.Count; k++)
			{
				SurfaceResult surfaceResult4 = list5[k];
				Aoi aoi = parts[k];
				SolidResult solidResult = (job2.Solid.Enabled ? TilePipeline.BuildSolid(surfaceResult4, solidOptions, num2, plans, k, shellField) : null);
				if (solidResult != null)
				{
					solidResult = ExtrasRunner.AfterSolid(job2, res, solidResult, surfaceResult4, aoi, k, parts.Count, (parts.Count == 1) ? "Terrain" : $"Terrain_{k + 1}");
				}
				if (solidResult != null)
				{
					foreach (string line3 in solidResult.Log.Lines)
					{
						res.Log.Add("solid", line3);
					}
				}
				double[] array = solidResult?.Vertices ?? surfaceResult4.Vertices;
				int[] array2 = solidResult?.Triangles ?? surfaceResult4.Triangles;
				double[] array3 = new double[array.Length];
				for (int l = 0; l < array.Length; l += 3)
				{
					var (num5, num6, num7) = res.Transform.Apply(array[l], array[l + 1], array[l + 2]);
					array3[l] = num5;
					array3[l + 1] = num6;
					array3[l + 2] = num7;
				}
				double num8 = 0.0;
				double num9 = 0.0;
				if (job2.Surface.MeshPrecision == MeshPrecision.Single)
				{
					for (int n = 0; n < array3.Length; n++)
					{
						array3[n] = PipelinePolicy.ToSingle(array3[n]);
					}
					(double, double, double, double) tuple4 = SinglePrecisionBounds(array3, array2, (solidResult != null) ? surfaceResult4.TriangleCount : (array2.Length / 3), res.Transform);
					num9 = tuple4.Item2;
					(num8, _, _, _) = tuple4;
					res.Log.Add("precision", System.FormattableString.Invariant($"mesh precision Single: coordinates rounded to binary32; largest coordinate {tuple4.Item3:F3} m, rounding {num9 / 2.0:E2} m, height tolerance recorded {num8:E2} m (steepest edge {tuple4.Item4:F3})"));
				}
				ColorMode result;
				ColorMode cm = (Enum.TryParse<ColorMode>(job2.ColorMode, ignoreCase: true, out result) ? result : ColorMode.HypsoHillshade);
				SurfaceResult bufTop = null;
				string partName = ((parts.Count == 1) ? job2.DataOps.PartName : $"{job2.DataOps.PartName}_{k + 1}");
				int[] array4 = ((!(job2.DataOps.BufferMeters > 0.0)) ? DerivedStage.TopColors(res, partName, surfaceResult4, cm, zmin, zmax) : Buffering.BufferedColors(elevationSource4, aoi, surfaceOptions, surfaceResult4, (SurfaceResult s2) => DerivedStage.TopColors(res, partName, s2, cm, zmin, zmax), job2.DataOps.BufferMeters, out bufTop));
				int[] array5 = new int[array.Length / 3];
				for (int num10 = 0; num10 < array5.Length; num10++)
				{
					array5[num10] = ((num10 < array4.Length) ? array4[num10] : (-5197648));
				}
				double[] array6 = null;
				string textureImage = null;
				double num11 = 0.0;
				TextureSet textureSet = null;
				PhotoReport photoReport = null;
				if (ImageryStage.HasPhotos(job2, res) && job2.Texture.Mode != 0)
				{
					if (list7 == null)
					{
						list7 = LoadPhotos(job2, res);
					}
					if (list8 == null)
					{
						list8 = LoadCameraPhotos(job2, res);
					}
					PhotoBake photoBake = PhotoTexture.Apply(array, surfaceResult4.VertexCount, array2, array5, list7, job2.Texture, job2.Style, list8);
					array5 = photoBake.Colors;
					array6 = photoBake.Uv;
					textureImage = photoBake.SingleImage;
					textureSet = photoBake.Atlas;
					photoReport = photoBake.Report;
					num11 = ((photoBake.TopVertices > 0) ? ((double)photoBake.CoveredVertices / (double)photoBake.TopVertices) : 0.0);
					foreach (string note in photoBake.Notes)
					{
						res.Log.Add("photo", note);
					}
					res.Log.Add("photo", System.FormattableString.Invariant($"{list7.Count + list8.Count} photo(s) draped, mode {job2.Texture.Mode}, covering {num11:P1} of the terrain vertices"));
					if (photoReport != null)
					{
						foreach (PhotoReportEntry e in photoReport.Photos)
						{
							e.Sha256 = ImageryStage.AllImages(job2, res).FirstOrDefault((JobImage ji) => ji.Path == e.Path)?.Sha256 ?? "";
						}
						foreach (string item8 in photoReport.ToLines())
						{
							res.Log.Add("photo", item8);
						}
					}
					if (num11 == 0.0)
					{
						throw new TerraException(new Msg("E211", Severity.Block, "The photo(s) do not overlap the area.", string.Join(", ", list7.Select((GeoImage p) => System.FormattableString.Invariant($"{Path.GetFileName(p.Path)} {p.XMin:F0},{p.YMin:F0} to {p.XMax:F0},{p.YMax:F0}"))), "Check the photo's position (world file, CRS, bounds or control points) against the area."));
					}
					if (num11 < 0.999)
					{
						res.Messages.Add(new Msg("W311", Severity.Warn, System.FormattableString.Invariant($"The photo(s) cover {num11:P1} of the terrain; the rest keeps the elevation colours."), parts[k].Name, "Add a photo that covers the whole area."));
					}
					foreach (Msg item9 in PhotoMessages.Check(photoReport, list7, list8))
					{
						res.Messages.Add(item9);
					}
				}
				if (textureSet == null && array6 == null && job2.Style.BakeTexture)
				{
					StyleBake styleBake = StyleTextureBake.Bake(array, surfaceResult4.VertexCount, array2, array5, job2.Style, cm, DerivedStage.RampFor(job2.Style, zmin, zmax), zmin, job2.Texture);
					textureSet = styleBake.Atlas;
					array6 = styleBake.Uv;
					foreach (string note2 in styleBake.Notes)
					{
						res.Log.Add("texture", note2);
					}
				}
				MeshQualityReport meshQuality = null;
				int num12 = surfaceResult4.TriangleCount;
				if (job2.DataOps.Mesh.Any)
				{
					MeshQualityResult q = MeshQuality.Run(array3, array2, job2.DataOps.Mesh);
					meshQuality = q.Report;
					res.Log.Add("mesh", q.Report.Describe());
					num12 = 0;
					for (int num13 = 0; num13 < surfaceResult4.TriangleCount; num13++)
					{
						if (q.TriangleMap[num13] >= 0)
						{
							num12++;
						}
					}
					array5 = Remap(array5, q.VertexMap, q.Vertices.Length / 3);
					if (array6 != null)
					{
						array6 = RemapUv(array6, q.VertexMap, q.Vertices.Length / 3);
					}
					surfaceResult4 = surfaceResult4 with
					{
						NodeToVertex = new NodeMap(surfaceResult4.NodeToVertex.Window, surfaceResult4.NodeToVertex.Index.Select((int i) => (i >= 0) ? q.VertexMap[i] : i).ToArray())
					};
					array3 = q.Vertices;
					array2 = q.Triangles;
				}
				PartDataOps partDataOps = new PartDataOps
				{
					NodeWindow = surfaceResult4.Window,
					MeshQuality = meshQuality,
					FilledLayer = (job2.Style.Masks.Layer ? job2.Style.Masks.FilledLayer : ""),
					FilledLayerOn = job2.Style.Masks.Layer,
					WaterLayer = job2.Style.Masks.WaterLayer
				};
				foreach (string item10 in list4)
				{
					partDataOps.Stamps.Add(item10);
				}
				bool[] aoiMask2 = aoi.NodeMask(elevationSource.Info, surfaceResult4.Window);
				partDataOps.FilledNode = ((surfaceResult4.FilledMask != null && surfaceResult4.FilledMask.Any((bool b) => b)) ? surfaceResult4.FilledMask : null);
				partDataOps.WaterNode = ((dataOpsState == null) ? null : DataOpsState.Crop(dataOpsState.Window, dataOpsState.WaterNode, surfaceResult4.Window, aoiMask2));
				partDataOps.FilledVertex = DataOpsReport.VertexMask(surfaceResult4, partDataOps.FilledNode, array3.Length / 3);
				partDataOps.FilledFace = (job2.Style.Masks.Layer ? DataOpsReport.FaceMask(partDataOps.FilledVertex, array2) : null);
				if (!job2.Style.Masks.Layer && partDataOps.FilledNodeCount > 0 && !res.Messages.Any((Msg m) => m.Code == "W390"))
				{
					res.Messages.Add(MaskMessages.W390(partDataOps.FilledNodeCount));
				}
				partDataOps.WaterVertex = DataOpsReport.VertexMask(surfaceResult4, partDataOps.WaterNode, array3.Length / 3);
				partDataOps.WaterFace = DataOpsReport.FaceMask(partDataOps.WaterVertex, array2);
				array5 = MaskColors.Apply(array5, partDataOps.FilledVertex, partDataOps.WaterVertex, job2.Style.Masks);
				res.Parts.Add(new ModelPart
				{
					Name = ((parts.Count == 1) ? job2.DataOps.PartName : $"{job2.DataOps.PartName}_{k + 1}") + lodSuffix,
					EffectiveError = (surfaceResult4.Tin?.EffectiveE ?? job2.Surface.MaxError),
					Vertices = array3,
					Triangles = array2,
					Colors = array5,
					TopTriangleCount = num12,
					PreviewColors = ColorVision.Preview(array5, job2.Style),
					IsSolid = (solidResult != null),
					Surface = surfaceResult4,
					PrecisionTolerance = num8,
					PrecisionSlack = num9,
					ObjectName = ObjectNames.For(((parts.Count == 1) ? job2.DataOps.PartName : $"{job2.DataOps.PartName}_{k + 1}") + lodSuffix, res.Transform.Exaggeration),
					EdgeInterpolation = (dictionary.TryGetValue(aoi.Name, out var value2) ? value2 : null),
					Solid = solidResult,
					Aoi = aoi,
					Uv = array6,
					TextureImage = textureImage,
					PhotoCoverage = num11,
					DataOps = partDataOps,
					Atlas = textureSet,
					PhotoReport = photoReport
				});
				if (job2.Style.ContourInterval > 0.0)
				{
					DerivedStage.AddContours(res, bufTop ?? DerivedStage.ContourSurface(res, elevationSource4, aoi, surfaceOptions, surfaceResult4, pointTinModel != null), (bufTop != null) ? aoi : null);
				}
			}
			DerivedStage.Run(res);
			UnderBuildingStage.Run(res, item2);
			progress2?.Step("verify", 0.75);
			if (job2.Verify.AfterBuild)
			{
				foreach (ModelPart part in res.Parts)
				{
					VerifyContext verifyContext;
					if (pointTinModel != null)
					{
						string name = LayerScheme.Name(part.Name, part.Surface.ModeLabel, job2.Surface.MaxError, res.Transform.Exaggeration, null);
						verifyContext = new VerifyContext
						{
							Attribution = job2.Verify.EffectiveAttribution() ?? "",
							Mode = part.Surface.ModeLabel,
							Tolerance = job2.Verify.Tolerance + part.PrecisionTolerance,
							PrecisionTolerance = part.PrecisionTolerance,
							Slack = part.PrecisionSlack,
							MaxError = job2.Surface.MaxError,
							ExaggerationStamped = (ExaggerationStamp.Matches(name, res.Transform.Exaggeration) && ExaggerationStamp.Matches(part.ObjectName, res.Transform.Exaggeration)),
							PreviousHash = PreviousFor(previousHash, part.Name, res.Parts.Count),
							ProductIsGround = PointCloudStage.IsGroundOnly(job2.Points.Classes),
							Product = "classes " + string.Join(",", job2.Points.Classes.OrderBy((int x) => x)),
							ExpectGenusZero = (part.Solid != null && part.Solid.BaseKind == "FLAT"),
							TerrainTriangleCount = (part.IsSolid ? new int?(part.TopTriangleCount) : null),
							Base = SolidSpecFor(job2, part)
						};
						part.Verification = PointVerifier.Verify(pointTinModel, part.Aoi, part.Vertices, part.Triangles, res.Transform, verifyContext, part.IsSolid);
					}
					else
					{
						verifyContext = ContextFor(res, part, job2, item, PreviousFor(previousHash, part.Name, res.Parts.Count));
						part.Verification = DataOpsReport.WithMaskNotes(DataOpsReport.Annotate(Verifier.Verify(res.Source, part.Aoi, part.Vertices, part.Triangles, res.Transform, verifyContext, part.IsSolid), dataOpsState, elevationSource as MosaicSource), part.DataOps, dataOpsState, job2.Style);
					}
					foreach (Guarantee item11 in part.Verification.Guarantees.Where((Guarantee g) => g.Failed))
					{
						Msg msg2 = ((item11.Id == "AC-5" || item11.Id == "AC-1") ? Messages.E402(part.Verification.Nodes.MaxAbs, verifyContext.Tolerance, item11.Detail) : ((item11.Id == "AC-10") ? PolicyMessages.E302(item11.Detail) : Messages.E301(item11.Id + ": " + item11.Detail)));
						res.Messages.Add(msg2);
						res.Log.Error("verify", msg2.ToString());
					}
					if (part.Verification.Verified)
					{
						res.Messages.Add(PassMessage(part));
					}
					part.LayerName = DataOpsReport.LayerName(LayerScheme.Name(part.Name, part.Surface.ModeLabel, part.EffectiveError, res.Transform.Exaggeration, part.Verification.Verified), list4);
				}
			}
			else
			{
				foreach (ModelPart part2 in res.Parts)
				{
					part2.LayerName = DataOpsReport.LayerName(LayerScheme.Name(part2.Name, part2.Surface.ModeLabel, part2.EffectiveError, res.Transform.Exaggeration, null), list4);
				}
			}
			if (list4.Contains("SEAMBLEND") && !list4.Contains("SMOOTHED"))
			{
				res.Messages.Add(Messages.W308());
			}
			ExtrasRunner.Finish(res, elevationSource, item);
			progress2?.Step("done", 1.0);
			res.Handles.AddRange(item2);
			flag = true;
			return res;
		}
		finally
		{
			if (!flag)
			{
				foreach (IDisposable item12 in item2)
				{
					item12.Dispose();
				}
			}
		}
	}

	internal static Msg PassMessage(ModelPart part)
	{
		List<Guarantee> list = part.Verification.Guarantees.Where((Guarantee g) => g.Status != "PASS").ToList();
		if (list.Count != 0)
		{
			return new Msg("I502", Severity.Info, $"Verification passed; {10 - list.Count} of 10 guarantees were checked as PASS and {list.Count} are not applicable or informational ({string.Join(", ", list.Select((Guarantee g) => g.Id + " " + g.Status))}).", part.Name, "Report saved next to the model.");
		}
		return Messages.I501();
	}

	private static int[] Remap(int[] a, int[] map, int n)
	{
		int[] array = new int[n];
		bool[] array2 = new bool[n];
		for (int i = 0; i < a.Length && i < map.Length; i++)
		{
			if (!array2[map[i]])
			{
				array[map[i]] = a[i];
				array2[map[i]] = true;
			}
		}
		return array;
	}

	private static double[] RemapUv(double[] uv, int[] map, int n)
	{
		double[] array = new double[2 * n];
		bool[] array2 = new bool[n];
		for (int i = 0; i < map.Length && 2 * i + 1 < uv.Length; i++)
		{
			if (!array2[map[i]])
			{
				array[2 * map[i]] = uv[2 * i];
				array[2 * map[i] + 1] = uv[2 * i + 1];
				array2[map[i]] = true;
			}
		}
		return array;
	}

	public static (double Tolerance, double Slack, double MaxCoordinate, double Slope) SinglePrecisionBounds(double[] modelVertices, int[] triangles, int terrainTriangles, ModelTransform xf)
	{
		double num = 0.0;
		foreach (double value in modelVertices)
		{
			num = Math.Max(num, Math.Abs(value));
		}
		double num2 = MaxSlope(modelVertices, triangles, terrainTriangles);
		double num3 = PipelinePolicy.SingleRoundingBound(num) * 2.0;
		return (Tolerance: (num3 * (1.0 + num2) + PipelinePolicy.SingleRoundingBound(num)) / Verifier.HeightFactor(xf), Slack: num3, MaxCoordinate: num, Slope: num2);
	}

	private static double MaxSlope(double[] v, int[] t, int triangles)
	{
		double num = 0.0;
		for (int i = 0; i < Math.Min(t.Length, 3L * (long)triangles); i += 3)
		{
			for (int j = 0; j < 3; j++)
			{
				int num2 = t[i + j];
				int num3 = t[i + (j + 1) % 3];
				double num4 = v[3 * num3] - v[3 * num2];
				double num5 = v[3 * num3 + 1] - v[3 * num2 + 1];
				double num6 = Math.Sqrt(num4 * num4 + num5 * num5);
				if (num6 > 1E-09)
				{
					num = Math.Max(num, Math.Abs(v[3 * num3 + 2] - v[3 * num2 + 2]) / num6);
				}
			}
		}
		return num;
	}

	private static IReadOnlyList<string>? PrecisionAndEdgeNotes(Job job, ModelPart part, IReadOnlyList<string>? notes)
	{
		List<string> list = notes?.ToList() ?? new List<string>();
		if (part.PrecisionTolerance > 0.0)
		{
			list.Add(System.FormattableString.Invariant($"MESH PRECISION SINGLE: every coordinate is rounded to IEEE binary32; the recorded rounding is {part.PrecisionSlack / 2.0:E2} m and the height tolerance of this verification is {part.PrecisionTolerance:E2} m instead of the exact-mode tolerance."));
		}
		if (part.EdgeInterpolation != null)
		{
			list.Add(part.EdgeInterpolation.Describe());
		}
		if (list.Count != 0)
		{
			return list;
		}
		return null;
	}

	private static string? PreviousFor(string? previous, string partName, int parts)
	{
		if (string.IsNullOrEmpty(previous))
		{
			return null;
		}
		if (!previous.Contains('='))
		{
			if (parts != 1)
			{
				return null;
			}
			return previous;
		}
		string[] array = previous.Split(';', StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < array.Length; i++)
		{
			string[] array2 = array[i].Split('=', 2);
			if (array2.Length == 2 && array2[0] == partName)
			{
				return array2[1];
			}
		}
		return null;
	}

	public static List<GeoImage> LoadPhotos(Job job, PipelineResult res)
	{
		Aoi aoi = job.Aoi;
		(double, double, double, double)? tuple = ((aoi == null) ? null : new(double, double, double, double)?((aoi.XMin, aoi.YMin, aoi.XMax, aoi.YMax)));
		List<GeoImage> list = new List<GeoImage>();
		foreach (JobImage item in ImageryStage.AllImages(job, res))
		{
			if (string.Equals(item.Role, "Camera", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			EnsureFile(item);
			double[] bounds = item.Bounds;
			(double, double, double, double)? bounds2 = ((bounds != null && bounds.Length == 4) ? new(double, double, double, double)?((bounds[0], bounds[1], bounds[2], bounds[3])) : null);
			List<GcpSpec> gcps = item.Gcps;
			int[] noDataColor = item.NoDataColor;
			ImageLoadOptions obj = new ImageLoadOptions
			{
				Bounds = bounds2,
				FitTo = (item.FitToArea ? tuple : null),
				Crs = item.Crs,
				ModelCrs = DerivedStage.ModelCrsOf(res),
				Area = ((aoi == null) ? null : new(double, double, double, double)?((aoi.XMin, aoi.YMin, aoi.XMax, aoi.YMax))),
				Gcps = ((gcps != null && gcps.Count > 0) ? item.Gcps.Select((GcpSpec g) => new Gcp(g.Col, g.Row, g.X, g.Y)).ToList() : null),
				GcpModel = (Enum.TryParse<GcpModel>(item.GcpModel, ignoreCase: true, out var result) ? result : GcpModel.Auto),
				NoDataColor = ((noDataColor != null && noDataColor.Length == 3) ? new(byte, byte, byte)?(((byte)noDataColor[0], (byte)noDataColor[1], (byte)noDataColor[2])) : null),
				NoDataTolerance = item.NoDataTolerance
			};
			ImageLoadOptions o = obj;
			GeoImage geoImage = ImageLoader.Load(item.Path, o);
			string text = CheckHash(item);
			res.Log.Add("photo", System.FormattableString.Invariant($"{Path.GetFileName(item.Path)} {geoImage.Format} {geoImage.SourceWidth}x{geoImage.SourceHeight}, placement from {geoImage.Georeference}, CRS {geoImage.CrsId}, covers {geoImage.XMin:F1},{geoImage.YMin:F1} to {geoImage.XMax:F1},{geoImage.YMax:F1}; sha256 {text.Substring(0, 12)}"));
			foreach (string note in geoImage.Notes)
			{
				res.Log.Add("photo", Path.GetFileName(item.Path) + ": " + note);
			}
			if (geoImage.CrsId != "EPSG:2154" && geoImage.CrsId.Length > 0)
			{
				res.Log.Add("photo", "WGS84, ETRS89 and RGF93 are treated as the same datum (they differ by about a metre or less).");
			}
			list.Add(geoImage);
		}
		return list;
	}

	public static List<CameraPhoto> LoadCameraPhotos(Job job, PipelineResult res)
	{
		List<CameraPhoto> list = new List<CameraPhoto>();
		Aoi aoi = job.Aoi;
		double[] origin = ((aoi == null) ? new double[3] : new double[3]
		{
			(aoi.XMin + aoi.XMax) / 2.0,
			(aoi.YMin + aoi.YMax) / 2.0,
			0.0
		});
		foreach (JobImage image in job.Images)
		{
			if (string.Equals(image.Role, "Camera", StringComparison.OrdinalIgnoreCase))
			{
				EnsureFile(image);
				CameraPhoto cameraPhoto = CameraPhoto.Load(image, origin);
				string text = CheckHash(image);
				BuildLog log = res.Log;
				string obj = $"{cameraPhoto.Name} camera photo {cameraPhoto.Format} {cameraPhoto.Width}x{cameraPhoto.Height}, camera from {cameraPhoto.Camera.Source}";
				double? rmsPixels = cameraPhoto.Camera.RmsPixels;
				object obj2;
				if (rmsPixels.HasValue)
				{
					double valueOrDefault = rmsPixels.GetValueOrDefault();
					obj2 = System.FormattableString.Invariant($", reprojection RMS {valueOrDefault:0.###} px over {cameraPhoto.Camera.ControlPoints} control points");
				}
				else
				{
					obj2 = "";
				}
				log.Add("photo", obj + (string?)obj2 + "; sha256 " + text.Substring(0, 12));
				list.Add(cameraPhoto);
			}
		}
		return list;
	}

	private static void EnsureFile(JobImage ji)
	{
		if (!File.Exists(ji.Path) && ji.Origin.Length > 0 && Ingest.IsZip(ji.Origin))
		{
			Ingest.ExtractZip(ji.Origin, Ingest.DefaultCache, new IngestResult());
		}
	}

	private static string CheckHash(JobImage ji)
	{
		string text = Hashing.Sha256File(ji.Path);
		if (ji.Sha256.Length == 0)
		{
			ji.Sha256 = text;
		}
		else if (!string.Equals(ji.Sha256, text, StringComparison.OrdinalIgnoreCase))
		{
			throw new TerraException(new Msg("E103", Severity.Block, "A photo changed since the job was saved.", Path.GetFileName(ji.Path), "Check the file; update the job's hash only if you intend to use the new photo."));
		}
		return text;
	}

	private static VerifyContext ContextFor(PipelineResult res, ModelPart part, Job job, AuditReport audit, string? prev)
	{
		GridInfo info = res.Source.Info;
		GridWindow gridWindow = part.Aoi.NodeWindow(info).Intersect(info.Full);
		float[] array = new float[gridWindow.Count];
		res.Source.Read(gridWindow, array);
		bool[] array2 = part.Aoi.NodeMask(info, gridWindow);
		long num = 0L;
		for (int j = 0; j < array.Length; j++)
		{
			if ((array2 == null || array2[j]) && (array[j] == info.NoData || float.IsNaN(array[j])))
			{
				num++;
			}
		}
		long nodataFilled = part.Surface.FilledMask?.Count((bool b) => b) ?? 0;
		HashSet<(int, int)> hashSet = null;
		bool[] filledMask = part.Surface.FilledMask;
		if (filledMask != null)
		{
			hashSet = new HashSet<(int, int)>();
			GridWindow window = part.Surface.Window;
			for (int k = 0; k < filledMask.Length; k++)
			{
				if (filledMask[k])
				{
					hashSet.Add((window.Col0 + k % window.Cols, window.Row0 + k / window.Cols));
				}
			}
		}
		string name = LayerScheme.Name(part.Name, part.Surface.ModeLabel, part.EffectiveError, res.Transform.Exaggeration, null);
		_ = part.Surface.ModeLabel == "EXACT";
		bool flag = !audit.Items.Any((AuditItem i) => i.Id == "A-06b" && i.Status == "WARN");
		bool flag2 = part.Solid != null;
		if (flag2)
		{
			bool flag3;
			switch (part.Solid.BaseKind)
			{
			case "FLAT":
			case "PLINTH":
			case "STEPPED":
				flag3 = true;
				break;
			default:
				flag3 = false;
				break;
			}
			flag2 = flag3;
		}
		IReadOnlyList<DiagonalRuleRow> ruleTable = res.RuleTable;
		return new VerifyContext
		{
			Attribution = job.Verify.EffectiveAttribution() ?? "",
			Mode = part.Surface.ModeLabel,
			Tolerance = job.Verify.Tolerance + part.PrecisionTolerance,
			PrecisionTolerance = part.PrecisionTolerance,
			Slack = part.PrecisionSlack,
			ExtraTopArea = part.EdgeInterpolation?.Area ?? 0.0,
			SnapToNodes = job.SnapToNodes,
			MaxError = part.EffectiveError,
			PlacementDeviation = audit.PlacementDeviation,
			SeamsExact = audit.SeamsExact,
			SeamRatioOk = audit.SeamRatioOk,
			SeamDetail = audit.SeamDetail,
			NodataNodes = num,
			NodataFilled = nodataFilled,
			FilledNodes = hashSet,
			ExaggerationStamped = ExaggerationStamp.Matches(name, res.Transform.Exaggeration) && ExaggerationStamp.Matches(part.ObjectName, res.Transform.Exaggeration),
			PreviousHash = prev,
			ProductIsGround = flag,
			Product = (flag ? "MNT" : "not MNT"),
			TerrainTriangleCount = (part.IsSolid ? new int?(part.TopTriangleCount) : null),
			ExpectGenusZero = flag2 && part.Surface.NodeToVertex.Window.Count > 0 && job.Aoi.Shape != AoiShape.Polygon,
			Tolerances = part.Surface.Tin?.Tolerance,
			BreakPaths = part.Surface.Tin?.Paths,
			BreakWindow = part.Surface.Window,
			ExtraNotes = PrecisionAndEdgeNotes(job, part, ExtraNotesFor(res, part)),
			ExtraTables = ((ruleTable == null || ruleTable.Count <= 0) ? null : new ReportTable[1] { DiagonalRuleTable.ToReportTable(ruleTable, job.Surface.Diagonal) }),
			Base = SolidSpecFor(job, part),
		};
	}

	public static SolidSpec? SolidSpecFor(Job job, ModelPart part)
	{
		SolidResult solid = part.Solid;
		if ((object)solid == null)
		{
			return null;
		}
		SolidOptions solid2 = job.Solid;
		return new SolidSpec(solid.BaseKind, (solid.BaseKind == "SHELL") ? double.NaN : solid.BaseElevation, (solid.IsShell && solid.ShellThickness > 0.0) ? solid.ShellThickness : solid2.ShellThickness, solid2.PlinthWidth, solid2.PlinthHeight, solid2.Extras.LayerThickness, solid2.Extras.StepMinThickness, 0.0, solid2.Extras.Keys.Mode != 0 || (solid2.Extras.Labels.Enabled && solid2.Extras.Labels.Engrave), solid.IsShell && solid.ShellNormal, solid.ShellSmoothing);
	}

	public static List<Aoi> SplitAois(Aoi aoi, GridInfo g, int cols, int rows)
	{
		if (cols <= 1 && rows <= 1)
		{
			return new List<Aoi> { aoi };
		}
		if (aoi.Shape != 0)
		{
			throw new NotSupportedException("Splitting needs a rectangular area.");
		}
		GridWindow gridWindow = aoi.NodeWindow(g).Intersect(g.Full);
		List<Aoi> list = new List<Aoi>();
		for (int i = 0; i < rows; i++)
		{
			for (int j = 0; j < cols; j++)
			{
				int col = gridWindow.Col0 + (int)((long)(gridWindow.Cols - 1) * (long)j / cols);
				int col2 = gridWindow.Col0 + (int)((long)(gridWindow.Cols - 1) * (long)(j + 1) / cols);
				int row = gridWindow.Row0 + (int)((long)(gridWindow.Rows - 1) * (long)i / rows);
				int row2 = gridWindow.Row0 + (int)((long)(gridWindow.Rows - 1) * (long)(i + 1) / rows);
				list.Add(Aoi.Rect(g.X(col), g.Y(row2), g.X(col2), g.Y(row), $"{aoi.Name}_{i + 1}_{j + 1}"));
			}
		}
		return list;
	}

	public static PipelineResult Run(Job job, Progress? progress = null, AuditOptions? ao = null, string? previousHash = null)
	{
		JobValidator.Check(job);
		using (Par.Scope(job.Limits.MaxDegreeOfParallelism))
		{
			using (Cancel.Scope(progress?.Token ?? default(CancellationToken), Budgets.MakeGuard(job.Limits)))
			{
				if (job.Tin.Lod.Enabled)
				{
					return RunLod(job, progress, ao);
				}
				PipelineResult pipelineResult = RunCore(job, progress, ao, previousHash);
				try
				{
					RebuildCheckStage.Apply(job, pipelineResult, previousHash, ao);
				}
				catch
				{
					pipelineResult.Dispose();
					throw;
				}
				return pipelineResult;
			}
		}
	}

	internal static PipelineResult RunForRebuildCheck(Job job, AuditOptions? ao, (IElevationSource source, AuditReport audit)? prepared)
	{
		if (prepared.HasValue)
		{
			(IElevationSource, AuditReport) valueOrDefault = prepared.GetValueOrDefault();
			if (valueOrDefault.Item1 != null)
			{
				return RunCore(job, null, ao, null, (valueOrDefault.Item1, valueOrDefault.Item2, new List<IDisposable>()));
			}
		}
		return RunCore(job, null, ao, null);
	}

	public static PipelineResult RunPrepared(Job job, (IElevationSource source, AuditReport audit, List<IDisposable> handles) prepared, Progress? progress = null)
	{
		JobValidator.Check(job);
		using (Par.Scope(job.Limits.MaxDegreeOfParallelism))
		{
			using (Cancel.Scope(progress?.Token ?? default(CancellationToken), Budgets.MakeGuard(job.Limits)))
			{
				// the caller owns the handles of its preparation; only the record of what was converted travels with the run, so that this job's own coordinates are converted too
				(IElevationSource, AuditReport, List<IDisposable>) value = (prepared.source, prepared.audit, new List<IDisposable>(prepared.handles.OfType<UnitConversion>()));
				return RunCore(job, progress, null, null, value);
			}
		}
	}

	private static PipelineResult RunLod(Job job, Progress? progress, AuditOptions? ao)
	{
		Progress progress2 = progress;
		LodOptions lod = job.Tin.Lod;
		if (lod.Levels.Count < 1)
		{
			throw new TerraException(TinMessages.E187("the set has no levels"));
		}
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		HashSet<string> hashSet2 = new HashSet<string>();
		List<(string name, Job job)> jobs = new List<(string, Job)>();
		double num = ((job.Surface.MaxError > 0.0) ? job.Surface.MaxError : 0.02);
		foreach (LodLevel level in lod.Levels)
		{
			if (string.IsNullOrWhiteSpace(level.Name) || !hashSet.Add(level.Name))
			{
				throw new TerraException(TinMessages.E187("level names must be unique and not empty ('" + level.Name + "')"));
			}
			Job job2 = Job.FromJson(job.ToJson());
			job2.Tin.Lod = new LodOptions
			{
				Enabled = false
			};
			job2.Surface.Mode = SurfaceMode.AdaptiveTin;
			long? targetFaces = level.TargetFaces;
			string text;
			if (targetFaces.HasValue)
			{
				long valueOrDefault = targetFaces.GetValueOrDefault();
				if (valueOrDefault > 0)
				{
					job2.Tin.ErrorMode = TinErrorMode.TargetFaces;
					job2.Tin.TargetFaces = valueOrDefault;
					text = "F" + valueOrDefault;
					goto IL_02e2;
				}
			}
			double? maxError = level.MaxError;
			if (maxError.HasValue)
			{
				double valueOrDefault2 = maxError.GetValueOrDefault();
				if (valueOrDefault2 > 0.0)
				{
					job2.Tin.ErrorMode = TinErrorMode.Absolute;
					job2.Surface.MaxError = valueOrDefault2;
					text = "E" + valueOrDefault2.ToString("R", CultureInfo.InvariantCulture);
					goto IL_02e2;
				}
			}
			maxError = level.ErrorFactor;
			if (maxError.HasValue)
			{
				double valueOrDefault3 = maxError.GetValueOrDefault();
				if (valueOrDefault3 > 0.0)
				{
					if (job.Tin.ErrorMode == TinErrorMode.PercentOfRelief)
					{
						job2.Tin.PercentOfRelief = job.Tin.PercentOfRelief * valueOrDefault3;
						text = "P" + job2.Tin.PercentOfRelief.ToString("R", CultureInfo.InvariantCulture);
					}
					else
					{
						if (job.Tin.ErrorMode == TinErrorMode.TargetFaces)
						{
							throw new TerraException(TinMessages.E187("level '" + level.Name + "': with a face target give each level its own TargetFaces"));
						}
						job2.Surface.MaxError = num * valueOrDefault3;
						job2.Tin.ErrorMode = TinErrorMode.Absolute;
						text = "E" + job2.Surface.MaxError.ToString("R", CultureInfo.InvariantCulture);
					}
					goto IL_02e2;
				}
			}
			throw new TerraException(TinMessages.E187("level '" + level.Name + "' has no error bound, error factor or face target"));
			IL_02e2:
			if (!hashSet2.Add(text))
			{
				throw new TerraException(TinMessages.E187($"level '{level.Name}' repeats another level's setting ({text})"));
			}
			jobs.Add((level.Name, job2));
		}
		PipelineResult pipelineResult = null;
		try
		{
			for (int i = 0; i < jobs.Count; i++)
			{
				(string, Job) tuple = jobs[i];
				string name = tuple.Item1;
				Job item = tuple.Item2;
				Progress progress3 = new Progress
				{
					Report = delegate(string st, double f)
					{
						progress2?.Report?.Invoke("LOD " + name + ": " + st, ((double)i + f) / (double)jobs.Count);
					},
					Token = (progress2?.Token ?? default(CancellationToken))
				};
				PipelineResult pipelineResult2 = ((pipelineResult == null) ? RunCore(item, progress3, ao, null, null, "_LOD_" + name) : RunCore(item, progress3, ao, null, (pipelineResult.Source, pipelineResult.Audit, new List<IDisposable>()), "_LOD_" + name));
				if (pipelineResult == null)
				{
					pipelineResult = pipelineResult2;
				}
				else
				{
					pipelineResult.Parts.AddRange(pipelineResult2.Parts);
					pipelineResult.Messages.AddRange(pipelineResult2.Messages);
					foreach (string line in pipelineResult2.Log.Lines)
					{
						pipelineResult.Log.Add("lod", line);
					}
				}
				foreach (ModelPart part in pipelineResult2.Parts)
				{
					part.Lod = name;
					pipelineResult.Lods.Add(new LodResult(name, part.LayerName, part, part.EffectiveError, part.Triangles.Length / 3, part.Verification?.Verified ?? false));
				}
			}
			return pipelineResult;
		}
		catch
		{
			pipelineResult?.Dispose();
			throw;
		}
	}

	private static bool UseChunks(Job job, IElevationSource source, Aoi aoi, bool adaptive, out int block)
	{
		ChunkOptions chunk = job.Limits.Chunk;
		block = chunk.BlockNodes;
		if (chunk.Mode == ChunkMode.Off)
		{
			return false;
		}
		if (chunk.Mode == ChunkMode.Fixed)
		{
			return true;
		}
		if (!adaptive && job.Surface.Nodata != 0)
		{
			return false;
		}
		GridWindow gridWindow = aoi.NodeWindow(source.Info).Intersect(source.Info.Full);
		long num = Budgets.MemoryBudgetBytes(job.Limits);
		double num2 = (adaptive ? Estimates.AdaptiveBytesPerNode : Estimates.ExactBytesPerNode);
		if ((double)gridWindow.Count * num2 < (double)num * 0.4)
		{
			return false;
		}
		block = ChunkedBuild.BlockNodesForBudget((long)((double)num * 0.2), adaptive);
		return true;
	}

	private static SurfaceResult ExactOrChunked(IElevationSource source, Aoi aoi, Job job, Progress sub, SurfaceOptions? so = null)
	{
		if (so == null)
		{
			so = job.Surface;
		}
		if (!UseChunks(job, source, aoi, adaptive: false, out var block))
		{
			return ExactGrid.Build(source, aoi, so, sub);
		}
		SurfaceResult surfaceResult = ChunkedBuild.Build(source, aoi, so, job.Tin, new ChunkOptions
		{
			Mode = ChunkMode.Fixed,
			BlockNodes = block
		}, sub);
		SensitivityReport sensitivityReport = SensitivityMath.Compute(source, aoi);
		return surfaceResult with
		{
			Sensitivity = sensitivityReport.ToSummary()
		};
	}

	private static SurfaceResult BuildAdaptive(IElevationSource source, Aoi aoi, Job job, Progress sub, PipelineResult res, SurfaceOptions? so = null)
	{
		Job job2 = job;
		IElevationSource source2 = source;
		Aoi aoi2 = aoi;
		SurfaceOptions so2 = so;
		Progress sub2 = sub;
		if (so2 == null)
		{
			so2 = job2.Surface;
		}
		try
		{
			return Once(job2.Tin);
		}
		catch (TerraException ex) when (ex.Msg.Code == "E140" && job2.Limits.AdaptEOnFaceBudget)
		{
			SurfaceResult surfaceResult = Once(new TinJobOptions
			{
				ErrorMode = TinErrorMode.TargetFaces,
				TargetFaces = job2.Surface.FaceBudget,
				TargetFaceTolerance = job2.Tin.TargetFaceTolerance,
				Zones = job2.Tin.Zones,
				BreakLines = job2.Tin.BreakLines
			});
			res.Messages.Add(TinMessages.W323(job2.Surface.MaxError, surfaceResult.Tin?.EffectiveE ?? 0.0, job2.Surface.FaceBudget));
			return surfaceResult;
		}
		SurfaceResult Once(TinJobOptions tin)
		{
			if (!UseChunks(job2, source2, aoi2, adaptive: true, out var block))
			{
				return TinBuilder.Build(source2, aoi2, so2, tin, sub2);
			}
			return ChunkedBuild.Build(source2, aoi2, so2, tin, new ChunkOptions
			{
				Mode = ChunkMode.Fixed,
				BlockNodes = block
			}, sub2);
		}
	}

	private static AuditReport RefineEstimate(AuditReport audit, Job job, IElevationSource? src)
	{
		if (src == null || job.Aoi == null || !audit.Items.Any((AuditItem i) => i.Id == "A-17" && i.Status != "INFO"))
		{
			return audit;
		}
		try
		{
			BuildEstimate buildEstimate = Estimates.Quick(src, job.Aoi, job.Surface, job.Tin, job.Solid.Enabled, null, job.Solid);
			bool flag = buildEstimate.TopFaces > job.Surface.FaceBudget;
			AuditItem item = new AuditItem("A-17", "Memory and face estimates", flag ? "WARN" : "PASS", buildEstimate.ToString(), flag ? Messages.W309((double)buildEstimate.TopFaces / 1000000.0, (double)job.Surface.FaceBudget / 1000000.0) : null);
			return new AuditReport(audit.Items.Select((AuditItem i) => (!(i.Id == "A-17")) ? i : item).ToList(), audit.Tiles, audit.PlacementDeviation, audit.SeamsExact, audit.SeamRatioOk, audit.SeamDetail);
		}
		catch (Exception ex) when (!(ex is OperationCanceledException) && !(ex is TerraException))
		{
			return audit;
		}
	}

	private static void PreflightBudgets(Job job, IElevationSource source, PipelineResult res)
	{
		bool flag = job.Surface.Mode == SurfaceMode.AdaptiveTin && (job.Surface.MaxError > 0.0 || job.Tin.ErrorMode != TinErrorMode.Absolute);
		BuildEstimate buildEstimate = null;
		try
		{
			buildEstimate = Estimates.Quick(source, job.Aoi, job.Surface, job.Tin, job.Solid.Enabled, null, job.Solid);
			if (UseChunks(job, source, job.Aoi, flag, out var block))
			{
				GridWindow gridWindow = job.Aoi.NodeWindow(source.Info).Intersect(source.Info.Full);
				double num = (flag ? Estimates.AdaptiveBytesPerNode : Estimates.ExactBytesPerNode);
				long num2 = Math.Min(gridWindow.Count, (long)block * (long)block * 2);
				buildEstimate = buildEstimate with
				{
					PeakMemoryBytes = buildEstimate.PeakMemoryBytes - (long)(num * (double)(gridWindow.Count - num2))
				};
			}
		}
		catch (TerraException ex) when (((Func<bool>)delegate
		{
			// Could not convert BlockContainer to single expression
			string code = ex.Msg.Code;
			return (!(code == "E183") && !(code == "E184")) || 1 == 0;
		}).Invoke())
		{
		}
		catch (Exception ex2) when (!(ex2 is OperationCanceledException) && !(ex2 is TerraException))
		{
			res.Log.Add("estimate", "not available: " + ex2.Message);
		}
		if (buildEstimate != null)
		{
			res.Estimate = buildEstimate;
			res.Log.Add("estimate", buildEstimate.ToString());
			foreach (Msg item in Budgets.Check(buildEstimate, job.Surface, job.Limits, flag))
			{
				if (item.Severity == Severity.Block)
				{
					throw new TerraException(item);
				}
				res.Messages.Add(item);
			}
		}
		try
		{
			SensitivityReport sensitivityReport2 = (res.Sensitivity = SensitivityMath.Compute(source, job.Aoi));
			res.Log.Add("sensitivity", sensitivityReport2.ToString());
			res.RuleTable = DiagonalRuleTable.Compute(source, job.Aoi, job.Surface.Diagonal);
			foreach (DiagonalRuleRow item2 in res.RuleTable)
			{
				res.Log.Debug("sensitivity", System.FormattableString.Invariant($"rule {item2.Rule}: volume {item2.Volume.ToString("F3", CultureInfo.InvariantCulture)} m3, area {item2.Area.ToString("F3", CultureInfo.InvariantCulture)} m2, {item2.CellsDifferent:N0} cells differ from {job.Surface.Diagonal}, max dz {item2.MaxDz.ToString("F4", CultureInfo.InvariantCulture)} m"));
			}
		}
		catch (TerraException ex3) when (((Func<bool>)delegate
		{
			// Could not convert BlockContainer to single expression
			string code2 = ex3.Msg.Code;
			return (!(code2 == "E183") && !(code2 == "E184")) || 1 == 0;
		}).Invoke())
		{
		}
		catch (Exception ex4) when (!(ex4 is OperationCanceledException) && !(ex4 is TerraException))
		{
			res.Log.Add("sensitivity", "not available: " + ex4.Message);
		}
	}

	private static IReadOnlyList<string>? ExtraNotesFor(PipelineResult res, ModelPart part)
	{
		List<string> list = new List<string>();
		if (res.Sensitivity != null)
		{
			list.Add(res.Sensitivity?.ToString() + ". At a cell centre the two possible triangulations of a grid cell differ by |z00 + z11 - z10 - z01| / 2. A source model built from selected points (a TIN) rather than from the grid nodes cannot be recovered by any diagonal rule; the rule only decides which of the two grid surfaces is built.");
		}
		if (part.Surface.Tin != null)
		{
			list.AddRange(TinNotes(part.Surface.Tin));
		}
		if (list.Count != 0)
		{
			return list;
		}
		return null;
	}

	private static IEnumerable<string> TinNotes(TinBuildInfo t)
	{
		yield return t.Mode switch
		{
			TinErrorMode.PercentOfRelief => System.FormattableString.Invariant($"Adaptive TIN: e = {t.EffectiveE:G6} m, set as {t.RequestedValue:G4} % of the relief of the area ({t.Relief:F3} m)."), 
			TinErrorMode.TargetFaces => System.FormattableString.Invariant($"Adaptive TIN: solved for a target of {t.TargetFaces:N0} faces; achieved {t.AchievedFaces:N0} faces with e = {t.EffectiveE:G6} m ({t.SolveRuns} run(s))."), 
			_ => System.FormattableString.Invariant($"Adaptive TIN: e = {t.EffectiveE:G6} m."), 
		};
		if (t.Paths.Count > 0)
		{
			yield return $"Break lines: {t.Paths.Count} path(s) snapped to the node lattice (position within half a node step); their vertices are source nodes with exact heights.";
		}
		foreach (ZoneResult item in t.Zones.Where((ZoneResult z) => z.Name.StartsWith("redetail", StringComparison.Ordinal)))
		{
			yield return System.FormattableString.Invariant($"Local re-detail (F-04) '{item.Name}': {item.Nodes:N0} nodes inside the patch held to e = {item.Limit:G6} m (largest deviation {item.MaxError:G6} m); the seam to the neighbours keeps the vertices of the base mesh.");
		}
		foreach (Msg message in t.Messages)
		{
			yield return message.ToString();
		}
	}

	public static ModelPart RedetailPart(PipelineResult res, ModelPart part, Aoi region, double fineE, bool replace = true, Progress? progress = null)
	{
		using (Par.Scope(res.Job.Limits.MaxDegreeOfParallelism))
		{
			using (Cancel.Scope(progress?.Token ?? default(CancellationToken), Budgets.MakeGuard(res.Job.Limits)))
			{
				RedetailResult redetailResult = LocalRedetail.Apply(res.Source, part.Surface, region, fineE, res.Job.Surface, progress);
				if (!redetailResult.Changed)
				{
					return part;
				}
				Job job = res.Job;
				SurfaceResult surface = redetailResult.Surface;
				SolidOptions opt = ((part.Solid == null) ? job.Solid : ((job.Solid.Base == BaseType.Shell) ? job.Solid.ForShellBuild((part.Solid.IsShell && part.Solid.ShellThickness > 0.0) ? part.Solid.ShellThickness : job.Solid.ResolveShell((job.PrintScale >= 1.0) ? job.PrintScale : 1.0), res.Transform.Exaggeration) : new SolidOptions
				{
					Enabled = true,
					Base = job.Solid.Base,
					BaseElevation = part.Solid.BaseElevation,
					ShellThickness = job.Solid.ShellThickness,
					PlinthWidth = job.Solid.PlinthWidth,
					PlinthHeight = job.Solid.PlinthHeight,
					CleanWalls = job.Solid.CleanWalls
				}));
				SolidResult solidResult = ((part.Solid != null) ? SolidBuilder.Build(surface, opt) : null);
				double[] array = solidResult?.Vertices ?? surface.Vertices;
				int[] triangles = solidResult?.Triangles ?? surface.Triangles;
				double[] array2 = new double[array.Length];
				for (int i = 0; i < array.Length; i += 3)
				{
					var (num, num2, num3) = res.Transform.Apply(array[i], array[i + 1], array[i + 2]);
					array2[i] = num;
					array2[i + 1] = num2;
					array2[i + 2] = num3;
				}
				double num4 = double.MaxValue;
				double num5 = double.MinValue;
				foreach (ModelPart part2 in res.Parts)
				{
					double[] array3 = ((part2 == part) ? surface.Vertices : part2.Surface.Vertices);
					for (int j = 2; j < array3.Length; j += 3)
					{
						num4 = Math.Min(num4, array3[j]);
						num5 = Math.Max(num5, array3[j]);
					}
				}
				ColorMode result;
				ColorMode mode = (Enum.TryParse<ColorMode>(job.ColorMode, ignoreCase: true, out result) ? result : ColorMode.HypsoHillshade);
				int[] array4 = VertexColors.Compute(surface.Vertices, surface.Triangles, job.Style, mode, num4, num5);
				int[] array5 = new int[array.Length / 3];
				for (int k = 0; k < array5.Length; k++)
				{
					array5[k] = ((k < array4.Length) ? array4[k] : (-5197648));
				}
				double[] uv = null;
				string textureImage = null;
				double photoCoverage = 0.0;
				if (ImageryStage.HasPhotos(job, res) && job.Texture.Mode != 0)
				{
					List<GeoImage> images = LoadPhotos(job, res);
					PhotoBake photoBake = PhotoTexture.Apply(array, surface.VertexCount, triangles, array5, images, job.Texture, job.Style);
					array5 = photoBake.Colors;
					uv = photoBake.Uv;
					textureImage = photoBake.SingleImage;
					photoCoverage = ((photoBake.TopVertices > 0) ? ((double)photoBake.CoveredVertices / (double)photoBake.TopVertices) : 0.0);
				}
				ModelPart modelPart = new ModelPart
				{
					Name = part.Name,
					Vertices = array2,
					Triangles = triangles,
					Colors = array5,
					TopTriangleCount = surface.TriangleCount,
					IsSolid = (solidResult != null),
					Surface = surface,
					Solid = solidResult,
					Aoi = part.Aoi,
					Uv = uv,
					TextureImage = textureImage,
					PhotoCoverage = photoCoverage,
					EffectiveError = part.EffectiveError,
					Lod = part.Lod
				};
				if (job.Verify.AfterBuild)
				{
					VerifyContext ctx = ContextFor(res, modelPart, job, res.Audit, null);
					modelPart.Verification = Verifier.Verify(res.Source, modelPart.Aoi, modelPart.Vertices, modelPart.Triangles, res.Transform, ctx, modelPart.IsSolid);
					modelPart.LayerName = LayerScheme.Name(modelPart.Name, surface.ModeLabel, modelPart.EffectiveError, res.Transform.Exaggeration, modelPart.Verification.Verified);
				}
				else
				{
					modelPart.LayerName = LayerScheme.Name(modelPart.Name, surface.ModeLabel, modelPart.EffectiveError, res.Transform.Exaggeration, null);
				}
				if (replace)
				{
					int num6 = res.Parts.IndexOf(part);
					if (num6 >= 0)
					{
						res.Parts[num6] = modelPart;
					}
				}
				return modelPart;
			}
		}
	}
}
