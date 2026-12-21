using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Terra.Audit;
using Terra.Core;
using Terra.IO;

namespace Terra.Pipeline;

public static class MosaicExport
{
	private sealed class MaskedSource : IElevationSource
	{
		private readonly IElevationSource _s;

		private readonly Aoi _aoi;

		public GridInfo Info => _s.Info;

		public SourceProvenance Provenance => _s.Provenance;

		public MaskedSource(IElevationSource s, Aoi aoi)
		{
			_s = s;
			_aoi = aoi;
		}

		public void Read(GridWindow w, Span<float> dest)
		{
			_s.Read(w, dest);
			GridInfo info = _s.Info;
			for (int i = 0; i < w.Rows; i++)
			{
				for (int j = 0; j < w.Cols; j++)
				{
					if (!_aoi.Contains(info.X(w.Col0 + j), info.Y(w.Row0 + i)))
					{
						dest[i * w.Cols + j] = info.NoData;
					}
				}
			}
		}
	}

	public static MosaicExportResult Write(Job job, string path, MosaicSelection? selection = null, AuditOptions? ao = null, Progress? progress = null)
	{
		Job job2 = job;
		if ((object)selection == null)
		{
			selection = new MosaicSelection();
		}
		List<Msg> messages = new List<Msg>();
		bool wasInMetres = job2.CoordinatesInMetres == true;
		Aoi? jobAoiBefore = job2.Aoi;
		var (elevationSource, auditReport, list) = PipelineRunner.Prepare(job2, ao);
		try
		{
			// The area of a selection is read in the unit of the data's coordinate system, like every other command (build, obj, drawings): Prepare converted the job's own coordinates to metres,
			// the selection that was copied from the job before is converted the same way (QC-11 M-3: a foot job asked for obj and geotiff together failed with E130 on the second).
			UnitConversion? unitConversion = list.OfType<UnitConversion>().FirstOrDefault();
			if (!wasInMetres && job2.CoordinatesInMetres == true && selection.Aoi != null)
			{
				selection = selection with { Aoi = ReferenceEquals(selection.Aoi, jobAoiBefore) ? job2.Aoi : JobUnits.Scale(selection.Aoi, unitConversion?.Horizontal ?? 1.0) };
			}
			if (auditReport.HasBlock)
			{
				AuditItem auditItem = auditReport.Items.First((AuditItem i) => i.Status == "BLOCK");
				throw new TerraException(auditItem.Message ?? new Msg("E100", Severity.Block, auditItem.Name + ": " + auditItem.Evidence, "", "Resolve the BLOCK items in the audit."));
			}
			bool ignoreWarn = job2.Audit.WarnPolicy == WarnPolicy.Ignore;
			List<AuditItem> list2 = auditReport.Warnings.Where((AuditItem w) => !ignoreWarn && !job2.AcknowledgeAllWarnings && !job2.Acknowledged.Contains(w.Id + ":" + w.Name) && !job2.Acknowledged.Contains(w.Id)).ToList();
			if (list2.Count > 0)
			{
				throw new TerraException(new Msg("E050", Severity.Block, $"{list2.Count} warning(s) need acknowledgement before building: " + string.Join("; ", list2.Select((AuditItem u) => u.Id + " " + u.Name)), "", "Acknowledge each warning (it is recorded in the report) or fix its cause."));
			}
			if (elevationSource == null)
			{
				PointCloudSet pointCloudSet = list.OfType<PointCloudSet>().FirstOrDefault();
				if (pointCloudSet == null || pointCloudSet.Files.Count == 0 || job2.Aoi == null)
				{
					throw new TerraException(Messages.E101("no elevation grid among the sources (a point cloud needs an area to be rasterised)"));
				}
				elevationSource = PointCloudStage.Rasterize(PointCloudStage.BuildModel(pointCloudSet, job2.Aoi, job2, progress, new BuildLog()), job2.Aoi, job2.Points.RasterStep, pointCloudSet);
			}
			GridInfo info = elevationSource.Info;
			GridWindow? window = selection.Window;
			GridWindow gridWindow;
			string text;
			if (window.HasValue)
			{
				GridWindow valueOrDefault = window.GetValueOrDefault();
				gridWindow = valueOrDefault.Intersect(info.Full);
				text = $"window {valueOrDefault.Col0},{valueOrDefault.Row0} {valueOrDefault.Cols} x {valueOrDefault.Rows} nodes";
			}
			else if (selection.Tiles.Count > 0)
			{
				IReadOnlyList<(string, GridWindow)> source = AoiTools.Tiles(elevationSource);
				List<GridWindow> list3 = new List<GridWindow>();
				foreach (string j in selection.Tiles)
				{
					List<(string, GridWindow)> list4 = source.Where<(string, GridWindow)>(((string Name, GridWindow Rect) t) => AoiTools_Matches(t.Name, j)).ToList();
					if (list4.Count == 0)
					{
						throw new TerraException(Messages.E130($"no tile matches '{j}' (tiles: {string.Join(", ", source.Select<(string, GridWindow), string>(((string Name, GridWindow Rect) t) => t.Name))})"));
					}
					list3.AddRange(list4.Select<(string, GridWindow), GridWindow>(((string Name, GridWindow Rect) h) => h.Rect));
				}
				int num = list3.Min((GridWindow c) => c.Col0);
				int num2 = list3.Min((GridWindow c) => c.Row0);
				int num3 = list3.Max((GridWindow c) => c.Col1);
				int num4 = list3.Max((GridWindow c) => c.Row1);
				gridWindow = new GridWindow(num, num2, num3 - num, num4 - num2).Intersect(info.Full);
				text = "tiles " + string.Join(", ", selection.Tiles);
			}
			else if (selection.WholeMosaic)
			{
				gridWindow = info.Full;
				text = "the whole mosaic";
			}
			else
			{
				Aoi aoi = selection.Aoi ?? job2.Aoi;
				if (aoi != null)
				{
					gridWindow = aoi.NodeWindow(info).Intersect(info.Full);
					text = $"area {aoi.Name} ({aoi.Shape})";
				}
				else
				{
					gridWindow = info.Full;
					text = "the whole mosaic";
				}
			}
			if (gridWindow.IsEmpty)
			{
				throw new TerraException(Messages.E130("the selection does not touch the mosaic"));
			}
			Aoi aoi2 = (selection.MaskOutsideAoi ? (selection.Aoi ?? job2.Aoi) : null);
			IElevationSource elevationSource2;
			if (aoi2 == null || aoi2.Shape == AoiShape.Rectangle)
			{
				elevationSource2 = elevationSource;
			}
			else
			{
				IElevationSource elevationSource3 = new MaskedSource(elevationSource, aoi2);
				elevationSource2 = elevationSource3;
			}
			IElevationSource elevationSource4 = elevationSource2;
			string attribution = job2.Verify.EffectiveAttribution();
			Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
			GeoTiffWriter.Write(path, elevationSource4, gridWindow, pixelIsArea: true, 0, attribution);
			double num5 = 0.0;
			long num6 = 0L;
			using (GeoTiffSource geoTiffSource = new GeoTiffSource(path))
			{
				if (geoTiffSource.Info.Cols != gridWindow.Cols || geoTiffSource.Info.Rows != gridWindow.Rows || geoTiffSource.Info.X0 != info.X(gridWindow.Col0) || geoTiffSource.Info.Y0 != info.Y(gridWindow.Row0) || geoTiffSource.Info.Dx != info.Dx || geoTiffSource.Info.Dy != info.Dy)
				{
					num5 = double.PositiveInfinity;
				}
				for (int k = 0; k < gridWindow.Rows; k += 256)
				{
					if (double.IsPositiveInfinity(num5))
					{
						break;
					}
					Cancel.Poll();
					int num7 = Math.Min(256, gridWindow.Rows - k);
					float[] array = new float[(long)num7 * (long)gridWindow.Cols];
					float[] array2 = new float[(long)num7 * (long)gridWindow.Cols];
					elevationSource4.Read(new GridWindow(gridWindow.Col0, gridWindow.Row0 + k, gridWindow.Cols, num7), array);
					geoTiffSource.Read(new GridWindow(0, k, gridWindow.Cols, num7), array2);
					for (long num8 = 0L; num8 < array.LongLength; num8++)
					{
						num5 = Math.Max(num5, Math.Abs((double)array[num8] - (double)array2[num8]));
						num6++;
					}
				}
			}
			bool flag = num5 == 0.0;
			string text2 = path + ".provenance.json";
			string text3 = path + ".report.html";
			Dictionary<string, string> portable = ProvenancePaths.MapFor(job2, elevationSource.Provenance.Paths);
			var value = new
			{
				plugin = job2.Plugin,
				attribution = attribution,
				license = Credit.LicenceOf(attribution),
				format = "geotiff-mosaic",
				selection = text,
				window = new
				{
					col0 = gridWindow.Col0,
					row0 = gridWindow.Row0,
					cols = gridWindow.Cols,
					rows = gridWindow.Rows
				},
				nodes = (long)gridWindow.Cols * (long)gridWindow.Rows,
				georeferencing = new
				{
					horizontal = info.Horizontal,
					vertical = info.Vertical,
					x0 = info.X(gridWindow.Col0),
					y0 = info.Y(gridWindow.Row0),
					step_x = info.Dx,
					step_y = info.Dy,
					nodata = info.NoData
				},
				reimport_max_difference = (Compat.IsFinite(num5) ? num5 : (-1.0)),
				reimport_difference_is_infinite = !Compat.IsFinite(num5),
				reimport_passed = flag,
				reimport_performed = true,
				overlap_rule = job2.OverlapRule,
				masked_outside_area = (aoi2 != null && aoi2.Shape != AoiShape.Rectangle),
				sources = elevationSource.Provenance.Paths.Zip(elevationSource.Provenance.Sha256, (string p, string h) => new
				{
					path = ProvenancePaths.Of(p, portable),
					sha256 = h
				}),
				audit = auditReport.Items.Select((AuditItem i) => new
				{
					id = i.Id,
					name = i.Name,
					status = i.Status,
					evidence = i.Evidence
				}),
				job = ProvenancePaths.PortableJob(job2, portable)
			};
			File.WriteAllText(text2, JsonSerializer.Serialize(value, new JsonSerializerOptions
			{
				WriteIndented = true,
				NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
			}), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			string text4 = AuditReportWriter.ToHtml(auditReport);
			string text5 = System.FormattableString.Invariant($"<h1>GeoTIFF mosaic export</h1><p>{WebHtml(text)}: {gridWindow.Cols:N0} x {gridWindow.Rows:N0} nodes, EPSG {WebHtml(info.Horizontal)}; the file was read back and compared with the mosaic at every node: ") + (flag ? "<b>PASS</b> (identical)" : "<b>FAIL</b>") + ".</p><p>" + WebHtml(Credit.Line(attribution)) + "</p>";
			int num9 = text4.IndexOf("<body>", StringComparison.Ordinal);
			text4 = ((num9 >= 0) ? (text4.Substring(0, num9 + 6) + text5 + text4.Substring(num9 + 6)) : (text5 + text4));
			File.WriteAllText(text3, text4, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			return new MosaicExportResult(path, gridWindow, num6, num5, flag, text2, text3, messages, text);
		}
		finally
		{
			foreach (IDisposable item in list)
			{
				item.Dispose();
			}
		}
	}

	private static string WebHtml(string s)
	{
		return WebUtility.HtmlEncode(s ?? "");
	}

	private static bool AoiTools_Matches(string tileName, string wanted)
	{
		string text = tileName.ToLowerInvariant();
		string text2 = wanted.Trim().ToLowerInvariant();
		if (text == text2 || Path.GetFileNameWithoutExtension(text) == text2)
		{
			return true;
		}
		if (text2.Length > 0)
		{
			if (!text.Contains("_" + text2 + "_"))
			{
				return text.EndsWith("_" + text2);
			}
			return true;
		}
		return false;
	}
}
