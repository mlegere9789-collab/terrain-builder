using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.City;

/// <summary>The user-string keys the city module writes on Rhino objects and in the document.</summary>
public static class CityKeys
{
	public const string ObjectId = "Terra.City.Id";

	public const string Kind = "Terra.City.Kind";

	public const string Roof = "Terra.City.Roof";

	public const string Height = "Terra.City.Height";

	public const string BaseZ = "Terra.City.BaseZ";

	public const string Fingerprint = "Terra.City.Fingerprint";

	public const string Edited = "Terra.City.Edited";

	public const string Locked = "Terra.City.Locked";

	public const string RunId = "Terra.City.RunId";

	/// <summary>Document string that holds the packed model.</summary>
	public const string ModelStore = "Terra.City.Model";

	/// <summary>Document string that holds the options of the last run.</summary>
	public const string OptionsStore = "Terra.City.Options";

	/// <summary>The root of the layers of the city: the product is "Terrain Builder" (the figures use "Terrain Builder::Figures"); fix round V made this the one spelling.</summary>
	public const string LayerRoot = "Terrain Builder::City";

	/// <summary>The misspelt root that versions before fix round V wrote into documents ("Terra Builder"); documents that hold it are migrated (<see cref="CityLayerMigration"/>) and the layer groups still find it.</summary>
	public const string LegacyLayerRoot = "Terra Builder::City";
}

/// <summary>One layer of a document whose name is the old spelling, and the layer it has to move to.</summary>
public sealed class CityLayerMove
{
	public string From { get; set; } = "";

	public string To { get; set; } = "";

	/// <summary>True when the layer of the new spelling already exists in the document (the objects are moved onto it; otherwise it is made).</summary>
	public bool TargetExists { get; set; }
}

/// <summary>
/// The migration of the layers named "Terra Builder::City..." (the misspelling of QC12-08) to "Terrain Builder::City...". Pure: the Rhino shell hands in the full layer paths of the document and carries out the plan
/// (move the objects of each old layer to the new one, delete the old layers deepest first, delete the old root when nothing is left under it).
/// </summary>
public static class CityLayerMigration
{
	/// <summary>The first segment of the old root (the layer that is deleted when it is empty).</summary>
	public const string LegacyTop = "Terra Builder";

	/// <summary>True for the old root and every layer under it.</summary>
	public static bool IsLegacy(string fullPath)
	{
		return Under(fullPath, CityKeys.LegacyLayerRoot);
	}

	/// <summary>The path in the current spelling, or null when the layer is not under the old root.</summary>
	public static string ToCurrent(string fullPath)
	{
		if (!IsLegacy(fullPath))
		{
			return null;
		}
		return CityKeys.LayerRoot + fullPath.Substring(CityKeys.LegacyLayerRoot.Length);
	}

	/// <summary>The moves for the layers of a document, parents before children; empty when the document holds nothing of the old spelling.</summary>
	public static IReadOnlyList<CityLayerMove> Plan(IEnumerable<string> documentLayerPaths)
	{
		List<string> all = (documentLayerPaths ?? new string[0]).Where(p => !string.IsNullOrEmpty(p)).ToList();
		HashSet<string> have = new HashSet<string>(all, StringComparer.OrdinalIgnoreCase);
		List<CityLayerMove> moves = new List<CityLayerMove>();
		foreach (string p in all.Where(IsLegacy).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p.Split(new[] { "::" }, StringSplitOptions.None).Length).ThenBy(p => p, StringComparer.Ordinal))
		{
			string to = ToCurrent(p);
			moves.Add(new CityLayerMove { From = p, To = to, TargetExists = have.Contains(to) });
		}
		return moves;
	}

	private static bool Under(string path, string prefix)
	{
		return !string.IsNullOrEmpty(path) && (string.Equals(path, prefix, StringComparison.OrdinalIgnoreCase) || path.StartsWith(prefix + "::", StringComparison.OrdinalIgnoreCase));
	}
}

/// <summary>Layer names of the city objects (one layer per kind), in English and French.</summary>
public static class CityLayers
{
	public static string Name(CityKind k, bool french)
	{
		switch (k)
		{
		case CityKind.Building:
			return french ? "Bâtiments" : "Buildings";
		case CityKind.Shed:
			return french ? "Annexes" : "Sheds";
		case CityKind.Tower:
			return french ? "Tours" : "Towers";
		case CityKind.Wall:
			return french ? "Murs" : "Walls";
		case CityKind.Fence:
			return french ? "Clôtures" : "Fences";
		default:
			return french ? "Ponts" : "Bridges";
		}
	}

	/// <summary>Full layer path of a kind under the city root.</summary>
	public static string Path(CityKind k, bool french)
	{
		return CityKeys.LayerRoot + "::" + Name(k, french);
	}

	/// <summary>The display colour of a kind (r, g, b).</summary>
	public static int[] Colour(CityKind k)
	{
		return ExportCommon.Colour(k, Sem.Wall);
	}
}

/// <summary>The unit table of the Rhino document: model units per metre (no Rhino reference needed; the shell passes the name of the unit system).</summary>
public static class CityUnitTable
{
	private static readonly Dictionary<string, double> PerMetre = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
	{
		["Meters"] = 1.0,
		["Millimeters"] = 1000.0,
		["Centimeters"] = 100.0,
		["Decimeters"] = 10.0,
		["Kilometers"] = 0.001,
		["Microns"] = 1000000.0,
		["Inches"] = 1.0 / 0.0254,
		["Feet"] = 1.0 / 0.3048,
		["Yards"] = 1.0 / 0.9144,
		["Miles"] = 1.0 / 1609.344,
		["Mils"] = 1000.0 / 0.0254,
		["Microinches"] = 1000000.0 / 0.0254,
		["NauticalMiles"] = 1.0 / 1852.0,
		["Hectometers"] = 0.01,
		["Dekameters"] = 0.1
	};

	/// <summary>Model units per metre; <paramref name="assumed"/> is true for a document without a length unit (metres are then assumed).</summary>
	public static double ModelUnitsPerMetre(string unitSystemName, out bool assumed)
	{
		assumed = false;
		if (!string.IsNullOrEmpty(unitSystemName) && PerMetre.TryGetValue(unitSystemName.Trim(), out double v))
		{
			return v;
		}
		assumed = true;
		return 1.0;
	}
}

/// <summary>Packs a model into a short text for a document string (gzip then base64): deterministic, and a fraction of the size of the JSON.</summary>
public static class CityStoreCodec
{
	public static string Pack(CityModel m)
	{
		byte[] raw = Encoding.UTF8.GetBytes(CityModelIo.ToJson(m));
		using (MemoryStream ms = new MemoryStream())
		{
			using (GZipStream gz = new GZipStream(ms, CompressionMode.Compress, leaveOpen: true))
			{
				gz.Write(raw, 0, raw.Length);
			}
			return "TC1:" + Convert.ToBase64String(ms.ToArray());
		}
	}

	public static CityModel Unpack(string text)
	{
		if (string.IsNullOrEmpty(text) || !text.StartsWith("TC1:", StringComparison.Ordinal))
		{
			throw new TerraException(CityMessages.BadModelFile("the stored city has an unknown format"));
		}
		try
		{
			byte[] z = Convert.FromBase64String(text.Substring(4));
			using (MemoryStream ms = new MemoryStream(z))
			using (GZipStream gz = new GZipStream(ms, CompressionMode.Decompress))
			using (MemoryStream json = new MemoryStream())
			{
				// a stored city may not expand beyond a bounded multiple of its own size (QC10-05)
				InflateBudget.CopyLimited(gz, json, InflateBudget.PartLimit(z.Length), "the stored city");
				return CityModelIo.FromJson(Encoding.UTF8.GetString(json.GetBuffer(), 0, (int)json.Length));
			}
		}
		catch (Exception ex) when (ex is FormatException || ex is InvalidDataException || ex is IOException)
		{
			throw new TerraException(CityMessages.BadModelFile(ex.Message));
		}
	}
}

public enum CitySource
{
	/// <summary>One or more LAS, LAZ or COPC files.</summary>
	Files,
	/// <summary>Point clouds and meshes of the Rhino document.</summary>
	Document,
	/// <summary>A data provider (the place module), for an area without own files.</summary>
	Provider
}

public enum CityAreaChoice
{
	/// <summary>All the data.</summary>
	Whole,
	/// <summary>A closed curve picked in the model.</summary>
	Curve,
	/// <summary>A rectangle drawn in the model.</summary>
	Window
}

public enum CityPage
{
	Data,
	Build,
	Review
}

/// <summary>One entry of a drop-down: an id and the Loc key of its label.</summary>
public sealed class CityChoice
{
	public string Id { get; }

	public string LabelKey { get; }

	/// <summary>A label that is not translated (the name of a data provider); used instead of the key when set.</summary>
	public string RawLabel { get; set; } = "";

	/// <summary>True for a provider that uses the network.</summary>
	public bool NeedsNetwork { get; set; }

	public CityChoice(string id, string labelKey)
	{
		Id = id;
		LabelKey = labelKey;
	}

	public string Text => RawLabel.Length > 0 ? RawLabel : Localization.T(LabelKey);
}

/// <summary>
/// The state and rules of the city dialog, without any Rhino or Eto reference: pages, what is needed to go on, which drop-down values
/// exist, what the advisor says, and the size of the window on a given screen. The dialog only shows this.
/// </summary>
public sealed class CityDialogModel
{
	public static readonly IReadOnlyList<CityChoice> SourceChoices = new CityChoice[3]
	{
		new CityChoice("files", "city.source.files"),
		new CityChoice("document", "city.source.document"),
		new CityChoice("provider", "city.source.provider")
	};

	public static readonly IReadOnlyList<CityChoice> AreaChoices = new CityChoice[3]
	{
		new CityChoice("whole", "city.area.whole"),
		new CityChoice("curve", "city.area.curve"),
		new CityChoice("window", "city.area.window")
	};

	public static readonly IReadOnlyList<CityChoice> DetailChoices = new CityChoice[2]
	{
		new CityChoice("blocks", "city.detail.blocks"),
		new CityChoice("roofs", "city.detail.roofs")
	};

	public static readonly IReadOnlyList<CityChoice> ClassChoices = new CityChoice[3]
	{
		new CityChoice("auto", "city.class.auto"),
		new CityChoice("file", "city.class.file"),
		new CityChoice("self", "city.class.self")
	};

	public static readonly IReadOnlyList<CityChoice> BaseChoices = new CityChoice[2]
	{
		new CityChoice("lowest", "city.base.lowest"),
		new CityChoice("median", "city.base.median")
	};

	public static readonly IReadOnlyList<CityChoice> ExportChoices = new CityChoice[7]
	{
		new CityChoice("none", "city.export.none"),
		new CityChoice("cityjson", "city.export.cityjson"),
		new CityChoice("ifc", "city.export.ifc"),
		new CityChoice("obj", "city.export.obj"),
		new CityChoice("gltf", "city.export.gltf"),
		new CityChoice("glb", "city.export.glb"),
		new CityChoice("dxf", "city.export.dxf")
	};

	/// <summary>The sources that can be chosen: files and the document always; a provider only when the place module has registered one.</summary>
	public IReadOnlyList<CityChoice> AvailableSources => Providers.Count > 0 ? SourceChoices : SourceChoices.Where((CityChoice c) => c.Id != "provider").ToList();

	/// <summary>Fills the provider list from the registry.</summary>
	public void LoadProviders()
	{
		Providers.Clear();
		foreach (ICityPointProvider p in CityProviderRegistry.All())
		{
			Providers.Add(new CityChoice(p.Id, "city.source.provider") { RawLabel = p.Name, NeedsNetwork = p.NeedsNetwork });
		}
	}

	public CityPage Page { get; private set; } = CityPage.Data;

	public CitySource Source { get; set; } = CitySource.Files;

	public List<string> Files { get; } = new List<string>();

	public string ProviderId { get; set; } = "";

	public List<CityChoice> Providers { get; } = new List<CityChoice>();

	/// <summary>The CRS to use when the files do not name one (never assumed).</summary>
	public string CrsText { get; set; } = "";

	/// <summary>Systems worth offering for a file that names none (for example the UTM zone of the place or of the Earth anchor point); the person still chooses, nothing is applied.</summary>
	public List<string> CrsSuggestions { get; } = new List<string>();

	/// <summary>The CRS the files name, when they do.</summary>
	public string FileCrs { get; set; } = "";

	public CityAreaChoice Area { get; set; } = CityAreaChoice.Whole;

	public bool AreaPicked { get; set; }

	public int DocumentPointObjects { get; set; }

	public CityOptions Options { get; set; } = new CityOptions();

	public string ExportFormat { get; set; } = "none";

	public bool Dirty { get; private set; }

	public bool ExitRequested { get; private set; }

	public bool Confirmed { get; private set; }

	public CityFacts Facts { get; set; }

	public CityAdvice Advice { get; private set; }

	public string DetailId
	{
		get => Options.Lod == CityLod.Lod1 ? "blocks" : "roofs";
		set
		{
			Options.Lod = value == "blocks" ? CityLod.Lod1 : CityLod.Lod2;
			Touch();
		}
	}

	public string ClassId
	{
		get => Options.ClassMode == CityClassMode.UseFile ? "file" : (Options.ClassMode == CityClassMode.SelfClassify ? "self" : "auto");
		set
		{
			Options.ClassMode = value == "file" ? CityClassMode.UseFile : (value == "self" ? CityClassMode.SelfClassify : CityClassMode.Auto);
			Touch();
		}
	}

	public string BaseId
	{
		get => Options.BaseMode == CityBaseMode.Median ? "median" : "lowest";
		set
		{
			Options.BaseMode = value == "median" ? CityBaseMode.Median : CityBaseMode.Lowest;
			Touch();
		}
	}

	public string AreaId
	{
		get => Area == CityAreaChoice.Curve ? "curve" : (Area == CityAreaChoice.Window ? "window" : "whole");
		set
		{
			Area = value == "curve" ? CityAreaChoice.Curve : (value == "window" ? CityAreaChoice.Window : CityAreaChoice.Whole);
			AreaPicked = false;
			Touch();
		}
	}

	public string SourceId
	{
		get => Source == CitySource.Document ? "document" : (Source == CitySource.Provider ? "provider" : "files");
		set
		{
			Source = value == "document" ? CitySource.Document : (value == "provider" ? CitySource.Provider : CitySource.Files);
			Touch();
		}
	}

	public CityDialogModel()
	{
	}

	public CityDialogModel(CityOptions options)
	{
		Options = Clone(options);
		ExportFormat = string.IsNullOrEmpty(options.ExportFormat) || !options.Enabled ? "none" : options.ExportFormat;
	}

	public static CityOptions Clone(CityOptions o)
	{
		CityOptions c = new CityOptions();
		foreach (System.Reflection.PropertyInfo p in typeof(CityOptions).GetProperties())
		{
			if (p.CanRead && p.CanWrite)
			{
				p.SetValue(c, p.GetValue(o));
			}
		}
		return c;
	}

	public void Touch()
	{
		Dirty = true;
	}

	public int PageIndex => (int)Page;

	public int PageCount => 3;

	/// <summary>The Back button is off on the first page; Exit is always there.</summary>
	public bool CanBack => Page != CityPage.Data;

	public bool CanNext(out string reasonKey)
	{
		reasonKey = "";
		if (Page == CityPage.Review)
		{
			return false;
		}
		if (Page == CityPage.Data)
		{
			return DataReady(out reasonKey);
		}
		return true;
	}

	/// <summary>Whether the data page has what it needs, and the Loc key of what is missing.</summary>
	public bool DataReady(out string reasonKey)
	{
		reasonKey = "";
		switch (Source)
		{
		case CitySource.Files:
			if (Files.Count == 0)
			{
				reasonKey = "city.need.files";
				return false;
			}
			break;
		case CitySource.Document:
			if (DocumentPointObjects == 0)
			{
				reasonKey = "city.need.document";
				return false;
			}
			break;
		default:
			if (string.IsNullOrEmpty(ProviderId))
			{
				reasonKey = "city.need.provider";
				return false;
			}
			if (Area == CityAreaChoice.Whole)
			{
				reasonKey = "city.need.providerarea";
				return false;
			}
			if (!Options.OnlineConsent && Providers.Any((CityChoice p) => p.Id == ProviderId && p.NeedsNetwork))
			{
				reasonKey = "city.need.consent";
				return false;
			}
			break;
		}
		if (Source == CitySource.Files && string.IsNullOrWhiteSpace(FileCrs) && string.IsNullOrWhiteSpace(CrsText))
		{
			reasonKey = "city.need.crs";
			return false;
		}
		if (Area != CityAreaChoice.Whole && !AreaPicked)
		{
			reasonKey = "city.need.area";
			return false;
		}
		return true;
	}

	public bool Next()
	{
		if (!CanNext(out string _))
		{
			return false;
		}
		Page = Page == CityPage.Data ? CityPage.Build : CityPage.Review;
		return true;
	}

	public bool Back()
	{
		if (!CanBack)
		{
			return false;
		}
		Page = Page == CityPage.Review ? CityPage.Build : CityPage.Data;
		return true;
	}

	/// <summary>The CRS to give the points: the one the files name, else the one typed. Empty when neither (nothing is assumed).</summary>
	public string EffectiveCrs => !string.IsNullOrWhiteSpace(FileCrs) ? FileCrs.Trim() : (CrsText ?? "").Trim();

	/// <summary>Updates the advice from the facts of the data.</summary>
	public void Refresh()
	{
		if (Facts != null)
		{
			Advice = CityAdvisor.Advise(Facts, Options);
		}
	}

	public bool CanBuild(out string reasonKey)
	{
		reasonKey = "";
		if (!DataReady(out reasonKey))
		{
			return false;
		}
		if (Advice != null && !Advice.CanRun)
		{
			reasonKey = "city.need.advice";
			return false;
		}
		return true;
	}

	/// <summary>Exit closes the window; with unsaved changes the dialog must ask first (the return value says whether to ask).</summary>
	public bool Exit()
	{
		ExitRequested = true;
		return Dirty;
	}

	public void Confirm()
	{
		Confirmed = true;
		Options.Enabled = true;
		Options.ExportFormat = ExportFormat == "none" ? Options.ExportFormat : ExportFormat;
	}

	/// <summary>The one-line summary of the choices, in plain words (Loc keys with arguments).</summary>
	public string Summary()
	{
		string detail = Localization.T(DetailChoices.First((CityChoice c) => c.Id == DetailId).LabelKey);
		string classes = Localization.T(ClassChoices.First((CityChoice c) => c.Id == ClassId).LabelKey);
		List<string> things = new List<string>();
		if (Options.DetectSheds)
		{
			things.Add(Localization.T("city.thing.sheds"));
		}
		if (Options.DetectTowers)
		{
			things.Add(Localization.T("city.thing.towers"));
		}
		if (Options.DetectWalls)
		{
			things.Add(Localization.T("city.thing.walls"));
		}
		if (Options.DetectFences)
		{
			things.Add(Localization.T("city.thing.fences"));
		}
		if (Options.DetectBridges)
		{
			things.Add(Localization.T("city.thing.bridges"));
		}
		return Localization.F("city.summary", detail, classes, things.Count == 0 ? Localization.T("city.thing.none") : string.Join(", ", things));
	}

	/// <summary>The paths of the settings the dialog's advanced page lists (all of the city options).</summary>
	public static IReadOnlyList<string> AdvancedPaths()
	{
		return typeof(CityOptions).GetProperties().Where((System.Reflection.PropertyInfo p) => p.Name != "Enabled" && p.CanWrite).Select((System.Reflection.PropertyInfo p) => "City." + p.Name).ToList();
	}

	/// <summary>
	/// The window size for a screen of the given pixel size and display scale (percent): never more than 90 % of the usable
	/// area, never below the size the controls need, and with scroll bars wherever the content is taller.
	/// </summary>
	public static WindowPlacement.Rect WindowFor(double screenW, double screenH, double scalePercent)
	{
		double s = Math.Max(1.0, scalePercent / 100.0);
		double w = screenW / s;
		double h = screenH / s;
		return WindowPlacement.Compute(null, 0.0, 0.0, w, h, 560, 420, 860, 640);
	}
}
