using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml;
using Terra.Core;
using Terra.IO;
using Terra.Style;
using Terra.Surface;
using Terra.Verify;

namespace Terra.Pipeline;

public static class ExportService
{
	public sealed record NurbsPatchSet(IReadOnlyList<NurbsSurfaceData> Surfaces, IReadOnlyList<double[]> NodeGrids, int SkippedForNodata, long Nodes);

	public static readonly string[] PureFormats = new string[22]
	{
		"obj", "stl", "stla", "ply", "plyb", "3mf", "fbx", "fbxa", "dxf", "dxfacis",
		"step", "step203", "step242", "stepadv", "iges", "geotiff", "geojson", "shp", "contour-dxf", "objq",
		"mask", "watermask"
	};

	public const double Float32Relative = 1.2E-07;

	private static readonly HashSet<string> LegacyOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "shp", "contour-dxf", "objq", "mask", "watermask" };

	private static readonly Dictionary<string, string[]> Families = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
	{
		["dxf"] = new string[2] { "dxf", "dxfacis" },
		["step"] = new string[6] { "step", "stp", "step214", "step203", "step242", "stepadv" },
		["iges"] = new string[2] { "iges", "igs" },
		["stl"] = new string[2] { "stl", "stla" },
		["ply"] = new string[2] { "ply", "plyb" },
		["fbx"] = new string[2] { "fbx", "fbxa" },
		["geotiff"] = new string[2] { "geotiff", "tif" }
	};

	private static ExportResult ExportLegacy(PipelineResult res, ModelPart part, string path, string format)
	{
		format = format.ToLowerInvariant();
		MeshData meshData = new MeshData(part.Vertices, part.Triangles);
		string header = $"Terrain Builder {res.Job.Plugin}\n{Credit.Line(res.Job.Verify.EffectiveAttribution())}\nLayer {part.LayerName}\nGeometry hash {part.Verification?.GeometryHash}";
		double num = 0.0;
		double num2;
		if (!(part.Surface.ModeLabel == "ADAPTIVE"))
		{
			PointTinModel? pointModel = res.PointModel;
			num2 = ((pointModel != null && pointModel.Report.Thinning == PointThinning.Error) ? res.Job.Surface.MaxError : 0.0);
		}
		else
		{
			num2 = part.EffectiveError;
		}
		double num3 = num2 + part.PrecisionTolerance;
		string fmt = format;
		switch (format)
		{
		case "obj":
		{
			if (part.Atlas != null)
			{
				WriteAtlas(res, part, path, meshData, header, null, ply: false);
				break;
			}
			if (part.Uv != null && part.TextureImage != null && File.Exists(part.TextureImage))
			{
				MeshFormats.WriteObjTextured(path, meshData, part.Uv, part.TextureImage, header);
				break;
			}
			PartDataOps dataOps = part.DataOps;
			if (dataOps != null && (dataOps.FilledFace != null || dataOps.WaterFace != null))
			{
				MaskExport.WriteObjWithGroups(path, meshData, header, dataOps.FilledFace, dataOps.WaterFace);
			}
			else
			{
				MeshFormats.WriteObj(path, meshData, header);
			}
			break;
		}
		case "ply":
			if (part.Atlas != null)
			{
				WriteAtlas(res, part, path, meshData, header, part.Colors, ply: true);
			}
			else
			{
				MeshFormats.WritePly(path, meshData, part.Colors);
			}
			break;
		case "dxf":
			MeshFormats.WriteDxf(path, meshData);
			break;
		case "stla":
			MeshFormats.WriteStlAscii(path, meshData);
			break;
		case "stl":
		{
			MeshFormats.WriteStlBinary(path, meshData);
			double num6 = 0.0;
			double[] vertices = part.Vertices;
			foreach (double value in vertices)
			{
				num6 = Math.Max(num6, Math.Abs(value));
			}
			num = num6 * 6E-08 * 2.0;
			num3 += num / Verifier.HeightFactor(res.Transform);
			break;
		}
		case "objq":
		{
			QuadMesh quadMesh = QuadMesh.FromExactGrid(part.Surface);
			double[] array5 = (double[])quadMesh.Vertices.Clone();
			for (int num9 = 0; num9 < array5.Length; num9 += 3)
			{
				var (num10, num11, num12) = res.Transform.Apply(array5[num9], array5[num9 + 1], array5[num9 + 2]);
				array5[num9] = num10;
				array5[num9 + 1] = num11;
				array5[num9 + 2] = num12;
			}
			new QuadMesh(array5, quadMesh.Quads).WriteObj(path, header);
			QuadCheck quadCheck = QuadMesh.ReadObj(path).Check(res.Source, part.Aoi, res.Transform);
			return Finish(res, part, path, fmt, quadCheck.Exact ? 0.0 : ((Compat.IsFinite(quadCheck.MaxAbs) && quadCheck.MaxAbs > 0.0) ? quadCheck.MaxAbs : double.PositiveInfinity), 0.0);
		}
		case "geotiff":
		{
			GridInfo info = res.Source.Info;
			GridWindow gridWindow = part.Aoi.NodeWindow(info).Intersect(info.Full);
			GeoTiffWriter.Write(path, res.Source, gridWindow, pixelIsArea: true, 0, res.Job.Verify.EffectiveAttribution());
			using GeoTiffSource geoTiffSource = new GeoTiffSource(path);
			float[] array = new float[gridWindow.Count];
			float[] array2 = new float[gridWindow.Count];
			res.Source.Read(gridWindow, array);
			geoTiffSource.Read(geoTiffSource.Info.Full, array2);
			double num5 = 0.0;
			for (int i = 0; i < array.Length; i++)
			{
				num5 = Math.Max(num5, Math.Abs((double)array[i] - (double)array2[i]));
			}
			return Finish(res, part, path, fmt, num5, 0.0);
		}
		case "mask":
		case "watermask":
		{
			if (format == "mask" && !res.Job.Style.Masks.Layer)
			{
				throw new TerraException(MaskMessages.E230("filled-node mask GeoTIFF"));
			}
			object obj = ((!(format == "mask")) ? part.DataOps?.WaterNode : part.DataOps?.FilledNode);
			GridWindow window = part.Surface.Window;
			if (obj == null)
			{
				obj = new bool[window.Count];
			}
			bool[] array3 = (bool[])obj;
			MaskExport.WriteMaskGeoTiff(path, res.Source.Info, window, array3, res.Job.Verify.EffectiveAttribution());
			using GeoTiffSource geoTiffSource2 = new GeoTiffSource(path);
			float[] array4 = new float[window.Count];
			geoTiffSource2.Read(geoTiffSource2.Info.Full, array4);
			double num7 = 0.0;
			for (int k = 0; k < array4.Length; k++)
			{
				num7 = Math.Max(num7, Math.Abs((array3[k] ? 1.0 : 0.0) - (double)array4[k]));
			}
			if (geoTiffSource2.Info.Cols != window.Cols || geoTiffSource2.Info.Rows != window.Rows || geoTiffSource2.Info.X0 != res.Source.Info.X(window.Col0) || geoTiffSource2.Info.Y0 != res.Source.Info.Y(window.Row0))
			{
				num7 = double.PositiveInfinity;
			}
			return Finish(res, part, path, fmt, num7, 0.0);
		}
		case "geojson":
		{
			File.WriteAllText(path, GisExport.ToGeoJson(ContourExport.ToGis(res.Contours), res.Job.Verify.EffectiveAttribution(), urnName: true, DerivedStage.ModelCrsOf(res)));
			using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(path));
			int arrayLength = jsonDocument.RootElement.GetProperty("features").GetArrayLength();
			return Finish(res, part, path, fmt, (arrayLength == res.Contours.Count) ? 0.0 : double.PositiveInfinity, 0.0);
		}
		case "shp":
		{
			ContourExport.WriteShapefile(path, res.Contours, DerivedStage.ModelCrsOf(res), res.Job.Verify.EffectiveAttribution());
			List<GisLine> list = GisExport.ReadShapefile(path);
			double num8 = ((list.Count == res.Contours.Count) ? 0.0 : double.PositiveInfinity);
			for (int m = 0; m < list.Count && m < res.Contours.Count; m++)
			{
				if (!Compat.IsFinite(num8))
				{
					break;
				}
				List<(double, double, double)> points = res.Contours[m].Points;
				IReadOnlyList<(double, double, double)> points2 = list[m].Points;
				if (points.Count != points2.Count)
				{
					num8 = double.PositiveInfinity;
					break;
				}
				for (int n = 0; n < points.Count; n++)
				{
					num8 = Math.Max(num8, Math.Max(Math.Abs(points[n].Item1 - points2[n].Item1), Math.Max(Math.Abs(points[n].Item2 - points2[n].Item2), Math.Abs(points[n].Item3 - points2[n].Item3))));
				}
			}
			return Finish(res, part, path, fmt, num8, 0.0);
		}
		case "contour-dxf":
		{
			ContourExport.WriteDxf(path, res.Contours, res.Derived.Labels, DxfVersion.R2000, res.Job.Verify.EffectiveAttribution());
			int num4 = File.ReadLines(path).Count((string l) => l.Trim() == "LWPOLYLINE");
			return Finish(res, part, path, fmt, (num4 == res.Contours.Count) ? 0.0 : double.PositiveInfinity, 0.0);
		}
		default:
			throw new NotSupportedException("Export format '" + format + "' is handled by Rhino's exporters or is not implemented (the manual lists the export formats).");
		}
		MeshData meshData2 = MeshFormats.Read(path);
		double num13 = num + part.PrecisionSlack;
		int[] array6 = ((part.IsSolid && part.TopTriangleCount * 3 <= meshData2.Triangles.Length) ? Compat.SliceTo(meshData2.Triangles, 3 * part.TopTriangleCount) : meshData2.Triangles);
		NodeCheck nodeCheck;
		if (res.PointModel != null)
		{
			PointTinModel pointModel2 = res.PointModel;
			Aoi aoi = part.Aoi;
			double[] vertices = meshData2.Vertices;
			int[] tris = array6;
			ModelTransform transform = res.Transform;
			double slack = num13;
			PointThinning thinning = res.PointModel.Report.Thinning;
			bool keptOnly = (uint)(thinning - 2) <= 1u;
			nodeCheck = PointVerifier.ResamplePoints(pointModel2, aoi, vertices, tris, transform, slack, keptOnly);
		}
		else
		{
			nodeCheck = Verifier.ResampleNodes(res.Source, part.Aoi, meshData2.Vertices, array6, res.Transform, null, num13, part.Surface.Tin?.Tolerance);
		}
		NodeCheck nodeCheck2 = nodeCheck;
		double diff = Math.Max(nodeCheck2.MaxAbs, (nodeCheck2.UncoveredUnexpected > 0) ? double.PositiveInfinity : 0.0);
		if (nodeCheck2.Zones != null && nodeCheck2.Zones.Length > 1 && part.Surface.ModeLabel == "ADAPTIVE")
		{
			num3 = nodeCheck2.Zones.Where((ZoneStat z) => z.Nodes > 0).Max((ZoneStat z) => z.Limit) + num;
			diff = ((nodeCheck2.UncoveredUnexpected > 0) ? double.PositiveInfinity : ((nodeCheck2.MaxExcess > num) ? (num3 + nodeCheck2.MaxExcess) : Math.Min(nodeCheck2.MaxAbs, num3)));
		}
		if (meshData2.Vertices.Any((double v) => !Compat.IsFinite(v)))
		{
			diff = double.PositiveInfinity;
		}
		return Finish(res, part, path, fmt, diff, num3);
	}

	internal static void WriteAtlas(PipelineResult res, ModelPart part, string path, MeshData mesh, string header, int[]? colors, bool ply)
	{
		TextureSet atlas = part.Atlas;
		IReadOnlyList<string> tileFiles = atlas.WriteTiles(path);
		int topTriangleCount = part.TopTriangleCount;
		SurfaceResult surface = part.Surface;
		double[] array = new double[6 * topTriangleCount];
		for (int i = 0; i < topTriangleCount; i++)
		{
			if (atlas.TriangleTile[i] >= 0)
			{
				for (int j = 0; j < 3; j++)
				{
					int num = part.Triangles[3 * i + j];
					var (num2, num3) = atlas.CornerUv(i, surface.Vertices[3 * num], surface.Vertices[3 * num + 1]);
					array[6 * i + 2 * j] = num2;
					array[6 * i + 2 * j + 1] = num3;
				}
			}
		}
		if (ply)
		{
			MeshTextureFormats.WritePlyAtlas(path, mesh, colors, topTriangleCount, atlas.TriangleTile, array, tileFiles, header);
		}
		else
		{
			MeshTextureFormats.WriteObjAtlas(path, mesh, topTriangleCount, atlas.TriangleTile, array, tileFiles, header);
		}
	}

	internal static ExportResult Finish(PipelineResult res, ModelPart part, string path, string fmt, double diff, double tol, RoundTripError? rt = null, Msg? failure = null, bool derived = false)
	{
		bool flag = diff <= tol && !double.IsNaN(diff) && (rt == null || rt.Passed);
		string text = path + ".provenance.json";
		string text2 = path + ".report.html";
		bool flag2 = rt == null || !rt.Note.StartsWith("NOT RE-VERIFIED", StringComparison.Ordinal);
		// no folder of this computer in a file that is sent to others: the sources are shown by name and hash (QC-6 m-7)
		Dictionary<string, string> portable = ProvenancePaths.MapFor(res.Job, res.Source.Provenance.Paths);
		var value = new
		{
			plugin = res.Job.Plugin,
			attribution = res.Job.Verify.EffectiveAttribution(),
			license = Credit.LicenceOf(res.Job.Verify.EffectiveAttribution()),
			layer = part.LayerName,
			object_name = part.ObjectName,
			format = fmt,
			capture = ((res.Capture == null) ? null : new
			{
				acquisition_from = res.Capture.AcquisitionFrom,
				acquisition_to = res.Capture.AcquisitionTo,
				missions = res.Capture.Missions,
				editions = res.Capture.Editions,
				sensors = res.Capture.Sensors,
				points = res.Capture.Points,
				tiles = res.Capture.Tiles,
				warning = Messages.W307(res.Capture.AcquisitionFrom, res.Capture.AcquisitionTo).Text
			}),
			origin_distance_km = res.OriginDistanceKm,
			print_scale = res.Job.PrintScale,
			log_level = res.Job.Verify.LogLevel.ToString(),
			mesh_precision = res.Job.Surface.MeshPrecision.ToString(),
			snap_to_nodes = res.Job.SnapToNodes,
			acknowledged_warnings = ContractReports.AcknowledgedList(res),
			reimport_max_difference_m = (Compat.IsFinite(diff) ? diff : (-1.0)),
			reimport_difference_is_infinite = !Compat.IsFinite(diff),
			tolerance_m = tol,
			reimport_passed = flag,
			reimport_performed = flag2,
			geometry_hash = part.Verification?.GeometryHash,
			canonical_geometry_hash = Reproducibility.CanonicalHash(part),
			roundtrip = rt,
			sources = res.Source.Provenance.Paths.Zip(res.Source.Provenance.Sha256, (string p, string h) => new
			{
				path = ProvenancePaths.Of(p, portable),
				sha256 = h
			}),
			transform = res.Transform,
			job = ProvenancePaths.PortableJob(res.Job, portable),
			photos = ((part.PhotoReport == null) ? null : ((object)JsonDocument.Parse(JsonSerializer.Serialize(part.PhotoReport)).RootElement)),
			imagery = res.Imagery?.Result,
			texture_files = part.Atlas?.Tiles.Select((TextureTile t) => t.FileName).ToArray(),
			georeferencing = new
			{
				horizontal = res.Source.Info.Horizontal,
				vertical = res.Source.Info.Vertical,
				origin = res.OriginDescription,
				heights = res.HeightDescription,
				z_offset_m = res.Transform.ZOffset,
				vertical_metadata = res.Source.Provenance.Sidecar.Where<KeyValuePair<string, string>>((KeyValuePair<string, string> k) => k.Key.StartsWith("vertical.")).ToDictionary((KeyValuePair<string, string> k) => k.Key, (KeyValuePair<string, string> k) => k.Value),
				datum_notes_en = DatumNotes.Text("en", res.Datum),
				datum_notes_fr = DatumNotes.Text("fr", res.Datum)
			}
		};
		File.WriteAllText(text, JsonSerializer.Serialize(value, new JsonSerializerOptions
		{
			WriteIndented = true,
			NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
		}));
		if (part.Verification != null)
		{
			File.WriteAllText(text2, ReportWriter.ToHtml(part.Verification, res.Job.Verify.EffectiveAttribution(), res.Log.Lines, derived ? (Bi.T("Terrain verification report (derived output: ", "Rapport de vérification du terrain (sortie dérivée : ") + fmt + ")") : Bi.T("Terrain verification report (export)", "Rapport de vérification du terrain (export)"), res.Datum, res.Capture));
		}
		if (!derived)
		{
			if (part.Verification != null)
			{
				File.WriteAllBytes(path + ".report.pdf", ContractReports.Pdf(res, part));
			}
			Reproducibility.WriteHashFile(path, res, part);
		}
		return new ExportResult(path, fmt, diff, tol, flag, text, text2, flag ? null : (failure ?? Messages.E403(diff)))
		{
			RoundTrip = rt,
			Reverified = flag2
		};
	}

	private static (ExportUnits units, string header) Prepare(PipelineResult res, ModelPart part, ExportUnits? units)
	{
		ExportUnits exportUnits = (units ?? ExportUnits.Meters).WithModel(res.Transform.Scale, res.Transform.Exaggeration);
		string item = $"Terrain Builder {res.Job.Plugin}\n{Credit.Line(res.Job.Verify.EffectiveAttribution())}\nLayer {part.LayerName}\nGeometry hash {part.Verification?.GeometryHash}\n{exportUnits.Stamp}";
		return (units: exportUnits, header: item);
	}

	public static ExportResult Export(PipelineResult res, ModelPart part, string path, string format, ExportUnits? units = null)
	{
		format = format.Trim().ToLowerInvariant();
		if (ExportFormats.IsRhinoRouted(format))
		{
			throw new TerraException(new Msg("E437", Severity.Block, "'" + format + "' is written by Rhino's own exporter, not by the built-in writers.", format, "Use the Rhino export (_Export) or the TerrainExport command with this format."));
		}
		if (LegacyOnly.Contains(format))
		{
			return ExportLegacy(res, part, path, format);
		}
		ExportFormat exportFormat = ExportFormats.Parse(format);
		if ((uint)(exportFormat - 15) <= 1u)
		{
			ExportResult exportResult = ExportLegacy(res, part, path, (exportFormat == ExportFormat.GeoTiff) ? "geotiff" : "geojson");
			exportResult.RoundTrip = new RoundTripError(format, path, new FileInfo(path).Length, 0, 0, double.NaN, 0.0, double.NaN, double.NaN, 0.0, 0.0, exportResult.ReimportMaxDiff, exportResult.Tolerance, UnitsStamped: true, "no units stamp in this format (EPSG:2154 georeference is embedded)", (exportFormat == ExportFormat.GeoTiff) ? "float32 raster copied exactly" : "decimal R-format, exact", exportResult.Passed, "raster/vector comparison");
			return exportResult;
		}
		(ExportUnits units, string header) tuple = Prepare(res, part, units);
		ExportUnits item = tuple.units;
		string item2 = tuple.header;
		MeshData m = new MeshData(part.Vertices, part.Triangles);
		if (part.Vertices.Any((double x) => !Compat.IsFinite(x)))
		{
			return Finish(res, part, path, format, double.PositiveInfinity, 0.0, null, new Msg("E403", Severity.Block, "Export check failed: the model contains non-finite coordinates (NaN or infinity).", part.LayerName, "Rebuild the model; nothing was marked as verified."));
		}
		MeshData meshData = MeshWeld.Scale(m, item.FromMeters);
		double num;
		if (!(part.Surface.ModeLabel == "ADAPTIVE"))
		{
			PointTinModel? pointModel = res.PointModel;
			if (pointModel == null || pointModel.Report.Thinning != PointThinning.Error)
			{
				num = 0.0;
				goto IL_021b;
			}
		}
		num = ((part.Surface.ModeLabel == "ADAPTIVE") ? part.EffectiveError : res.Job.Surface.MaxError);
		goto IL_021b;
		IL_021b:
		double heightTol = num + part.PrecisionTolerance;
		double num2 = 0.0;
		double[] vertices = meshData.Vertices;
		foreach (double value in vertices)
		{
			num2 = Math.Max(num2, Math.Abs(value));
		}
		double num3 = 0.0;
		string text = "decimal text written with round-trip (R) formatting or binary doubles: exact";
		if (item.FromMeters != 1.0 && num2 > 0.0)
		{
			num3 = num2 * 1E-15;
			text += $"; unit conversion to {item.Name} costs a few ulp of binary64 (stated slack {num3.ToString("G3", CultureInfo.InvariantCulture)} {item.Name})";
		}
		bool flag = res.Job.Surface.Mode == SurfaceMode.NurbsPatches;
		if (flag)
		{
			bool flag2 = (uint)(exportFormat - 10) <= 4u;
			flag = flag2;
		}
		if (flag)
		{
			return ExportNurbsPatches(res, part, path, exportFormat, item, item2);
		}
		switch (exportFormat)
		{
		case ExportFormat.Obj:
		{
			if (part.Atlas != null)
			{
				WriteAtlas(res, part, path, meshData, item2, null, ply: false);
				break;
			}
			if (part.Uv != null && part.TextureImage != null && File.Exists(part.TextureImage))
			{
				MeshFormats.WriteObjTextured(path, meshData, part.Uv, part.TextureImage, item2);
				break;
			}
			PartDataOps dataOps = part.DataOps;
			if (dataOps != null && (dataOps.FilledFace != null || dataOps.WaterFace != null))
			{
				MaskExport.WriteObjWithGroups(path, meshData, item2, dataOps.FilledFace, dataOps.WaterFace);
			}
			else
			{
				MeshFormats.WriteObj(path, meshData, item2);
			}
			break;
		}
		case ExportFormat.Ply:
			if (part.Atlas != null)
			{
				WriteAtlas(res, part, path, meshData, item2, (part.Colors.Length == 0) ? null : part.Colors, ply: true);
			}
			else
			{
				MeshFormats.WritePly(path, meshData, (part.Colors.Length == 0) ? null : part.Colors, item2);
			}
			break;
		case ExportFormat.PlyBinary:
			MeshFormats.WritePlyBinary(path, meshData, (part.Colors.Length == 0) ? null : part.Colors, item2);
			break;
		case ExportFormat.StlAscii:
			MeshFormats.WriteStlAscii(path, meshData, "terrain " + item.Stamp.Replace(';', ','));
			break;
		case ExportFormat.Stl:
			MeshFormats.WriteStlBinary(path, meshData, "Terrain Builder; " + item.Name + "; scale " + item.ModelScale.ToString("R", CultureInfo.InvariantCulture) + "; exag " + item.Exaggeration.ToString("R", CultureInfo.InvariantCulture));
			num3 = Math.Max(num3, num2 * 1.2E-07);
			text = "single precision (IEEE binary32, relative 2^-24 with margin 2x): vertex slack " + num3.ToString("G3", CultureInfo.InvariantCulture) + " " + item.Name;
			break;
		case ExportFormat.ThreeMf:
			ThreeMfFormat.Write(path, meshData, new ThreeMfOptions
			{
				Units = item,
				Title = part.LayerName,
				Copyright = Credit.WithLicence(res.Job.Verify.EffectiveAttribution()),
				Description = "Geometry hash " + part.Verification?.GeometryHash,
				VertexColorsArgb = ((part.Colors.Length == 0) ? null : part.Colors)
			});
			text = "full doubles are written; most 3MF consumers keep single precision (relative 6e-8), this check uses the plug-in's own reader and an independent lib3mf read in the tests";
			break;
		case ExportFormat.Fbx:
			FbxFormat.WriteBinary(path, meshData, new FbxOptions
			{
				Units = item,
				Name = ((part.ObjectName.Length > 0) ? part.ObjectName : part.Name),
				Comment = item2,
				VertexColorsArgb = ((part.Colors.Length == 0) ? null : part.Colors)
			});
			break;
		case ExportFormat.FbxAscii:
			FbxFormat.WriteAscii(path, meshData, new FbxOptions
			{
				Units = item,
				Name = ((part.ObjectName.Length > 0) ? part.ObjectName : part.Name),
				Comment = item2,
				VertexColorsArgb = ((part.Colors.Length == 0) ? null : part.Colors)
			});
			break;
		case ExportFormat.Dxf:
			MeshFormats.WriteDxf(path, meshData, "TERRAIN", item.DxfInsUnits);
			break;
		case ExportFormat.DxfAcis:
			DxfAcis.Write(path, meshData, item);
			break;
		case ExportFormat.Step:
		case ExportFormat.Step203:
		case ExportFormat.Step242:
		case ExportFormat.StepAdvanced:
			StepFormat.Write(path, meshData, new StepOptions
			{
				Schema = exportFormat switch
				{
					ExportFormat.Step242 => StepSchema.Ap242, 
					ExportFormat.Step203 => StepSchema.Ap203, 
					_ => StepSchema.Ap214, 
				},
				Style = ((exportFormat == ExportFormat.StepAdvanced) ? StepBrepStyle.AdvancedBrep : StepBrepStyle.FacetedBrep),
				Units = item,
				ProductName = ((part.ObjectName.Length > 0) ? part.ObjectName : part.Name),
				Description = Credit.Line(res.Job.Verify.EffectiveAttribution()) + "\nGeometry hash " + part.Verification?.GeometryHash
			});
			break;
		case ExportFormat.Iges:
			IgesFormat.WriteMesh(path, meshData, new IgesOptions
			{
				Units = item,
				Name = ((part.ObjectName.Length > 0) ? part.ObjectName : part.Name),
				Description = IgesCreditLines(res.Job.Verify.EffectiveAttribution()) + "\nGeometry hash " + part.Verification?.GeometryHash
			});
			break;
		default:
			throw new TerraException(FormatMessages.E434(format));
		}
		if (!ShouldReverify(res.Job.Verify, format))
		{
			RoundTripError rt = new RoundTripError(exportFormat.ToString(), path, new FileInfo(path).Length, part.Triangles.Length / 3, part.Triangles.Length / 3, 0.0, 0.0, double.NaN, double.NaN, 0.0, 0.0, 0.0, 0.0, UnitsStamped: true, "not re-imported", text, Passed: true, "NOT RE-VERIFIED: this format is not in Verify.ReverifyExports (and Verify.ReverifyAllBuiltIn is off); the file was written from the verified model but not read back.");
			return Finish(res, part, path, format, 0.0, 0.0, rt);
		}
		RoundTripError roundTripError = Measure(res, part, path, exportFormat, item, heightTol, num3 / item.FromMeters + part.PrecisionSlack, text);
		return Finish(res, part, path, format, roundTripError.MaxNodeDeviation, roundTripError.NodeTolerance, roundTripError);
	}

	/// <summary>
	/// The credit lines of an IGES description. A recorded credit is written as before ("Source credit: " + credit); with none recorded the
	/// "not recorded" text is written in lines of at most 72 characters (an IGES card holds 72, the rest would be cut).
	/// </summary>
	public static string IgesCreditLines(string attribution)
	{
		if (!string.IsNullOrWhiteSpace(attribution))
		{
			return "Source credit: " + attribution;
		}
		string[] words = ("Source credit: " + Credit.NotRecordedText).Split(' ');
		System.Text.StringBuilder sb = new System.Text.StringBuilder();
		int line = 0;
		foreach (string w in words)
		{
			if (line > 0 && line + 1 + w.Length > 72)
			{
				sb.Append('\n');
				line = 0;
			}
			if (line > 0)
			{
				sb.Append(' ');
				line++;
			}
			sb.Append(w);
			line += w.Length;
		}
		return sb.ToString();
	}

	public static bool ShouldReverify(VerifyOptions v, string format)
	{
		string format2 = format;
		format2 = format2.Trim().ToLowerInvariant();
		HashSet<string> tokens = v.ReverifyExports.Select((string t) => t.Trim().ToLowerInvariant()).ToHashSet();
		if (tokens.Contains("all") || tokens.Contains("*"))
		{
			return true;
		}
		if (!ExportFormats.IsRhinoRouted(format2) && v.ReverifyAllBuiltIn)
		{
			return true;
		}
		if (tokens.Contains(format2))
		{
			return true;
		}
		return Families.Any<KeyValuePair<string, string[]>>((KeyValuePair<string, string[]> f) => tokens.Contains(f.Key) && f.Value.Contains<string>(format2, StringComparer.OrdinalIgnoreCase));
	}

	public static RoundTripError Measure(PipelineResult res, ModelPart part, string path, ExportFormat kind, ExportUnits u, double heightTol, double vertexFileTolMeters, string precision)
	{
		long length = new FileInfo(path).Length;
		string text = "";
		bool flag = true;
		string text2 = "";
		MeshData back;
		try
		{
			ThreeMfModel threeMfModel = null;
			FbxModel fbxModel = null;
			StepModel stepModel = null;
			IgesModel igesModel = null;
			MeshData meshData;
			switch (kind)
			{
			case ExportFormat.Obj:
				meshData = MeshFormats.ReadObj(path);
				break;
			case ExportFormat.Ply:
			case ExportFormat.PlyBinary:
				meshData = MeshFormats.ReadPly(path);
				break;
			case ExportFormat.Stl:
			case ExportFormat.StlAscii:
				meshData = MeshFormats.ReadStl(path);
				break;
			case ExportFormat.Dxf:
				meshData = MeshFormats.ReadDxf(path);
				break;
			case ExportFormat.DxfAcis:
			{
				meshData = DxfAcis.Read(path, out DxfAcis.DxfInfo _, out SatReport _);
				break;
			}
			case ExportFormat.ThreeMf:
				meshData = (threeMfModel = ThreeMfFormat.Read(path)).Mesh;
				break;
			case ExportFormat.Fbx:
			case ExportFormat.FbxAscii:
				meshData = (fbxModel = FbxFormat.Read(path)).Mesh;
				break;
			case ExportFormat.Step:
			case ExportFormat.Step203:
			case ExportFormat.Step242:
			case ExportFormat.StepAdvanced:
				meshData = (stepModel = StepFormat.Read(path)).Mesh;
				break;
			case ExportFormat.Iges:
				meshData = (igesModel = IgesFormat.Read(path)).Mesh;
				break;
			default:
				throw new TerraException(FormatMessages.E434(kind.ToString()));
			}
			back = meshData;
			(bool ok, string detail) tuple = CheckUnits(kind, path, u, threeMfModel?.Report, fbxModel?.Report, stepModel?.Report, igesModel?.Report);
			flag = tuple.ok;
			text2 = tuple.detail;
			text = StructureNotes(kind, path, ref flag, threeMfModel?.Report, fbxModel?.Report, stepModel?.Report, igesModel?.Report);
		}
		catch (TerraException ex)
		{
			return Failed(kind, path, length, part, precision, ex.Msg.Text + " " + ex.Msg.Evidence);
		}
		catch (Exception ex2) when (((ex2 is IOException || ex2 is FormatException || ex2 is InvalidDataException || ex2 is IndexOutOfRangeException || ex2 is ArgumentException || ex2 is KeyNotFoundException || ex2 is InvalidOperationException || ex2 is XmlException) ? 1 : 0) != 0)
		{
			return Failed(kind, path, length, part, precision, ex2.GetType().Name + ": " + ex2.Message);
		}
		return MeasureMesh(res, part, kind.ToString(), path, length, back, u, heightTol, vertexFileTolMeters, precision, flag, text2, text);
	}

	public static RoundTripError MeasureMesh(PipelineResult res, ModelPart part, string formatName, string path, long bytes, MeshData back, ExportUnits u, double heightTol, double vertexFileTolMeters, string precision, bool unitsOk, string unitsDetail, string note = "")
	{
		return ReimportVerifier.Measure(ReimportModel.Of(res, part), formatName, path, bytes, back, u, heightTol, vertexFileTolMeters, precision, unitsOk, unitsDetail, note);
	}

	private static RoundTripError Failed(ExportFormat kind, string path, long bytes, ModelPart part, string precision, string why)
	{
		return new RoundTripError(kind.ToString(), path, bytes, part.Triangles.Length / 3, 0, double.PositiveInfinity, 0.0, double.NaN, double.NaN, double.PositiveInfinity, 0.0, double.PositiveInfinity, 0.0, UnitsStamped: false, "", precision, Passed: false, "The written file could not be read back: " + why);
	}

	private static string StructureNotes(ExportFormat kind, string path, ref bool ok, ThreeMfReport? m3, FbxReport? fb, StepReport? st, IgesReport? ig)
	{
		switch (kind)
		{
		case ExportFormat.DxfAcis:
		{
			DxfAcis.DxfInfo dxfInfo = DxfAcis.Inspect(path);
			SatModel satModel = AcisSat.Read(dxfInfo.SatLines);
			if (!satModel.Report.Valid || dxfInfo.Errors.Count > 0)
			{
				ok = false;
			}
			return $"ACIS: {satModel.Report.Faces} faces, {satModel.Report.Edges} edges, {satModel.Report.Vertices} vertices, Euler {satModel.Report.Euler}; {string.Join("; ", dxfInfo.Errors.Concat(satModel.Report.Errors))}";
		}
		case ExportFormat.ThreeMf:
			if (!m3.Valid)
			{
				ok = false;
			}
			return string.Join("; ", m3.Errors);
		case ExportFormat.Fbx:
		case ExportFormat.FbxAscii:
			if (!fb.Valid)
			{
				ok = false;
			}
			return string.Join("; ", fb.Errors);
		case ExportFormat.Step:
		case ExportFormat.Step203:
		case ExportFormat.Step242:
		case ExportFormat.StepAdvanced:
			if (!st.Valid)
			{
				ok = false;
			}
			return $"STEP {st.Schema}: {st.Entities} entities, {st.Faces} faces; {string.Join("; ", st.Errors)}";
		case ExportFormat.Iges:
			if (!ig.Valid)
			{
				ok = false;
			}
			return $"IGES: {ig.Entities} entities, S{ig.StartLines} G{ig.GlobalLines} D{ig.DirectoryLines} P{ig.ParameterLines}; {string.Join("; ", ig.Errors)}";
		default:
			return "";
		}
	}

	private static (bool ok, string detail) CheckUnits(ExportFormat kind, string path, ExportUnits u, ThreeMfReport? m3, FbxReport? fb, StepReport? st, IgesReport? ig)
	{
		ExportUnits u2 = u;
		switch (kind)
		{
		case ExportFormat.Obj:
		{
			bool num3 = File.ReadLines(path).Take(12).ToList()
				.Any((string l) => l.StartsWith("# Units: " + u2.Name + " "));
			return (ok: num3, detail: num3 ? "OBJ header comment" : "unit comment missing");
		}
		case ExportFormat.Ply:
		case ExportFormat.PlyBinary:
		{
			bool num4 = MeshFormats.ReadPlyComments(path).Any((string l) => l.StartsWith("Units: " + u2.Name + " "));
			return (ok: num4, detail: num4 ? "PLY comment" : "unit comment missing");
		}
		case ExportFormat.StlAscii:
		{
			bool num = File.ReadLines(path).First().Contains("Units: " + u2.Name + " ");
			return (ok: num, detail: num ? "ASCII STL solid name" : "unit stamp missing");
		}
		case ExportFormat.Stl:
		{
			byte[] array = new byte[80];
			using FileStream fileStream = File.OpenRead(path);
			fileStream.Read(array, 0, 80);
			string text = Encoding.ASCII.GetString(array).TrimEnd('\0', ' ');
			int num2;
			object item;
			if (text.Contains("; " + u2.Name + ";"))
			{
				num2 = ((!text.StartsWith("solid")) ? 1 : 0);
				if (num2 != 0)
				{
					item = "binary STL 80-byte header";
					goto IL_016f;
				}
			}
			else
			{
				num2 = 0;
			}
			item = "header lacks unit stamp";
			goto IL_016f;
			IL_016f:
			return (ok: (byte)num2 != 0, detail: (string)item);
		}
		case ExportFormat.Dxf:
		{
			List<(int, string)> list = DxfAcis.ReadPairs(path);
			int num5 = list.FindIndex(((int code, string value) x) => x.code == 9 && x.value == "$INSUNITS");
			return (ok: num5 >= 0 && list[num5 + 1].Item2.Trim() == u2.DxfInsUnits.ToString(CultureInfo.InvariantCulture), detail: "$INSUNITS " + ((num5 >= 0) ? list[num5 + 1].Item2.Trim() : "missing"));
		}
		case ExportFormat.DxfAcis:
		{
			DxfAcis.DxfInfo dxfInfo = DxfAcis.Inspect(path);
			return (ok: dxfInfo.InsUnits == u2.DxfInsUnits, detail: $"$INSUNITS {dxfInfo.InsUnits}");
		}
		case ExportFormat.ThreeMf:
		{
			string value;
			return (ok: m3.Unit == u2.ThreeMfUnit && m3.Metadata.TryGetValue("TerrainBuilder:ModelScale", out value) && double.Parse(value, CultureInfo.InvariantCulture) == u2.ModelScale, detail: "unit=\"" + m3.Unit + "\"");
		}
		case ExportFormat.Fbx:
		case ExportFormat.FbxAscii:
			return (ok: Near(fb.UnitScaleFactor, u2.FbxUnitScaleFactor), detail: System.FormattableString.Invariant($"UnitScaleFactor {fb.UnitScaleFactor:R}"));
		case ExportFormat.Step:
		case ExportFormat.Step203:
		case ExportFormat.Step242:
		case ExportFormat.StepAdvanced:
			return (ok: Near(st.MetersPerUnit, u2.MetersPerUnit), detail: "SI/conversion unit " + st.UnitName);
		case ExportFormat.Iges:
			return (ok: ig.UnitFlag == u2.IgesUnitFlag, detail: $"IGES unit flag {ig.UnitFlag} ({ig.UnitName})");
		default:
			return (ok: true, detail: "");
		}
		static bool Near(double a, double b)
		{
			return Math.Abs(a - b) <= 1E-12 * Math.Max(1.0, Math.Abs(b));
		}
	}

	public static NurbsPatchSet BuildNurbsPatches(PipelineResult res, ModelPart part, ExportUnits u)
	{
		GridInfo info = res.Source.Info;
		GridWindow gridWindow = part.Aoi.NodeWindow(info).Intersect(info.Full);
		float[] array = new float[gridWindow.Count];
		res.Source.Read(gridWindow, array);
		bool[] array2 = part.Aoi.NodeMask(info, gridWindow);
		int block = Math.Max(3, res.Job.Surface.NurbsBlock);
		int degree = Math.Max(1, res.Job.Surface.NurbsDegree);
		int overlap = res.Job.Surface.NurbsOverlap;
		if (overlap < 1 || overlap > 8 || overlap > block - 2)
		{
			throw new TerraException(ShellMessages.E233(overlap, block));
		}
		Func<int, List<(int, int)>> func = (int n) => NurbsLayout.Ranges(n, block, overlap);
		List<NurbsSurfaceData> list = new List<NurbsSurfaceData>();
		List<double[]> list2 = new List<double[]>();
		int num = 0;
		long num2 = 0L;
		int num3 = 0;
		foreach (var (num4, num5) in func(gridWindow.Rows))
		{
			foreach (var item5 in func(gridWindow.Cols))
			{
				int item = item5.Item1;
				int num6 = item5.Item2 - item + 1;
				int num7 = num5 - num4 + 1;
				double[] array3 = new double[3 * num6 * num7];
				bool flag = false;
				for (int i = 0; i < num6; i++)
				{
					if (flag)
					{
						break;
					}
					for (int j = 0; j < num7; j++)
					{
						int num8 = item + i;
						int num9 = num5 - j;
						int num10 = num9 * gridWindow.Cols + num8;
						float num11 = array[num10];
						if (num11 == info.NoData || float.IsNaN(num11) || (array2 != null && !array2[num10]))
						{
							flag = true;
							break;
						}
						(double X, double Y, double Z) tuple2 = res.Transform.Apply(info.X(gridWindow.Col0 + num8), info.Y(gridWindow.Row0 + num9), num11);
						double item2 = tuple2.X;
						double item3 = tuple2.Y;
						double item4 = tuple2.Z;
						int num12 = 3 * (i * num7 + j);
						array3[num12] = item2 * u.FromMeters;
						array3[num12 + 1] = item3 * u.FromMeters;
						array3[num12 + 2] = item4 * u.FromMeters;
					}
				}
				if (flag)
				{
					num++;
					continue;
				}
				num3++;
				list.Add(NurbsGrid.Interpolate(array3, num6, num7, degree, $"P{num3}"));
				list2.Add(array3);
				num2 += (long)num6 * (long)num7;
			}
		}
		return new NurbsPatchSet(list, list2, num, num2);
	}

	private static ExportResult ExportNurbsPatches(PipelineResult res, ModelPart part, string path, ExportFormat kind, ExportUnits u, string header)
	{
		NurbsPatchSet nurbsPatchSet = BuildNurbsPatches(res, part, u);
		if (nurbsPatchSet.Surfaces.Count == 0)
		{
			throw new TerraException(new Msg("E438", Severity.Block, "No NURBS patch could be built: every block contains nodata or lies outside the area.", part.LayerName, "Fill the nodata (Nodata step) or export a mesh or solid format."));
		}
		if (kind == ExportFormat.Iges)
		{
			IgesFormat.WriteSurfaces(path, nurbsPatchSet.Surfaces, new IgesOptions
			{
				Units = u,
				Name = ((part.ObjectName.Length > 0) ? part.ObjectName : part.Name),
				Description = header
			});
		}
		else
		{
			StepFormat.WriteSurfaces(path, nurbsPatchSet.Surfaces, new StepOptions
			{
				Schema = kind switch
				{
					ExportFormat.Step242 => StepSchema.Ap242, 
					ExportFormat.Step203 => StepSchema.Ap203, 
					_ => StepSchema.Ap214, 
				},
				Units = u,
				ProductName = ((part.ObjectName.Length > 0) ? part.ObjectName : part.Name),
				Description = header
			});
		}
		IReadOnlyList<NurbsSurfaceData> readOnlyList2;
		if (kind != ExportFormat.Iges)
		{
			IReadOnlyList<NurbsSurfaceData> readOnlyList = StepFormat.ReadSurfaces(path);
			readOnlyList2 = readOnlyList;
		}
		else
		{
			readOnlyList2 = IgesFormat.Read(path).Surfaces;
		}
		IReadOnlyList<NurbsSurfaceData> readOnlyList3 = readOnlyList2;
		double num = ((readOnlyList3.Count == nurbsPatchSet.Surfaces.Count) ? 0.0 : double.PositiveInfinity);
		long num2 = 0L;
		for (int i = 0; i < Math.Min(readOnlyList3.Count, nurbsPatchSet.NodeGrids.Count); i++)
		{
			double[] array = nurbsPatchSet.NodeGrids[i];
			NurbsSurfaceData nurbsSurfaceData = readOnlyList3[i];
			int countU = nurbsSurfaceData.CountU;
			int countV = nurbsSurfaceData.CountV;
			(double[] u, double[] v) tuple = NurbsGrid.NodeParameters(array, countU, countV);
			double[] item = tuple.u;
			double[] item2 = tuple.v;
			for (int j = 0; j < countU; j++)
			{
				for (int k = 0; k < countV; k++)
				{
					(double, double, double) tuple2 = NurbsGrid.Evaluate(nurbsSurfaceData, item[j], item2[k]);
					int num3 = 3 * (j * countV + k);
					num = Math.Max(num, Math.Sqrt(Math.Pow(tuple2.Item1 - array[num3], 2.0) + Math.Pow(tuple2.Item2 - array[num3 + 1], 2.0) + Math.Pow(tuple2.Item3 - array[num3 + 2], 2.0)) / u.FromMeters);
					num2++;
				}
			}
		}
		bool flag;
		string unitsDetail;
		if (kind == ExportFormat.Iges)
		{
			(flag, unitsDetail) = CheckUnits(ExportFormat.Iges, path, u, null, null, null, IgesFormat.Read(path).Report);
		}
		else
		{
			(flag, unitsDetail) = CheckUnits(ExportFormat.Step, path, u, null, null, StepFormat.Read(path).Report, null);
		}
		double num4 = 0.0;
		foreach (double[] nodeGrid in nurbsPatchSet.NodeGrids)
		{
			foreach (double value in nodeGrid)
			{
				num4 = Math.Max(num4, Math.Abs(value));
			}
		}
		double num5 = 1E-09 * Math.Max(1.0, num4 / u.FromMeters);
		bool flag2 = nurbsPatchSet.SkippedForNodata == 0;
		RoundTripError rt = new RoundTripError(kind.ToString() + " (NURBS patches)", path, new FileInfo(path).Length, 0, 0, num, num5, double.NaN, double.NaN, 0.0, 0.0, num, num5, flag, unitsDetail, "B-spline surfaces interpolate the exact source nodes (global interpolation, degree " + res.Job.Surface.NurbsDegree + "); error = distance of the re-read surface from the node at " + num2 + " nodes", num <= num5 && flag && flag2, $"{nurbsPatchSet.Surfaces.Count} patches, {nurbsPatchSet.Nodes} nodes, {nurbsPatchSet.SkippedForNodata} block(s) skipped because they contain nodata" + (flag2 ? "" : ": THE FILE COVERS ONLY PART OF THE AREA"));
		return Finish(res, part, path, (kind == ExportFormat.Iges) ? "iges" : "step", num, num5, rt, flag2 ? null : FormatMessages.E440(nurbsPatchSet.SkippedForNodata, nurbsPatchSet.Surfaces.Count + nurbsPatchSet.SkippedForNodata));
	}

	public static List<ExportResult> ExportMany(PipelineResult res, string dir, IEnumerable<string> formats, ExportUnits? units = null)
	{
		Directory.CreateDirectory(dir);
		List<ExportResult> list = new List<ExportResult>();
		foreach (string format in formats)
		{
			ExportFormat exportFormat = ExportFormats.Parse(format);
			foreach (ModelPart part in res.Parts)
			{
				string text = exportFormat switch
				{
					ExportFormat.StlAscii => "_ascii", 
					ExportFormat.PlyBinary => "_bin", 
					ExportFormat.FbxAscii => "_ascii", 
					ExportFormat.DxfAcis => "_acis", 
					ExportFormat.Step203 => "_ap203", 
					ExportFormat.Step242 => "_ap242", 
					ExportFormat.StepAdvanced => "_adv", 
					_ => "", 
				};
				string text2 = Path.Combine(dir, part.Name + text + "." + ExportFormats.Extension(exportFormat));
				try
				{
					list.Add(Export(res, part, text2, format, units));
				}
				catch (TerraException ex)
				{
					list.Add(new ExportResult(text2, format, double.NaN, 0.0, Passed: false, "", "", ex.Msg)
					{
						RoundTrip = new RoundTripError(exportFormat.ToString(), text2, 0L, part.Triangles.Length / 3, 0, double.NaN, 0.0, double.NaN, double.NaN, double.NaN, 0.0, double.NaN, 0.0, UnitsStamped: false, "", "", Passed: false, "SKIPPED: " + ex.Msg.Text)
					});
				}
			}
		}
		return list;
	}
}
