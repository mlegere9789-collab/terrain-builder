using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;
using Rhino.Runtime;
using Terra.Core;
using Terra.Geodesy;
using Terra.Pipeline;
using Terra.Style;
using Terra.Verify;

namespace Terra.RhinoBuild;

public static class RhinoBuilders
{
	public sealed record BuildOutput(List<Guid> Ids, bool DoublePrecision, string Notes);

	public sealed record NativePart(GeometryBase Geometry, Brep? AlsoBrep, string BrepNote, bool DoublePrecision, string? TextureFile, bool UvOverridden, IReadOnlyList<string> Log, string? GeometrySignature = null, string? AlsoBrepSignature = null)
	{
		public void DisposeGeometry()
		{
			try
			{
				((CommonObject)Geometry).Dispose();
				Brep? alsoBrep = AlsoBrep;
				if (alsoBrep != null)
				{
					((CommonObject)alsoBrep).Dispose();
				}
			}
			catch (Exception)
			{
			}
		}
	}

	public const string KeyJob = "Terra.JobId";

	public const string KeyHash = "Terra.GeometryHash";

	public const string KeyStatus = "Terra.Verification";

	public const string KeyMode = "Terra.Mode";

	public const string KeyError = "Terra.MaxError";

	public const string KeyExag = "Terra.Exaggeration";

	public const string KeySources = "Terra.SourceHashes";

	public const string KeyPart = "Terra.Part";

	public const string KeyKind = "Terra.Kind";

	public const string KeyAttribution = "Terra.Attribution";

	public const string KeyRule = "Terra.DiagonalRule";

	public const string KeyPrecision = "Terra.MeshPrecision";

	public const string KeyHashF32 = "Terra.GeometryHashF32";

	public const string KeyTopTriangles = "Terra.TopTriangles";

	[ThreadStatic]
	private static LayerTree? _tree;

	[ThreadStatic]
	private static MaterialScheme? _mats;

	public const string KeyHistory = "Terra.History";

	public const string KeyBrepSig = "Terra.BrepSignature";

	public const string KeyTransform = "Terra.Transform";

	[ThreadStatic]
	public static Dictionary<Guid, bool>? EditCache;

	[ThreadStatic]
	private static HashSet<int>? _oldLayersSet;

	private static LayerTree Tree => _tree ?? LayerTree.Standard;

	private static MaterialScheme Mats => _mats ?? (_mats = MaterialScheme.Preset("Standard"));

	private static HashSet<int> _oldLayers => _oldLayersSet ?? (_oldLayersSet = new HashSet<int>());

	public static Mesh ToMesh(ModelPart p, out bool doublePrecision, double[]? uvOverride = null, bool wantDouble = true)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Expected O, but got Unknown
		Mesh val = new Mesh();
		try
		{
			val.Vertices.UseDoublePrecisionVertices = wantDouble;
		}
		catch
		{
		}
		doublePrecision = val.Vertices.UseDoublePrecisionVertices;
		int num = p.Vertices.Length / 3;
		val.Vertices.Capacity = num;
		for (int i = 0; i < num; i++)
		{
			val.Vertices.Add(p.Vertices[3 * i], p.Vertices[3 * i + 1], p.Vertices[3 * i + 2]);
		}
		for (int j = 0; j < p.Triangles.Length; j += 3)
		{
			val.Faces.AddFace(p.Triangles[j], p.Triangles[j + 1], p.Triangles[j + 2]);
		}
		if (p.Colors.Length == num)
		{
			int[] colors = p.Colors;
			foreach (int argb in colors)
			{
				val.VertexColors.Add(Color.FromArgb(argb));
			}
		}
		double[] array = uvOverride ?? p.Uv;
		if (array != null && array.Length == num * 2)
		{
			for (int l = 0; l < num; l++)
			{
				val.TextureCoordinates.Add((float)array[2 * l], (float)array[2 * l + 1]);
			}
		}
		val.Normals.ComputeNormals();
		return val;
	}

	public static int EnsureLayer(RhinoDoc doc, string fullPath, Color color)
	{
		//IL_006a: Unknown result type (might be due to invalid IL or missing references)
		//IL_006f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0079: Unknown result type (might be due to invalid IL or missing references)
		//IL_0092: Expected O, but got Unknown
		int num = doc.Layers.FindByFullPath(fullPath, -1);
		if (num >= 0)
		{
			return num;
		}
		string[] array = fullPath.Split(new string[1] { "::" }, StringSplitOptions.RemoveEmptyEntries);
		Layer val = null;
		string text = "";
		for (int i = 0; i < array.Length; i++)
		{
			text = ((i == 0) ? array[0] : (text + "::" + array[i]));
			int num2 = doc.Layers.FindByFullPath(text, -1);
			if (num2 < 0)
			{
				Layer val2 = new Layer
				{
					Name = array[i],
					Color = ((i == array.Length - 1) ? color : Color.Gray)
				};
				if (val != (Layer)null)
				{
					val2.ParentLayerId = ((ModelComponent)val).Id;
				}
				LayerRole? layerRole = ((i == array.Length - 1) ? RoleOfPath(text) : null);
				if (layerRole.HasValue)
				{
					LayerRole valueOrDefault = layerRole.GetValueOrDefault();
					LayerSpec layerSpec = Tree.Get(valueOrDefault);
					val2.PlotWeight = layerSpec.PlotWidth;
					val2.Color = Html(layerSpec.Color, val2.Color);
					int num3 = MaterialFor(doc, valueOrDefault);
					if (num3 >= 0)
					{
						val2.RenderMaterialIndex = num3;
					}
				}
				num2 = doc.Layers.Add(val2);
			}
			val = doc.Layers[num2];
		}
		int num4 = doc.Layers.FindByFullPath(fullPath, -1);
		if (num4 < 0)
		{
			return doc.Layers.CurrentLayerIndex;
		}
		return num4;
	}

	public static void UseStyle(StyleOptions style)
	{
		try
		{
			_tree = LayerTree.For(style);
			_mats = MaterialScheme.For(style);
		}
		catch (TerraException)
		{
			_tree = LayerTree.Standard;
			_mats = MaterialScheme.Preset("Standard", style);
		}
	}

	public static LayerRole? RoleOfPath(string fullPath)
	{
		int num = fullPath.IndexOf("::EXAG", StringComparison.Ordinal);
		string b = ((num >= 0) ? fullPath.Substring(0, num) : fullPath);
		foreach (LayerSpec layer in Tree.Layers)
		{
			if (string.Equals(layer.Path, b, StringComparison.OrdinalIgnoreCase))
			{
				return layer.RoleEnum;
			}
		}
		return null;
	}

	private static Color Html(string hex, Color fallback)
	{
		try
		{
			return ColorTranslator.FromHtml(hex);
		}
		catch (Exception)
		{
			return fallback;
		}
	}

	public static int MaterialFor(RhinoDoc doc, LayerRole role)
	{
		MaterialSpec materialSpec = Mats.For(role);
		if (materialSpec == null)
		{
			return -1;
		}
		return EnsureMaterial(doc, materialSpec.Name, Html(materialSpec.Color, Color.Gray), materialSpec.Shine, materialSpec.Transparency);
	}

	public static void ApplyLayerStyle(RhinoDoc doc, int layerIndex, LayerRole role, bool colour = false)
	{
		if (layerIndex < 0 || layerIndex >= ((CommonComponentTable<Layer>)(object)doc.Layers).Count)
		{
			return;
		}
		LayerSpec layerSpec = Tree.Get(role);
		Layer val = doc.Layers[layerIndex];
		bool flag = false;
		if (Math.Abs(val.PlotWeight - layerSpec.PlotWidth) > 1E-09)
		{
			val.PlotWeight = layerSpec.PlotWidth;
			flag = true;
		}
		if (colour)
		{
			Color color = Html(layerSpec.Color, val.Color);
			if (val.Color != color)
			{
				val.Color = color;
				flag = true;
			}
		}
		int num = MaterialFor(doc, role);
		if (num >= 0 && val.RenderMaterialIndex != num)
		{
			val.RenderMaterialIndex = num;
			flag = true;
		}
		if (flag)
		{
			doc.Layers.Modify(val, layerIndex, true);
		}
	}

	public static string ExagLayer(string layer, double exaggeration)
	{
		if (exaggeration != 1.0 && !(exaggeration <= 0.0) && !layer.Contains("EXAG", StringComparison.Ordinal))
		{
			return layer + "::EXAG " + exaggeration.ToString("0.###", CultureInfo.InvariantCulture);
		}
		return layer;
	}

	public static int EnsureMaterial(RhinoDoc doc, string name, Color diffuse, double shine = 0.0, double transparency = 0.0)
	{
		//IL_0044: Unknown result type (might be due to invalid IL or missing references)
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_0057: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Unknown result type (might be due to invalid IL or missing references)
		//IL_006d: Expected O, but got Unknown
		for (int i = 0; i < ((CommonComponentTable<Material>)(object)doc.Materials).Count; i++)
		{
			if (!((ModelComponent)doc.Materials[i]).IsDeleted && ((ModelComponent)doc.Materials[i]).Name == name)
			{
				return i;
			}
		}
		Material val = new Material
		{
			Name = name,
			DiffuseColor = diffuse,
			Shine = shine * Material.MaxShine,
			Transparency = transparency
		};
		return doc.Materials.Add(val);
	}

	public static NativePart ConvertPart(PipelineResult res, ModelPart part, OutputType output, string jobId, string texDir, bool docSaved, Action<string>? check = null)
	{
		//IL_03ed: Unknown result type (might be due to invalid IL or missing references)
		//IL_03f2: Unknown result type (might be due to invalid IL or missing references)
		//IL_03f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_03fb: Unknown result type (might be due to invalid IL or missing references)
		//IL_040d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0412: Unknown result type (might be due to invalid IL or missing references)
		//IL_0438: Unknown result type (might be due to invalid IL or missing references)
		//IL_043d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0463: Unknown result type (might be due to invalid IL or missing references)
		//IL_0468: Unknown result type (might be due to invalid IL or missing references)
		List<string> list = new List<string>();
		string text = part.TextureImage;
		double[] array = null;
		if (text == null)
		{
			TextureSet atlas = part.Atlas;
			if (atlas != null)
			{
				List<TextureTile> tiles = atlas.Tiles;
				if (tiles != null && tiles.Count == 1 && res.Job.Texture.ExportUv && part.DataOps?.MeshQuality == null)
				{
					check?.Invoke("photo texture");
					text = Path.Combine(texDir, $"terrain-texture-{jobId}-{part.Name}{atlas.FileExtension}");
					if (!docSaved)
					{
						list.Add("The document is not saved yet: the photo texture was written to the temporary folder. Save the model, then rebuild (TerrainUpdate) so the texture file sits next to it.");
					}
					File.WriteAllBytes(text, atlas.TileBytes(0));
					int num = part.Vertices.Length / 3;
					array = new double[2 * num];
					TextureTile textureTile = atlas.Tiles[0];
					for (int i = 0; i < num; i++)
					{
						var (x, y, _) = res.Transform.Invert(part.Vertices[3 * i], part.Vertices[3 * i + 1], 0.0);
						var (num2, num3) = textureTile.Uv(x, y);
						array[2 * i] = num2;
						array[2 * i + 1] = num3;
					}
				}
			}
		}
		check?.Invoke("mesh");
		bool doublePrecision;
		Mesh val = ToMesh(part, out doublePrecision, array, res.Job.Surface.MeshPrecision == MeshPrecision.Double);
		if (!doublePrecision && res.Job.Surface.MeshPrecision == MeshPrecision.Double)
		{
			list.Add("Rhino did not keep double-precision vertices: coordinates are rounded to single precision (open item R-02) and this is recorded on the object.");
		}
		GeometryBase val2 = (GeometryBase)(object)val;
		string brepNote = "";
		Brep val3 = null;
		bool flag = output == OutputType.Auto && part.Triangles.Length / 3 <= Math.Max(1, res.Job.Solid.AutoBrepMaxFaces);
		Brep val4;
		bool flag2;
		double num4;
		double num5;
		int num7;
		if (output == OutputType.Brep || output == OutputType.Both || flag)
		{
			check?.Invoke("Brep");
			val4 = Brep.CreateFromMesh(val, false);
			if (val4 != null)
			{
				check?.Invoke("Brep checks");
				flag2 = ((CommonObject)val4).IsValid && (!part.IsSolid || val4.IsSolid);
				num4 = double.NaN;
				num5 = double.NaN;
				if (flag2 && part.IsSolid)
				{
					SolidMeasures solidMeasures = part.Verification?.IndependentMeasures;
					check?.Invoke("Brep volume");
					VolumeMassProperties val5 = VolumeMassProperties.Compute(val4);
					check?.Invoke("Brep area");
					AreaMassProperties val6 = AreaMassProperties.Compute(val4);
					num4 = ((val5 != null) ? val5.Volume : double.NaN);
					num5 = solidMeasures?.Volume ?? double.NaN;
					flag2 = Compat.IsFinite(num4) && Compat.IsFinite(num5) && Math.Abs(num4 - num5) <= 1E-06 * Math.Max(1E-12, Math.Abs(num5));
					if (flag2 && solidMeasures != null && val6 != null)
					{
						flag2 = Math.Abs(val6.Area - solidMeasures.Area) <= 1E-06 * Math.Max(1E-12, Math.Abs(solidMeasures.Area));
					}
					if (flag2 && solidMeasures != null && val5 != null)
					{
						BoundingBox boundingBox = ((GeometryBase)val4).GetBoundingBox(true);
						Vector3d diagonal = boundingBox.Diagonal;
						double num6 = Math.Max(1E-09, diagonal.Length);
						Point3d centroid = val5.Centroid;
						if (Math.Abs(centroid.X - solidMeasures.Cx) <= 1E-06 * num6)
						{
							centroid = val5.Centroid;
							if (Math.Abs(centroid.Y - solidMeasures.Cy) <= 1E-06 * num6)
							{
								centroid = val5.Centroid;
								num7 = ((Math.Abs(centroid.Z - solidMeasures.Cz) <= 1E-06 * num6) ? 1 : 0);
								goto IL_0492;
							}
						}
						num7 = 0;
						goto IL_0492;
					}
					goto IL_0494;
				}
				goto IL_04bb;
			}
			list.Add(part.Name + ": Brep.CreateFromMesh failed; the mesh was kept.");
		}
		goto IL_0591;
		IL_0492:
		flag2 = (byte)num7 != 0;
		goto IL_0494;
		IL_0494:
		if (part.Verification == null)
		{
			flag2 = false;
			list.Add(part.Name + ": no verification to compare the Brep with (Verify.AfterBuild is off); the mesh was kept.");
		}
		goto IL_04bb;
		IL_0591:
		string geometrySignature = null;
		string alsoBrepSignature = null;
		Brep val7 = (Brep)(object)((val2 is Brep) ? val2 : null);
		if (val7 != null)
		{
			check?.Invoke("Brep signature");
			geometrySignature = BrepSignature(val7);
		}
		if (val3 != null)
		{
			check?.Invoke("Brep signature");
			alsoBrepSignature = BrepSignature(val3);
		}
		return new NativePart(val2, val3, brepNote, doublePrecision, text, array != null, list, geometrySignature, alsoBrepSignature);
		IL_04bb:
		if (flag2)
		{
			brepNote = (part.IsSolid ? System.FormattableString.Invariant($"Brep checked: valid, solid, volume {num4:R} against {num5:R}") : "Brep checked: valid");
			if (output == OutputType.Both || flag)
			{
				val3 = val4;
			}
			else
			{
				val2 = (GeometryBase)(object)val4;
				((CommonObject)val).Dispose(); // the Brep replaces the mesh: the mesh is not used again (AUD-2 m-9)
			}
		}
		else
		{
			list.Add($"{part.Name}: the Brep is not valid, not solid or its volume differs from the verified mesh; the verified mesh was kept instead (IsValid={((CommonObject)val4).IsValid}, IsSolid={val4.IsSolid}).");
			((CommonObject)val4).Dispose(); // the rejected Brep
		}
		goto IL_0591;
	}

	public static Dictionary<string, NativePart> ConvertAll(PipelineResult res, string jobId, OutputType output, string texDir, bool docSaved, ISet<string>? skip, Action<string, int, int> step)
	{
		ISet<string> skip2 = skip;
		Action<string, int, int> step2 = step;
		Dictionary<string, NativePart> dictionary = new Dictionary<string, NativePart>(StringComparer.Ordinal);
		List<ModelPart> todo = res.Parts.Where((ModelPart p) => skip2 == null || !skip2.Contains(p.Name)).ToList();
		int num = 0;
		foreach (ModelPart part in todo)
		{
			int kk;
			num = (kk = num + 1);
			dictionary[part.Name] = ConvertPart(res, part, output, jobId, texDir, docSaved, delegate(string what)
			{
				step2(part.Name + ": " + what, kk, todo.Count);
			});
		}
		return dictionary;
	}

	public static BuildOutput AddToDocument(RhinoDoc doc, PipelineResult res, string jobId, OutputType output, bool contours, Action<string>? notes = null, Func<ModelPart, HistoryRecord?>? history = null, ISet<string>? keepParts = null, IReadOnlyDictionary<string, NativePart>? precomputed = null)
	{
		//IL_0250: Unknown result type (might be due to invalid IL or missing references)
		//IL_0255: Unknown result type (might be due to invalid IL or missing references)
		//IL_0262: Unknown result type (might be due to invalid IL or missing references)
		//IL_026a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0272: Unknown result type (might be due to invalid IL or missing references)
		//IL_0289: Expected O, but got Unknown
		//IL_01f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fb: Unknown result type (might be due to invalid IL or missing references)
		//IL_0203: Unknown result type (might be due to invalid IL or missing references)
		//IL_0210: Expected O, but got Unknown
		List<Guid> list = new List<Guid>();
		bool flag = false;
		List<string> list2 = new List<string>();
		List<(GeometryBase, ObjectAttributes, HistoryRecord)> list3 = new List<(GeometryBase, ObjectAttributes, HistoryRecord)>();
		UseStyle(res.Job.Style);
		int num = MaterialFor(doc, LayerRole.Terrain);
		MaterialFor(doc, LayerRole.Base);
		MaterialFor(doc, LayerRole.Water);
		foreach (ModelPart part in res.Parts)
		{
			if (keepParts != null && keepParts.Contains(part.Name))
			{
				continue;
			}
			NativePart value;
			NativePart nativePart = ((precomputed != null && precomputed.TryGetValue(part.Name, out value)) ? value : ConvertPart(res, part, output, jobId, string.IsNullOrEmpty(doc.Path) ? Path.GetTempPath() : (Path.GetDirectoryName(doc.Path) ?? Path.GetTempPath()), !string.IsNullOrEmpty(doc.Path)));
			flag = nativePart.DoublePrecision;
			foreach (string item4 in nativePart.Log)
			{
				list2.Add(item4);
			}
			GeometryBase geometry = nativePart.Geometry;
			string brepNote = nativePart.BrepNote;
			Brep alsoBrep = nativePart.AlsoBrep;
			string textureFile = nativePart.TextureFile;
			double[] array = (nativePart.UvOverridden ? Array.Empty<double>() : null);
			int num2 = ((num >= 0) ? num : 0);
			if ((part.Uv != null || array != null) && textureFile != null && File.Exists(textureFile) && res.Job.Texture.ExportUv)
			{
				string text = "Terrain photo " + Path.GetFileNameWithoutExtension(textureFile);
				int num3 = -1;
				for (int i = 0; i < ((CommonComponentTable<Material>)(object)doc.Materials).Count; i++)
				{
					if (!((ModelComponent)doc.Materials[i]).IsDeleted && ((ModelComponent)doc.Materials[i]).Name == text)
					{
						num3 = i;
					}
				}
				if (num3 >= 0)
				{
					num2 = num3;
				}
				else
				{
					Material val = new Material
					{
						Name = text,
						DiffuseColor = Color.White
					};
					val.SetBitmapTexture(textureFile);
					num2 = doc.Materials.Add(val);
				}
			}
			int layerIndex = EnsureLayer(doc, part.LayerName, Color.FromArgb(120, 150, 120));
			ApplyLayerStyle(doc, layerIndex, LayerRole.Terrain);
			ObjectAttributes val2 = new ObjectAttributes
			{
				Name = part.ObjectName,
				LayerIndex = layerIndex,
				MaterialIndex = num2,
				MaterialSource = (ObjectMaterialSource)((num2 != num || num < 0) ? 1 : 0)
			};
			Stamp(val2, res, part, jobId, flag);
			if (output == OutputType.Brep && (part.Colors.Length != 0 || part.Uv != null))
			{
				list2.Add(part.Name + ": a Brep carries no vertex colours or photo mapping; use Output = Both to keep the coloured mesh as well.");
			}
			if (brepNote.Length > 0)
			{
				val2.SetUserString("Terra.Verification", (part.Verification?.StatusBadge ?? "UNVERIFIED") + " (" + brepNote + ")");
			}
			Brep val3 = (Brep)(object)((geometry is Brep) ? geometry : null);
			if (val3 != null)
			{
				val2.SetUserString("Terra.BrepSignature", nativePart.GeometrySignature ?? BrepSignature(val3));
			}
			HistoryRecord val4 = ((!(geometry is Mesh)) ? null : history?.Invoke(part));
			if (val4 != null)
			{
				val2.SetUserString("Terra.History", "1");
			}
			list3.Add((geometry, val2, val4));
			if (alsoBrep != null)
			{
				ObjectAttributes val5 = val2.Duplicate();
				val5.Name = part.ObjectName + " (Brep)";
				val5.LayerIndex = EnsureLayer(doc, part.LayerName + "::Brep", Color.FromArgb(120, 150, 120));
				ApplyLayerStyle(doc, val5.LayerIndex, LayerRole.Terrain);
				val5.SetUserString("Terra.Kind", "terrain-brep");
				val5.SetUserString("Terra.Verification", (part.Verification?.StatusBadge ?? "UNVERIFIED") + " (" + brepNote + ")");
				val5.SetUserString("Terra.BrepSignature", nativePart.AlsoBrepSignature ?? BrepSignature(alsoBrep));
				list3.Add(((GeometryBase)(object)alsoBrep, val5, null));
			}
		}
		StampInfo stampInfo = RhinoStamp.From(res, jobId);
		foreach (var item5 in list3)
		{
			GeometryBase item = item5.Item1;
			ObjectAttributes item2 = item5.Item2;
			HistoryRecord item3 = item5.Item3;
			Mesh val6 = (Mesh)(object)((item is Mesh) ? item : null);
			Guid guid;
			if (val6 == null)
			{
				Brep val7 = (Brep)(object)((item is Brep) ? item : null);
				if (val7 == null)
				{
					Curve val8 = (Curve)(object)((item is Curve) ? item : null);
					guid = ((val8 == null) ? Guid.Empty : RhinoStamp.AddCurve(doc, val8, item2, stampInfo, ""));
				}
				else
				{
					guid = RhinoStamp.AddBrep(doc, val7, item2, stampInfo, "");
				}
			}
			else
			{
				guid = RhinoStamp.AddMesh(doc, val6, item2, stampInfo, "", item3);
			}
			Guid guid2 = guid;
			if (guid2 != Guid.Empty)
			{
				list.Add(guid2);
			}
		}
		if (contours)
		{
			list.AddRange(AddContours(doc, res.Contours, res.Transform, jobId, stampInfo));
		}
		list.AddRange(RhinoDerived.Add(doc, res, jobId));
		list.AddRange(RhinoExtrasObjects.Add(doc, res, jobId));
		DocStateUndo.Remember(doc, "Terrain Builder job", "Terra.Job." + jobId, "Terra.Transform." + jobId, "Terra.Transform", "Terra.LastJob", "Terra.Attribution");
		doc.Strings.SetString("Terra.Job." + jobId, res.Job.ToJson());
		string text2 = JsonSerializer.Serialize(res.Transform);
		doc.Strings.SetString("Terra.Transform." + jobId, text2);
		doc.Strings.SetString("Terra.Transform", text2);
		doc.Strings.SetString("Terra.LastJob", jobId);
		doc.Strings.SetString("Terra.Attribution", res.Job.Verify.EffectiveAttribution());
		foreach (string item6 in list2)
		{
			notes?.Invoke(item6);
		}
		return new BuildOutput(list, flag, string.Join("\n", list2));
	}

	public static List<Guid> AddContours(RhinoDoc doc, IEnumerable<Terra.Style.Polyline> contours, ModelTransform xf, string jobId, StampInfo stamp)
	{
		//IL_0066: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		//IL_00af: Unknown result type (might be due to invalid IL or missing references)
		//IL_010f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0131: Unknown result type (might be due to invalid IL or missing references)
		//IL_013a: Expected O, but got Unknown
		//IL_0163: Unknown result type (might be due to invalid IL or missing references)
		//IL_0176: Expected O, but got Unknown
		ModelTransform xf2 = xf;
		List<Guid> list = new List<Guid>();
		foreach (Terra.Style.Polyline contour in contours)
		{
			List<Point3d> list2 = ((IEnumerable<(double, double, double)>)contour.Points).Select((Func<(double, double, double), Point3d>)delegate((double x, double y, double z) p)
			{
				//IL_0034: Unknown result type (might be due to invalid IL or missing references)
				var (num, num2, num3) = xf2.Apply(p.x, p.y, p.z);
				return new Point3d(num, num2, num3);
			}).ToList();
			if (list2.Count >= 2)
			{
				ObjectAttributes val = new ObjectAttributes
				{
					Name = ObjectNames.For(System.FormattableString.Invariant($"Contour {contour.Level:0.###}"), xf2.Exaggeration),
					LayerIndex = EnsureLayer(doc, ExagLayer("Terrain::Contours::" + (contour.IsIndex ? "Index" : "Regular"), xf2.Exaggeration), contour.IsIndex ? Color.FromArgb(120, 80, 40) : Color.FromArgb(170, 140, 110)),
					PlotWeight = (contour.IsIndex ? 0.35 : 0.1),
					PlotWeightSource = (ObjectPlotWeightSource)1
				};
				val.SetUserString("Terra.Level", contour.Level.ToString("R", CultureInfo.InvariantCulture));
				Guid guid = RhinoStamp.AddCurve(doc, (Curve)new PolylineCurve((IEnumerable<Point3d>)list2), val, stamp, "contour");
				if (guid != Guid.Empty)
				{
					list.Add(guid);
				}
			}
		}
		return list;
	}

	private static void Stamp(ObjectAttributes a, PipelineResult res, ModelPart p, string jobId, bool dbl)
	{
		a.SetUserString("Terra.JobId", jobId);
		a.SetUserString("Terra.Kind", "terrain");
		a.SetUserString("Terra.Part", p.Name);
		a.SetUserString("Terra.Transform", JsonSerializer.Serialize(res.Transform));
		a.SetUserString("Terra.GeometryHash", p.Verification?.GeometryHash ?? Hashing.GeometryHash(p.Vertices, p.Triangles));
		a.SetUserString("Terra.GeometryHashF32", Hashing.GeometryHash(((IEnumerable<double>)p.Vertices).Select((Func<double, double>)((double d) => (float)d)).ToArray(), p.Triangles));
		a.SetUserString("Terra.Verification", p.Verification?.StatusBadge ?? "UNVERIFIED");
		a.SetUserString("Terra.Mode", p.Surface.ModeLabel);
		a.SetUserString("Terra.MaxError", p.EffectiveError.ToString("R", CultureInfo.InvariantCulture));
		a.SetUserString("Terra.TopTriangles", p.TopTriangleCount.ToString(CultureInfo.InvariantCulture));
		a.SetUserString("Terra.Exaggeration", res.Transform.Exaggeration.ToString("R", CultureInfo.InvariantCulture));
		a.SetUserString("Terra.SourceHashes", string.Join(",", res.Source.Provenance.Sha256));
		a.SetUserString("Terra.Attribution", res.Job.Verify.EffectiveAttribution());
		a.SetUserString("Terra.DiagonalRule", res.Job.Surface.Diagonal.ToString());
		a.SetUserString("Terra.MeshPrecision", dbl ? "double" : "single");
	}

	public static IEnumerable<RhinoObject> AllObjects(RhinoDoc doc)
	{
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Unknown result type (might be due to invalid IL or missing references)
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_003a: Expected O, but got Unknown
		return doc.Objects.GetObjectList(new ObjectEnumeratorSettings
		{
			NormalObjects = true,
			LockedObjects = true,
			HiddenObjects = true,
			DeletedObjects = false,
			ActiveObjects = true,
			ReferenceObjects = true
		});
	}

	public static List<string> StampProblems(RhinoDoc doc, string? jobId = null)
	{
		List<string> list = new List<string>();
		foreach (RhinoObject o in AllObjects(doc))
		{
			if ((!string.IsNullOrEmpty(o.Attributes.GetUserString("Terra.JobId")) || !string.IsNullOrEmpty(o.Attributes.GetUserString("Terra.Kind"))) && (jobId == null || !(o.Attributes.GetUserString("Terra.JobId") != jobId)))
			{
				List<string> list2 = StampKeys.Missing((string k) => o.Attributes.GetUserString(k));
				if (list2.Count > 0)
				{
					list.Add($"{o.Attributes.Name ?? o.Attributes.GetUserString("Terra.Kind") ?? ((ModelComponent)o).Id.ToString()} ({((ModelComponent)o).Id}) lacks {string.Join(", ", list2)}");
				}
			}
		}
		return list;
	}

	public static string BrepSignature(Brep b)
	{
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Unknown result type (might be due to invalid IL or missing references)
		//IL_0077: Unknown result type (might be due to invalid IL or missing references)
		//IL_0093: Unknown result type (might be due to invalid IL or missing references)
		//IL_0098: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00da: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fb: Unknown result type (might be due to invalid IL or missing references)
		//IL_0117: Unknown result type (might be due to invalid IL or missing references)
		//IL_011c: Unknown result type (might be due to invalid IL or missing references)
		BoundingBox boundingBox = ((GeometryBase)b).GetBoundingBox(true);
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		AreaMassProperties obj = AreaMassProperties.Compute(b);
		double num = ((obj != null) ? obj.Area : 0.0);
		object[] obj2 = new object[10]
		{
			b.Faces.Count,
			b.Edges.Count,
			b.Vertices.Count,
			null,
			null,
			null,
			null,
			null,
			null,
			null
		};
		Point3d val = boundingBox.Min;
		obj2[3] = val.X.ToString("0.#####", invariantCulture);
		val = boundingBox.Min;
		obj2[4] = val.Y.ToString("0.#####", invariantCulture);
		val = boundingBox.Min;
		obj2[5] = val.Z.ToString("0.#####", invariantCulture);
		val = boundingBox.Max;
		obj2[6] = val.X.ToString("0.#####", invariantCulture);
		val = boundingBox.Max;
		obj2[7] = val.Y.ToString("0.#####", invariantCulture);
		val = boundingBox.Max;
		obj2[8] = val.Z.ToString("0.#####", invariantCulture);
		obj2[9] = num.ToString("0.###", invariantCulture);
		return string.Join("|", obj2);
	}

	public static bool IsEditedSinceBuild(RhinoObject obj)
	{
		if (EditCache != null && EditCache.TryGetValue(((ModelComponent)obj).Id, out var value))
		{
			return value;
		}
		bool flag = IsEditedSinceBuildCore(obj);
		if (EditCache != null)
		{
			EditCache[((ModelComponent)obj).Id] = flag;
		}
		return flag;
	}

	private static bool IsEditedSinceBuildCore(RhinoObject obj)
	{
		//IL_00d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_0154: Unknown result type (might be due to invalid IL or missing references)
		//IL_0159: Unknown result type (might be due to invalid IL or missing references)
		bool flag = obj.Attributes.GetUserString("Terra.MeshPrecision") == "single";
		string userString = obj.Attributes.GetUserString(flag ? "Terra.GeometryHashF32" : "Terra.GeometryHash");
		if (obj.Attributes.GetUserString("Terra.History") == "1" && obj.HasHistoryRecord())
		{
			return false;
		}
		GeometryBase geometry = obj.Geometry;
		Brep val = (Brep)(object)((geometry is Brep) ? geometry : null);
		if (val != null)
		{
			string userString2 = obj.Attributes.GetUserString("Terra.BrepSignature");
			if (!string.IsNullOrEmpty(userString2))
			{
				return userString2 != BrepSignature(val);
			}
			return false;
		}
		if (!string.IsNullOrEmpty(userString))
		{
			GeometryBase geometry2 = obj.Geometry;
			Mesh val2 = (Mesh)(object)((geometry2 is Mesh) ? geometry2 : null);
			if (val2 != null)
			{
				double[] array = new double[val2.Vertices.Count * 3];
				for (int i = 0; i < val2.Vertices.Count; i++)
				{
					Point3d val3 = val2.Vertices.Point3dAt(i);
					array[3 * i] = val3.X;
					array[3 * i + 1] = val3.Y;
					array[3 * i + 2] = val3.Z;
				}
				if (flag)
				{
					for (int j = 0; j < array.Length; j++)
					{
						array[j] = (float)array[j];
					}
				}
				List<int> list = new List<int>();
				foreach (MeshFace face in val2.Faces)
				{
					MeshFace current = face;
					list.Add(current.A);
					list.Add(current.B);
					list.Add(current.C);
					if (current.IsQuad)
					{
						list.Add(current.A);
						list.Add(current.C);
						list.Add(current.D);
					}
				}
				return Hashing.GeometryHash(array, list.ToArray()) != userString;
			}
		}
		return false;
	}

	public static Dictionary<string, List<Guid>> UnchangedParts(RhinoDoc doc, PipelineResult res, string jobId)
	{
		//IL_017e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0188: Expected O, but got Unknown
		string jobId2 = jobId;
		Dictionary<string, List<Guid>> dictionary = new Dictionary<string, List<Guid>>(StringComparer.Ordinal);
		Dictionary<string, List<RhinoObject>> dictionary2 = (from o in AllObjects(doc).Where(delegate(RhinoObject o)
			{
				bool flag4 = o.Attributes.GetUserString("Terra.JobId") == jobId2;
				if (flag4)
				{
					string userString = o.Attributes.GetUserString("Terra.Kind");
					bool flag5 = ((userString == "terrain" || userString == "terrain-brep") ? true : false);
					flag4 = flag5;
				}
				return flag4;
			})
			group o by o.Attributes.GetUserString("Terra.Part") ?? "").ToDictionary<IGrouping<string, RhinoObject>, string, List<RhinoObject>>((IGrouping<string, RhinoObject> g) => g.Key, (IGrouping<string, RhinoObject> g) => g.ToList(), StringComparer.Ordinal);
		foreach (ModelPart part in res.Parts)
		{
			if (!dictionary2.TryGetValue(part.Name, out var value) || value.Count == 0)
			{
				continue;
			}
			string text = part.Verification?.GeometryHash ?? Hashing.GeometryHash(part.Vertices, part.Triangles);
			string value2 = part.Verification?.StatusBadge ?? "UNVERIFIED";
			bool flag = false;
			bool flag2 = true;
			foreach (RhinoObject o2 in value)
			{
				bool flag3 = o2.Attributes.GetUserString("Terra.Kind") == "terrain-brep";
				if (!flag3)
				{
					flag = true;
				}
				ObjectAttributes expected = new ObjectAttributes();
				Stamp(expected, res, part, jobId2, o2.Attributes.GetUserString("Terra.MeshPrecision") == "double");
				bool num = new string[11]
				{
					"Terra.JobId", "Terra.Part", "Terra.Transform", "Terra.GeometryHash", "Terra.Mode", "Terra.MaxError", "Terra.TopTriangles", "Terra.Exaggeration", "Terra.SourceHashes", "Terra.Attribution",
					"Terra.DiagonalRule"
				}.All((string k) => o2.Attributes.GetUserString(k) == expected.GetUserString(k));
				string text2 = o2.Attributes.GetUserString("Terra.Verification") ?? "";
				string text3 = ((o2.Attributes.LayerIndex >= 0 && o2.Attributes.LayerIndex < ((CommonComponentTable<Layer>)(object)doc.Layers).Count) ? doc.Layers[o2.Attributes.LayerIndex].FullPath : "");
				string text4 = (flag3 ? (part.LayerName + "::Brep") : part.LayerName);
				string text5 = (flag3 ? (part.ObjectName + " (Brep)") : part.ObjectName);
				if (!num || o2.Attributes.GetUserString("Terra.GeometryHash") != text || !text2.StartsWith(value2, StringComparison.Ordinal) || text3 != text4 || o2.Attributes.Name != text5 || IsEditedSinceBuild(o2))
				{
					flag2 = false;
					break;
				}
			}
			if (flag2 && flag)
			{
				dictionary[part.Name] = value.Select((RhinoObject o) => ((ModelComponent)o).Id).ToList();
			}
		}
		return dictionary;
	}

	public static List<Guid> CollectJobObjects(RhinoDoc doc, string jobId, bool keepEdited, out int keptEdited, ISet<Guid>? keepUntouched = null)
	{
		//IL_0009: Unknown result type (might be due to invalid IL or missing references)
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_002a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Expected O, but got Unknown
		keptEdited = 0;
		List<Guid> list = new List<Guid>();
		ObjectEnumeratorSettings val = new ObjectEnumeratorSettings
		{
			NormalObjects = true,
			LockedObjects = true,
			HiddenObjects = true,
			DeletedObjects = false,
			ActiveObjects = true,
			ReferenceObjects = true
		};
		foreach (RhinoObject @object in doc.Objects.GetObjectList(val))
		{
			if (@object.Attributes.GetUserString("Terra.JobId") == jobId && !RhinoStamp.IsUserDrawn(@object.Attributes.GetUserString("Terra.Kind")) && (keepUntouched == null || !keepUntouched.Contains(((ModelComponent)@object).Id)))
			{
				if (keepEdited && IsEditedSinceBuild(@object))
				{
					keptEdited++;
				}
				else
				{
					list.Add(((ModelComponent)@object).Id);
				}
			}
		}
		return list;
	}

	public static void PruneEmptyLayers(RhinoDoc doc)
	{
		List<int> source = _oldLayers.ToList();
		_oldLayers.Clear();
		foreach (int item in source.OrderByDescending((int i) => i))
		{
			if (item < 0 || item >= ((CommonComponentTable<Layer>)(object)doc.Layers).Count)
			{
				continue;
			}
			Layer lay = doc.Layers[item];
			if (!(lay == (Layer)null) && !((ModelComponent)lay).IsDeleted && item != doc.Layers.CurrentLayerIndex && !((IEnumerable<Layer>)doc.Layers).Any((Layer x) => !((ModelComponent)x).IsDeleted && x.ParentLayerId == ((ModelComponent)lay).Id))
			{
				RhinoObject[] array = doc.Objects.FindByLayer(lay);
				if (array == null || array.Length == 0)
				{
					doc.Layers.Delete(item, true);
				}
			}
		}
	}

	public static bool DeleteObject(RhinoDoc doc, Guid id)
	{
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_0014: Expected O, but got Unknown
		return doc.Objects.Delete(new ObjRef(doc, id), true, true);
	}

	public static int DeleteJobObjects(RhinoDoc doc, string jobId, IEnumerable<Guid> ids)
	{
		ids = ids.ToList();
		foreach (Guid id in ids)
		{
			RhinoObject val = ((CommonComponentTable<RhinoObject>)(object)doc.Objects).FindId(id);
			if (val != null)
			{
				_oldLayers.Add(val.Attributes.LayerIndex);
			}
		}
		ResultGrouping.Unlock(doc, jobId);
		ResultGrouping.Ungroup(doc, jobId);
		int num = 0;
		int num2 = 0;
		foreach (Guid id2 in ids)
		{
			num2++;
			if (DeleteObject(doc, id2))
			{
				num++;
			}
		}
		if (num < num2)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.RhinoBuilders.1", num2 - num));
		}
		return num;
	}

	/// <summary>
	/// Removes the exact-height snapshot and the embedded photo texture that an EARLIER build of the job left in the document text. A rebuild with the same job id
	/// must call this BEFORE it adds its own result (AddToDocument writes the new snapshot and texture under the same keys); calling it afterwards wipes what the
	/// new build has just written. The removal is registered with the undo record.
	/// </summary>
	public static int ClearJobDocumentText(RhinoDoc doc, string jobId)
	{
		string[] prefixes = DocTextState.JobPrefixes(jobId);
		List<string> all = new List<string>();
		for (int i = 0; i < doc.Strings.Count; i++)
		{
			all.Add(doc.Strings.GetKey(i));
		}
		List<string> keys = DocTextState.KeysWithPrefix(all, prefixes);
		DocStateUndo.RememberPrefixed(doc, "Terrain Builder snapshot", prefixes);
		foreach (string key in keys)
		{
			doc.Strings.Delete(key);
		}
		return keys.Count;
	}

	public static void SetEarthAnchor(RhinoDoc doc, ModelTransform xf, double originZ, out double lat, out double lon, string sourceCrs)
	{
		//IL_0072: Unknown result type (might be due to invalid IL or missing references)
		//IL_0077: Unknown result type (might be due to invalid IL or missing references)
		//IL_007f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0088: Unknown result type (might be due to invalid IL or missing references)
		//IL_008f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0090: Unknown result type (might be due to invalid IL or missing references)
		//IL_009a: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_013d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0147: Unknown result type (might be due to invalid IL or missing references)
		//IL_015e: Unknown result type (might be due to invalid IL or missing references)
		//IL_016a: Expected O, but got Unknown
		EarthAnchorData earthAnchorData = ModelCrs.EarthAnchor(sourceCrs, xf.OriginX, xf.OriginY, originZ);
		lat = earthAnchorData.LatitudeDeg;
		lon = earthAnchorData.LongitudeDeg;
		double gridConvergenceDeg = earthAnchorData.GridConvergenceDeg;
		EarthAnchorPoint earthAnchorPoint = doc.EarthAnchorPoint;
		if ((earthAnchorPoint.EarthBasepointLatitude == 0.0 && earthAnchorPoint.EarthBasepointLongitude == 0.0) || (earthAnchorPoint.Name ?? "").StartsWith("Terrain Builder"))
		{
			DocStateUndo.RememberEarthAnchor(doc, "Terrain Builder location");
			EarthAnchorPoint earthAnchorPoint2 = new EarthAnchorPoint
			{
				EarthBasepointLatitude = lat,
				EarthBasepointLongitude = lon,
				EarthBasepointElevation = originZ,
				ModelBasePoint = Point3d.Origin,
				ModelNorth = new Vector3d(-Math.Sin((xf.RotationDeg + gridConvergenceDeg) * Math.PI / 180.0), Math.Cos((xf.RotationDeg + gridConvergenceDeg) * Math.PI / 180.0), 0.0),
				ModelEast = new Vector3d(Math.Cos((xf.RotationDeg + gridConvergenceDeg) * Math.PI / 180.0), Math.Sin((xf.RotationDeg + gridConvergenceDeg) * Math.PI / 180.0), 0.0),
				Name = "Terrain Builder origin (" + sourceCrs + " translated)",
				Description = "Linear approximation: about 8 cm error at 1 km (McNeel). The authoritative CRS transform is in document text Terra.Transform."
			};
			doc.EarthAnchorPoint = earthAnchorPoint2;
		}
	}
}
