using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Audit;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;
using Terra.Surface;
using Terra.Verify;

namespace Terra.Pipeline;

public static class ExtrasRunner
{
	public static SolidResult AfterSolid(Job job, PipelineResult res, SolidResult solid, SurfaceResult top, Aoi aoi, int index, int count, string partName)
	{
		BaseLabelOptions labels = job.Solid.Extras.Labels;
		if (!labels.Enabled)
		{
			return solid;
		}
		BaseLabelOptions baseLabelOptions = new BaseLabelOptions
		{
			Enabled = true,
			SiteName = labels.SiteName,
			ShowScale = labels.ShowScale,
			ScaleDenominator = labels.ScaleDenominator,
			ShowNorthArrow = labels.ShowNorthArrow,
			ShowCoordinates = labels.ShowCoordinates,
			TextHeight = labels.TextHeight,
			Engrave = labels.Engrave,
			EngraveDepth = labels.EngraveDepth,
			LineWidthFraction = labels.LineWidthFraction
		};
		if (baseLabelOptions.ScaleDenominator == 0.0 && res.Transform.Scale > 0.0 && res.Transform.Scale < 1.0)
		{
			baseLabelOptions.ScaleDenominator = Math.Round(1.0 / res.Transform.Scale, 3);
		}
		string value = ((baseLabelOptions.SiteName.Length > 0) ? baseLabelOptions.SiteName : (job.Aoi?.Name ?? ""));
		if (count > 1)
		{
			baseLabelOptions.SiteName = $"{value} {index + 1}/{count}";
		}
		double[] vertices = top.Vertices;
		double num = double.MaxValue;
		double num2 = double.MaxValue;
		double num3 = double.MinValue;
		double num4 = double.MinValue;
		for (int i = 0; i < vertices.Length; i += 3)
		{
			num = Math.Min(num, vertices[i]);
			num3 = Math.Max(num3, vertices[i]);
			num2 = Math.Min(num2, vertices[i + 1]);
			num4 = Math.Max(num4, vertices[i + 1]);
		}
		string coordinateText = CrsShortLabel.Coordinates(CrsShortLabel.Of(res.Source.Info.Horizontal), (aoi.XMin + aoi.XMax) / 2.0, (aoi.YMin + aoi.YMax) / 2.0);
		LabelSet labelSet = BaseLabels.Build(baseLabelOptions, aoi, (x0: num, y0: num2, x1: num3, y1: num4), solid.BaseElevation, -res.Transform.RotationDeg, LabelReading.FromBelow, coordinateText);
		res.Extras.Labels[partName] = labelSet.Transform(res.Transform);
		res.Log.Add("labels", System.FormattableString.Invariant($"{partName}: {string.Join(" | ", labelSet.Lines)}; text height {labelSet.TextHeight:G4} m, stroke {labelSet.StrokeWidth:G3} m"));
		if (!baseLabelOptions.Engrave)
		{
			return solid;
		}
		EngraveResult engraveResult = LabelEngraver.Engrave(solid, labelSet, baseLabelOptions.EngraveDepth);
		res.Extras.Engraved[partName] = new EngraveSummary(engraveResult.PocketPixels, engraveResult.PixelSize, engraveResult.RemovedVolume, baseLabelOptions.EngraveDepth);
		foreach (string line in engraveResult.Solid.Log.Lines)
		{
			res.Log.Add("solid", line);
		}
		return engraveResult.Solid;
	}

	public static void Finish(PipelineResult res, IElevationSource source, AuditReport audit)
	{
		Job job = res.Job;
		ExtrasOptions extras = job.Extras;
		List<string> list = (from t in audit.Tiles
			where t.NameInfo != null
			select t.NameInfo.Product).Distinct().OrderBy<string, string>((string p) => p, StringComparer.Ordinal).ToList();
		bool holds = list.All((string p) => p == "MNT") && !audit.Items.Any((AuditItem i) => i.Id == "A-06b" && i.Status == "WARN");
		res.Extras.TerrainOnly = new TerrainOnlyReport(holds, list, extras.Context.Enabled, ContextInParts: false, Bi.T("terrain sources: ", "sources du terrain : ") + ((list.Count == 0) ? Bi.T("unnamed files (no product in the name)", "fichiers sans nom de produit") : string.Join(", ", list)) + Bi.T("; every part is built from these sources only; the optional context layer is ", " ; chaque partie est construite à partir de ces sources seules ; la couche de contexte facultative est ") + (extras.Context.Enabled ? Bi.T("ON and kept in a separate list", "ACTIVE et gardée dans une liste séparée") : Bi.T("OFF", "DÉSACTIVÉE")));
		if (job.Solid.Enabled && job.Solid.Base == BaseType.Stepped)
		{
			foreach (ModelPart item in res.Parts.Where((ModelPart p) => p.Solid != null))
			{
				StackResult stackResult = StackBuilder.Build(item.Surface, job.Solid, item.Solid.BaseElevation);
				res.Extras.Stacks[item.Name] = ToModel(stackResult, res.Transform);
				res.Log.Add("stack", System.FormattableString.Invariant($"{item.Name}: {stackResult.Layers.Count} sheets of {stackResult.Sheet:G4} m above base {stackResult.BaseZ:G6}"));
			}
		}
		if (extras.ControlSurface.Enabled)
		{
			foreach (ModelPart part in res.Parts)
			{
				ControlSurface controlSurface = ControlSurface.Fit(source, part.Aoi, extras.ControlSurface.Tolerance, extras.ControlSurface.Degree, res.Log);
				res.Extras.ControlSurfaces[part.Name] = controlSurface.Transformed(res.Transform);
				if (!controlSurface.MeetsTolerance)
				{
					res.Messages.Add(new Msg("W782", Severity.Warn, System.FormattableString.Invariant($"The control-point surface of {part.Name} deviates up to {controlSurface.MaxDeviation:G4} m from the nodes (tolerance {controlSurface.Tolerance:G4} m)."), controlSurface.Description, "Raise the tolerance or use the exact surface."));
				}
			}
		}
		if (extras.QuadMesh.Enabled)
		{
			foreach (ModelPart part2 in res.Parts)
			{
				QuadMesh quadMesh = QuadMesh.FromExactGrid(part2.Surface);
				double[] array = (double[])quadMesh.Vertices.Clone();
				for (int j = 0; j < array.Length; j += 3)
				{
					var (num, num2, num3) = res.Transform.Apply(array[j], array[j + 1], array[j + 2]);
					array[j] = num;
					array[j + 1] = num2;
					array[j + 2] = num3;
				}
				res.Extras.Quads[part2.Name] = new QuadMesh(array, quadMesh.Quads);
				QuadCheck quadCheck = quadMesh.Check(source, part2.Aoi);
				if (!quadCheck.Exact)
				{
					throw new TerraException(Messages.E301("quad mesh is not exact at the nodes: " + quadCheck));
				}
			}
		}
		MachineProfile machineProfile = MachineProfile.FromOptions(extras.Printer);
		if (machineProfile != null)
		{
			foreach (ModelPart item2 in res.Parts.Where((ModelPart p) => p.IsSolid))
			{
				ReadinessReport readinessReport = PrinterReadiness.Check(item2.Vertices, item2.Triangles, machineProfile, extras.Printer.UnitsToMm);
				res.Extras.Printer[item2.Name] = readinessReport;
				if (!readinessReport.Ready || readinessReport.Findings.Any((ReadinessFinding f) => f.Status == "WARN"))
				{
					res.Messages.Add(SolidMessages.W781($"{item2.Name}: {readinessReport.Verdict} on {machineProfile.Name}: " + string.Join("; ", from f in readinessReport.Findings
						where f.IsProblem
						select f.Title)));
				}
			}
		}
		if (extras.CutFill.Design != 0)
		{
			DesignSurface designSurface = BuildDesign(extras.CutFill);
			List<CutFillResult> list2 = new List<CutFillResult>();
			foreach (ModelPart part3 in res.Parts)
			{
				GridInfo info = source.Info;
				CutFillResult cutFillResult = CutFill.Compute(part3.Surface.Vertices, part3.Surface.Triangles, designSurface, info, part3.Surface.Window);
				res.Extras.CutFill[part3.Name] = cutFillResult;
				list2.Add(cutFillResult);
				res.Log.Add("cutfill", $"{part3.Name}: {cutFillResult}");
			}
			res.Extras.CutFillTotal = CutFillResult.Sum(list2, designSurface.Label);
			if (res.Extras.CutFillTotal.UncoveredArea > 0.0)
			{
				res.Messages.Add(SolidMessages.E786("part of the terrain has no design surface").With(Severity.Warn, System.FormattableString.Invariant($"{res.Extras.CutFillTotal.UncoveredArea:F2} m2 of the terrain are outside the design surface and are not counted")));
			}
		}
		if (extras.Context.Enabled)
		{
			BuildContext(res, source, audit);
		}
		if (!extras.Snapshot.Enabled)
		{
			return;
		}
		GridWindow gridWindow = job.Aoi.NodeWindow(source.Info).Intersect(source.Info.Full);
		byte[] data = SourceSnapshot.Encode(source, gridWindow, job.Aoi, source.Provenance.Sha256, job.Verify.EffectiveAttribution());
		SnapshotSource snapshotSource = SourceSnapshot.Decode(data);
		float[] array2 = new float[gridWindow.Count];
		source.Read(gridWindow, array2);
		bool[] array3 = job.Aoi.NodeMask(source.Info, gridWindow);
		for (int k = 0; k < array2.Length; k++)
		{
			if (Compat.SingleToInt32Bits((array3 == null || array3[k]) ? array2[k] : source.Info.NoData) != Compat.SingleToInt32Bits(snapshotSource.Values[k]))
			{
				throw new TerraException(SolidMessages.E788("the snapshot does not decode to the source heights"));
			}
		}
		res.Extras.Snapshot = new SnapshotResult(data, SourceSnapshot.Describe(data), SourceSnapshot.ToUserText(data));
		res.Log.Add("snapshot", System.FormattableString.Invariant($"{res.Extras.Snapshot.Info.Cols} x {res.Extras.Snapshot.Info.Rows} nodes, {res.Extras.Snapshot.Info.RawBytes:N0} bytes raw, {res.Extras.Snapshot.Info.CompressedBytes:N0} bytes packed ({res.Extras.Snapshot.Info.Ratio:P1}), sha256 {res.Extras.Snapshot.Info.Sha256.Substring(0, 12)}"));
	}

	private static StackResult ToModel(StackResult st, ModelTransform xf)
	{
		ModelTransform xf2 = xf;
		return new StackResult(st.Layers.Select(delegate(StackLayer l)
		{
			double[] array = (double[])l.Vertices.Clone();
			for (int i = 0; i < array.Length; i += 3)
			{
				var (num, num2, num3) = xf2.Apply(array[i], array[i + 1], array[i + 2]);
				array[i] = num;
				array[i + 1] = num2;
				array[i + 2] = num3;
			}
			List<Outline2D> outlines = l.Outlines.Select((Outline2D o) => new Outline2D(o.Points.Select(delegate((double x, double y) p)
			{
				var (item, item2, _) = xf2.Apply(p.x, p.y, l.Z0);
				return (x: item, y: item2);
			}).ToList(), o.SignedArea * xf2.Scale * xf2.Scale)).ToList();
			return new StackLayer(l.Index, xf2.Apply(0.0, 0.0, l.Z0).Z, xf2.Apply(0.0, 0.0, l.Z1).Z, l.Thickness * xf2.Scale * xf2.Exaggeration, l.CellCount, l.Area * xf2.Scale * xf2.Scale, outlines, array, l.Triangles);
		}).ToList(), st.Sheet * xf2.Scale * xf2.Exaggeration, xf2.Apply(0.0, 0.0, st.BaseZ).Z, st.StackVolume * xf2.Scale * xf2.Scale * xf2.Scale * xf2.Exaggeration, st.CapVolume, st.Documentation);
	}

	public static DesignSurface BuildDesign(CutFillOptions o)
	{
		switch (o.Design)
		{
		case CutFillDesign.Plane:
			if (!Compat.IsFinite(o.A))
			{
				throw new TerraException(SolidMessages.E786("the plane level is not a number"));
			}
			return DesignSurface.Plane(o.A);
		case CutFillDesign.TiltedPlane:
			if (!Compat.IsFinite(o.A + o.B + o.C + o.X0 + o.Y0))
			{
				throw new TerraException(SolidMessages.E786("the plane coefficients are not numbers"));
			}
			return DesignSurface.Tilted(o.A, o.B, o.C, o.X0, o.Y0);
		case CutFillDesign.Surface:
		{
			if (!File.Exists(o.DesignFile))
			{
				throw new TerraException(SolidMessages.E786("design file not found: " + o.DesignFile));
			}
			bool flag;
			switch (Path.GetExtension(o.DesignFile).ToLowerInvariant())
			{
			case ".obj":
			case ".stl":
			case ".ply":
			case ".dxf":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				MeshData meshData = MeshFormats.Read(o.DesignFile);
				return DesignSurface.Mesh(meshData.Vertices, UpwardOnly(meshData), Path.GetFileName(o.DesignFile));
			}
			IElevationSource elevationSource;
			if (FileDetect.DetectFile(o.DesignFile) != FileKind.EsriAscii)
			{
				elevationSource = GeoTiffSource.OpenNorthUp(o.DesignFile);
			}
			else
			{
				IElevationSource elevationSource2 = new AsciiGridSource(o.DesignFile);
				elevationSource = elevationSource2;
			}
			IElevationSource elevationSource3 = elevationSource;
			try
			{
				return DesignSurface.Grid(elevationSource3, DiagonalRule.BestFit, Path.GetFileName(o.DesignFile));
			}
			finally
			{
				(elevationSource3 as IDisposable)?.Dispose();
			}
		}
		default:
			throw new TerraException(SolidMessages.E786("no design"));
		}
	}

	private static int[] UpwardOnly(MeshData m)
	{
		List<int> list = new List<int>();
		double[] vertices = m.Vertices;
		int[] triangles = m.Triangles;
		for (int i = 0; i < triangles.Length; i += 3)
		{
			int num = triangles[i];
			int num2 = triangles[i + 1];
			int num3 = triangles[i + 2];
			if (FaceOrientation.ProjectedArea2(vertices, num, num2, num3) > 0.0)
			{
				list.Add(num);
				list.Add(num2);
				list.Add(num3);
			}
		}
		return list.ToArray();
	}

	private static void BuildContext(PipelineResult res, IElevationSource terrain, AuditReport terrainAudit)
	{
		Job job = res.Job;
		ContextLayerOptions context = job.Extras.Context;
		if (context.Sources.Count == 0)
		{
			throw new TerraException(SolidMessages.E785("no context sources were given"));
		}
		Job job2 = new Job
		{
			Aoi = job.Aoi,
			OverlapRule = job.OverlapRule,
			AcknowledgeAllWarnings = true
		};
		foreach (string source in context.Sources)
		{
			job2.Sources.Add(new JobSource
			{
				Path = source,
				Product = context.Product
			});
		}
		var (surface, auditReport, list) = PipelineRunner.Prepare(job2, new AuditOptions
		{
			AcceptedProducts = new string[2] { "MNS", "MNH" }
		});
		try
		{
			if (auditReport.HasBlock)
			{
				AuditItem auditItem = auditReport.Items.First((AuditItem i) => i.Status == "BLOCK");
				throw new TerraException(SolidMessages.E785(auditItem.Name + ": " + auditItem.Evidence));
			}
			foreach (TileInfo tile in auditReport.Tiles)
			{
				if (tile.NameInfo == null)
				{
					throw new TerraException(SolidMessages.E785(tile.Name + ": the file name does not state MNS or MNH, so the product cannot be confirmed"));
				}
				if (!string.Equals(tile.NameInfo.Product, context.Product, StringComparison.OrdinalIgnoreCase))
				{
					throw new TerraException(SolidMessages.E785($"{tile.Name} is {tile.NameInfo.Product}, not {context.Product}"));
				}
			}
			HashSet<string> terrainHashes = new HashSet<string>(terrain.Provenance.Sha256, StringComparer.OrdinalIgnoreCase);
			if (auditReport.Tiles.Any((TileInfo t) => terrainHashes.Contains(t.Sha256)))
			{
				throw new TerraException(SolidMessages.E785("a context file is also a terrain source"));
			}
			ContextLayerResult contextLayerResult = ContextLayer.Build(surface, terrain, job.Aoi, context, job.Surface.Diagonal);
			res.Extras.ContextRaw = contextLayerResult;
			int num = 0;
			foreach (ContextPart part in contextLayerResult.Parts)
			{
				double[] array = new double[part.Vertices.Length];
				for (int j = 0; j < array.Length; j += 3)
				{
					var (num2, num3, num4) = res.Transform.Apply(part.Vertices[j], part.Vertices[j + 1], part.Vertices[j + 2]);
					array[j] = num2;
					array[j + 1] = num3;
					array[j + 2] = num4;
				}
				res.Extras.Context.Add(new ContextModelPart($"Context_{++num}", array, part.Triangles, "CONTEXT (MNS-derived: buildings and vegetation, not terrain)"));
			}
			res.Log.Add("context", System.FormattableString.Invariant($"{contextLayerResult.Parts.Count} context solid(s), {contextLayerResult.CellCount} cells ≥ {context.MinHeight} m above the terrain, volume {contextLayerResult.Volume:F1} m3; kept apart from the terrain parts"));
			res.Extras.TerrainOnly = res.Extras.TerrainOnly with
			{
				ContextRequested = true,
				ContextInParts = res.Parts.Any((ModelPart p) => p.Name.StartsWith("Context", StringComparison.Ordinal))
			};
		}
		finally
		{
			foreach (IDisposable item in list)
			{
				item.Dispose();
			}
		}
	}
}
