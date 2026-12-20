using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.AnyPlace;

/// <summary>The area drawn around a place, in a named coordinate system.</summary>
public sealed class PlaceArea
{
	public Aoi Aoi { get; }

	public CrsChoice Crs { get; }

	public double CenterX { get; }

	public double CenterY { get; }

	public IReadOnlyList<Msg> Notes { get; }

	public PlaceArea(Aoi aoi, CrsChoice crs, double cx, double cy, IReadOnlyList<Msg> notes)
	{
		Aoi = aoi;
		Crs = crs;
		CenterX = cx;
		CenterY = cy;
		Notes = notes;
	}
}

/// <summary>Everything the Rhino commands and the panel decide about a place, without Rhino: the area, the coordinate system, what is written into the job.</summary>
public static class PlaceWorkflow
{
	public static string FormatPosition(double lat, double lon)
	{
		return lat.ToString("0.#######", CultureInfo.InvariantCulture) + ", " + lon.ToString("0.#######", CultureInfo.InvariantCulture);
	}

	public static bool TryReadPosition(string text, out double lat, out double lon)
	{
		lat = 0;
		lon = 0;
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		string[] p = text.Split(',');
		return p.Length == 2 && double.TryParse(p[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out lat) && double.TryParse(p[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out lon)
			&& lat >= -90.0 && lat <= 90.0 && lon >= -180.0 && lon <= 180.0;
	}

	/// <summary>
	/// The square area around a place in the model's coordinate system. The system is the one the user named, else the one of the data
	/// (<paramref name="dataCrs"/>), else the automatic map zone if the user asked for it; otherwise error E201 and nothing is guessed.
	/// </summary>
	public static PlaceArea AreaFor(PlaceFix fix, double sideM, string namedCrs, string dataCrs, bool autoRequested)
	{
		if (!(sideM > 0.0))
		{
			throw new ArgumentException("The side of the area must be positive.");
		}
		GeoBox box = GeoBox.Around(fix.Lat, fix.Lon, sideM, sideM);
		CrsChoice crs = CrsResolver.Resolve(namedCrs, dataCrs, autoRequested, box, "the area around the place");
		List<Msg> notes = new List<Msg>(crs.Warnings);
		if (crs.Source == CrsSource.AutoUtm)
		{
			notes.Insert(0, AnyPlaceMessages.I1047(crs.Epsg, UtmZones.Label(fix.Lat, fix.Lon)));
		}
		SourceCrsStatus status = ModelCrs.Classify(crs.Epsg);
		// a plane in feet (any unit but the metre) is fine: the square is laid out in the unit of that coordinate system and the pipeline converts the job to metres; only a system that is not a plane at all (degrees) is refused
		double unit = 1.0;
		if (status == SourceCrsStatus.NotMetric)
		{
			if (LengthUnits.FactorsOf(crs.Epsg).Horizontal == 1.0 || !(ModelCrs.TryResolve(crs.Epsg) is ICrs named && (named is ProjectedCrs || (named is CompoundCrs compound && compound.Horizontal is ProjectedCrs))))
			{
				throw new TerraException(PolicyMessages.E207(crs.Epsg, "the area around the place"));
			}
			unit = LengthUnits.FactorsOf(crs.Epsg).Horizontal;
		}
		if (status == SourceCrsStatus.Unknown || status == SourceCrsStatus.Missing)
		{
			throw new TerraException(GeodesyMessages.E341(crs.Epsg));
		}
		(double x, double y) = ModelCrs.FromLonLat(crs.Epsg, fix.Lon, fix.Lat);
		double half = sideM / 2.0 / unit;
		Aoi aoi = Aoi.Rect(x - half, y - half, x + half, y + half, "Place");
		return new PlaceArea(aoi, crs, x, y, notes);
	}

	/// <summary>Writes the place and its area into the job. The named coordinate system is recorded only when the user named one or asked for the automatic zone.</summary>
	public static void Record(Job job, PlaceFix fix, string typedText, double sideM, PlaceArea area, bool nameTheCrs)
	{
		job.Place.Position = FormatPosition(fix.Lat, fix.Lon);
		job.Place.Text = typedText ?? "";
		job.Place.AreaSide = sideM;
		if (nameTheCrs)
		{
			job.Place.Crs = area.Crs.Epsg;
		}
		job.Aoi = area.Aoi;
	}

	/// <summary>The provider chosen in the job for a kind, or null for "automatic" (the first of the plan).</summary>
	public static Provider ChosenProvider(Job job, ProviderKind kind, PlacePlan plan)
	{
		string id;
		switch (kind)
		{
		case ProviderKind.Lidar:
			id = job.Place.LidarSource;
			break;
		case ProviderKind.Dem:
			id = job.Place.ElevationSource;
			break;
		case ProviderKind.Buildings:
			id = job.Place.BuildingsSource;
			break;
		default:
			id = job.Place.ImagerySource;
			break;
		}
		if (!string.IsNullOrWhiteSpace(id))
		{
			Provider p = ProviderRegistry.ById(id.Trim());
			if (p != null && p.Supplies(kind))
			{
				return p;
			}
		}
		return plan.Suggested(kind);
	}

	public static void SetChosen(Job job, ProviderKind kind, string providerId)
	{
		switch (kind)
		{
		case ProviderKind.Lidar:
			job.Place.LidarSource = providerId ?? "";
			break;
		case ProviderKind.Dem:
			job.Place.ElevationSource = providerId ?? "";
			break;
		case ProviderKind.Buildings:
			job.Place.BuildingsSource = providerId ?? "";
			break;
		default:
			job.Place.ImagerySource = providerId ?? "";
			break;
		}
	}

	/// <summary>Where downloaded data goes: a folder per place and provider beside the document, or a user folder, never a shared path.</summary>
	public static string DataFolder(string baseFolder, PlaceFix fix, Provider p)
	{
		string place = TileDownloader.SafeName(fix.Label.Length > 0 ? fix.Label : fix.Lat.ToString("0.####", CultureInfo.InvariantCulture) + "_" + fix.Lon.ToString("0.####", CultureInfo.InvariantCulture));
		return System.IO.Path.Combine(baseFolder, "terrain-data", place, TileDownloader.SafeName(p.Id));
	}

	/// <summary>A readable line for a search result: how many tiles, how large, what is unknown.</summary>
	public static string DescribeSelection(TileSelection s, bool french)
	{
		(long bytes, int unknown) = s.Size;
		string size = bytes <= 0 && unknown > 0 ? "" : (bytes >= 1048576L ? (bytes / 1048576.0).ToString("0.#", CultureInfo.InvariantCulture) + " MB" : (bytes / 1024.0).ToString("0.#", CultureInfo.InvariantCulture) + " kB");
		string name = french && s.Provider.NameFr.Length > 0 ? s.Provider.NameFr : s.Provider.Name;
		if (s.PortalUrl.Length > 0)
		{
			return name + (french ? " : pas d'interface automatique. Ouvrez la page, téléchargez les fichiers de votre zone et ajoutez-les (Ajouter des fichiers)." : ": no automatic interface. Open the page, download the files of your area and add them (Add files).");
		}
		if (s.Tiles.Count == 0)
		{
			return name + (french ? " : aucune dalle trouvée pour cette zone." : ": no tile found for this area.");
		}
		string unknownText = unknown > 0 ? (size.Length > 0 ? " + " : "") + unknown.ToString(CultureInfo.InvariantCulture) + (french ? " de taille inconnue" : " of unknown size") : "";
		return name + ": " + s.Tiles.Count.ToString(CultureInfo.InvariantCulture) + (french ? " dalle(s), " : " tile(s), ") + size + unknownText
			+ (s.Truncated ? (french ? " (liste incomplète : limite atteinte)" : " (list incomplete: a limit was reached)") : "");
	}
}
