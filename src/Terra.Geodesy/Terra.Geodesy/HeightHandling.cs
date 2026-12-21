using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using Terra.Core;

namespace Terra.Geodesy;

public static class HeightHandling
{
	public sealed record Applied(IElevationSource Source, double ZOffset, string Description, IReadOnlyList<Msg> Messages, ConvertedElevationSource? Converted);

	/// <param name="aoi">The area the model will be built for; the conversion must have a value over all of it (the part of it that lies on the data).</param>
	public static Applied Apply(HeightOptions? o, IElevationSource source, Aoi? aoi = null)
	{
		if (o == null)
		{
			o = new HeightOptions();
		}
		List<Msg> list = new List<Msg>();
		if (!Compat.IsFinite(o.Offset))
		{
			throw new TerraException(GeodesyMessages.E342("the constant offset is not a finite number"));
		}
		string text = ((o.Offset != 0.0) ? (", constant offset " + o.Offset.ToString("0.###", CultureInfo.InvariantCulture) + " m added") : "");
		if (o.Mode == HeightMode.Ign69AsSupplied)
		{
			string vertical = source.Info.Vertical ?? "";
			string text2 = ((vertical == "EPSG:5720") ? "IGN69 normal altitudes used as supplied" : ((vertical == "EPSG:5721") ? "IGN78 normal altitudes used as supplied" : ("heights used as supplied (" + ((vertical.Length > 0) ? ("vertical system " + vertical) : "vertical reference not stated") + ")"))) + text;
			list.Add(GeodesyMessages.I341(text2));
			return new Applied(source, o.Offset, text2, list, null);
		}
		// a grid file the user gives serves any place and any height system: nothing French is assumed with it
		bool userGrid = o.Grid.Length > 0 && File.Exists(o.Grid);
		string stated = source.Info.Vertical ?? "";
		// "EPSG:6360@m" is the same height system counted in metres (the data were converted from feet): the model is looked up under the system itself
		string statedId = stated.IndexOf('@') > 0 ? stated.Substring(0, stated.IndexOf('@')) : stated;
		if (stated.Length == 0)
		{
			// a compound coordinate system (plan + height, "EPSG:28992+5709") states the height system itself
			string fromCompound = VerticalOfCompound(source.Info.Horizontal);
			if (fromCompound.Length > 0)
			{
				stated = fromCompound;
				statedId = fromCompound;
			}
		}
		string text3 = stated;
		IHeightModel heightModel;
		try
		{
			if (o.Grid.Length > 0)
			{
				if (userGrid)
				{
					heightModel = HeightGrid.FromFile(o.Grid, text3);
					if (text3.Length == 0)
					{
						// the data state no height system: the grid's own statement (or "unknown": never a country's system) is what is recorded
						text3 = heightModel.VerticalCrsId;
					}
				}
				else
				{
					// the name of a model: one that comes with Terra (RAF20, RAC23, EGM96), or the file name of a grid of the catalogue that was downloaded earlier
					heightModel = HeightGrid.TryLoadDefault(o.Grid) ?? NamedCatalogueGrid(o.Grid) ?? throw new CrsException("grid '" + o.Grid + "' not found");
					text3 = heightModel.VerticalCrsId;
				}
			}
			else if (stated.Length > 0)
			{
				// the data state their height system: the model of that system (a registered one, one that comes with Terra, one downloaded earlier, or the world geoid for EPSG:5773)
				(double Lon, double Lat)? where = PlaceOf(source.Info, aoi);
				IHeightModel known = where.HasValue ? (HeightMethods.TryModel(statedId, where.Value.Lon, where.Value.Lat)) : HeightModels.TryFind(statedId);
				if (known == null)
				{
					throw new TerraException(GeodesyMessages.E342(NoModelText(statedId, where)));
				}
				heightModel = known;
			}
			else
			{
				// no height system stated: the PLACE decides (the national model that comes with Terra where one serves the country, otherwise the world geoid EGM96); no country is a default
				(double Lon, double Lat)? at = PlaceOf(source.Info, aoi);
				heightModel = at.HasValue ? HeightModels.ForPlace(at.Value.Lon, at.Value.Lat) : HeightModels.World;
				text3 = heightModel.VerticalCrsId;
			}
		}
		catch (CrsException ex)
		{
			throw new TerraException(GeodesyMessages.E342(ex.Message));
		}
		if (heightModel is HeightGrid heightGrid)
		{
			heightGrid.Interpolation = (o.Bicubic ? GridInterpolation.Bicubic : GridInterpolation.Bilinear);
		}
		bool flag = o.Mode == HeightMode.EllipsoidalToIgn69;
		ConvertedElevationSource convertedElevationSource = new ConvertedElevationSource(source, heightModel, flag, flag ? text3 : "EPSG:9781");
		RequireCoverage(convertedElevationSource, heightModel, source.Info, aoi);
		bool unknownSystem = text3.Length == 0;
		string system = (text3 == "EPSG:5721") ? "IGN78 (Corsica)" : ((text3 == "EPSG:5720") ? "IGN69" : ((text3 == HeightModels.WorldVerticalCrsId) ? "EGM96" : "orthometric"));
		string heightsOf = unknownSystem ? "heights of an unknown vertical system (the grid states none)" : system + " altitudes";
		string stand = (stated.Length > 0 && !userGrid && !unknownSystem && heightModel.VerticalCrsId != statedId) ? (" - an approximation of " + statedId + ": the model gives " + heightModel.VerticalCrsId + ", the two differ by decimetres to more than a metre") : "";
		string text4 = (flag ? ("ellipsoidal heights converted to " + heightsOf) : (heightsOf + " converted to ellipsoidal heights")) + $" with {heightModel.Name} (N from {convertedElevationSource.SeparationRange.Min.ToString("0.000", CultureInfo.InvariantCulture)} to {convertedElevationSource.SeparationRange.Max.ToString("0.000", CultureInfo.InvariantCulture)} m over the data){stand}{text}";
		if (convertedElevationSource.SeparationRange.Max - convertedElevationSource.SeparationRange.Min > 0.001)
		{
			list.Add(GeodesyMessages.W342(convertedElevationSource.SeparationRange.Max - convertedElevationSource.SeparationRange.Min, heightModel.Name));
		}
		if (unknownSystem && heightModel is HeightGrid)
		{
			list.Add(GeodesyMessages.W1260(heightModel.Name));
		}
		list.Add(GeodesyMessages.I341(text4));
		return new Applied(convertedElevationSource, o.Offset, text4, list, convertedElevationSource);
	}

	private static string VerticalOfCompound(string crsText)
	{
		if (string.IsNullOrWhiteSpace(crsText))
		{
			return "";
		}
		try
		{
			CompoundCrs cc = CrsParser.Parse(crsText) as CompoundCrs;
			return cc != null && cc.Vertical != null ? cc.Vertical.Id : "";
		}
		catch (Exception ex) when (ex is CrsException || ex is ArgumentException)
		{
			return "";
		}
	}

	private static IHeightModel NamedCatalogueGrid(string name)
	{
		GeoidGrid g = GeoidCatalog.ByFile(name);
		if (g == null)
		{
			return null;
		}
		HeightGrid hg = GeoidStore.TryLoad(g);
		if (hg == null)
		{
			throw new CrsException(Bi.T("the grid " + g.File + " (" + MegaBytes(g.Bytes) + " MB, " + g.VerticalName + ") has not been downloaded: it comes from " + GeoidStore.Host + " and is fetched only with your consent (terra grids get " + g.File + " --online, or the Height conversion grid setting in Rhino)", "la grille " + g.File + " (" + MegaBytes(g.Bytes) + " Mo, " + g.VerticalName + ") n'a pas été téléchargée : elle vient de " + GeoidStore.Host + " et n'est récupérée qu'avec votre accord (terra grids get " + g.File + " --online, ou le réglage Grille de conversion des hauteurs dans Rhino)"));
		}
		return hg;
	}

	private static string MegaBytes(long bytes)
	{
		return (bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture);
	}

	/// <summary>The text of E342 when the stated height system has no model that is ready: what is known for the place, what a download would add, what else can be done.</summary>
	private static string NoModelText(string stated, (double Lon, double Lat)? where)
	{
		string tail = Bi.T("Other ways: state the height system EPSG:5773 if the heights are EGM96 ones, give a grid file of your own (Height conversion grid), choose EGM96 in that setting as an approximation of this system (decimetres to more than a metre of error), or keep the heights as supplied.", "Autres possibilités : indiquez le système EPSG:5773 si les altitudes sont des altitudes EGM96, donnez votre propre fichier de grille (Grille de conversion des hauteurs), choisissez EGM96 dans ce réglage comme approximation de ce système (erreur de quelques décimètres à plus d'un mètre), ou gardez les hauteurs telles que fournies.");
		if (where.HasValue)
		{
			HeightMethod m = HeightMethods.Resolve(stated, where.Value.Lon, where.Value.Lat);
			if (m != null && m.Grid != null)
			{
				return Bi.T("the height system '" + stated + "' has no model ready, but the grid " + m.Grid.File + " (" + MegaBytes(m.Grid.Bytes) + " MB, " + m.AccuracyText + ", " + m.Grid.Country + ") covers this place and can be downloaded from " + GeoidStore.Host + " with your consent: terra grids get " + m.Grid.File + " --online. " + tail,
					"le système altimétrique '" + stated + "' n'a pas de modèle prêt, mais la grille " + m.Grid.File + " (" + MegaBytes(m.Grid.Bytes) + " Mo, " + m.AccuracyIn(true) + ", " + m.Grid.Country + ") couvre ce lieu et peut être téléchargée depuis " + GeoidStore.Host + " avec votre accord : terra grids get " + m.Grid.File + " --online. " + tail);
			}
		}
		// the grids of the place that belong to ANOTHER height system (the country's official one, for example): named, so that a wrong stated system is noticed
		string others = "";
		string othersFr = "";
		if (where.HasValue)
		{
			var near = GeoidCatalog.At(where.Value.Lon, where.Value.Lat).Where(g => g.Countries.Count > 0).Take(3).ToList();
			if (near.Count > 0)
			{
				others = " At this place the catalogue has grids of other height systems: " + string.Join("; ", near.Select(g => g.File + " (" + g.VerticalName + ")")) + " (terra grids list --lon X --lat Y).";
				othersFr = " À ce lieu le catalogue a des grilles d'autres systèmes de hauteurs : " + string.Join(" ; ", near.Select(g => g.File + " (" + g.VerticalName + ")")) + " (terra grids list --lon X --lat Y).";
			}
		}
		return Bi.T("the height system '" + stated + "' has no conversion grid that comes with Terra (they serve EPSG:5720, IGN69 mainland France, EPSG:5721, IGN78 Corsica, and EPSG:5773, EGM96, the world geoid) and none is known for this place in the catalogue of the PROJ-data distribution." + others + " " + tail,
			"le système altimétrique '" + stated + "' n'a pas de grille de conversion livrée avec Terra (elles servent EPSG:5720, IGN69 France métropolitaine, EPSG:5721, IGN78 Corse, et EPSG:5773, EGM96, le géoïde mondial) et aucune n'est connue pour ce lieu dans le catalogue de la distribution PROJ-data." + othersFr + " " + tail);
	}

	/// <summary>Longitude and latitude of the middle of the area (the part of it on the data), or null when the coordinate system of the data is not named.</summary>
	private static (double Lon, double Lat)? PlaceOf(GridInfo info, Aoi? aoi)
	{
		double x0 = Math.Min(info.X(0), info.X(info.Cols - 1));
		double x1 = Math.Max(info.X(0), info.X(info.Cols - 1));
		double y0 = Math.Min(info.Y(0), info.Y(info.Rows - 1));
		double y1 = Math.Max(info.Y(0), info.Y(info.Rows - 1));
		if (aoi != null && Math.Max(x0, aoi.XMin) <= Math.Min(x1, aoi.XMax) && Math.Max(y0, aoi.YMin) <= Math.Min(y1, aoi.YMax))
		{
			x0 = Math.Max(x0, aoi.XMin);
			x1 = Math.Min(x1, aoi.XMax);
			y0 = Math.Max(y0, aoi.YMin);
			y1 = Math.Min(y1, aoi.YMax);
		}
		try
		{
			return ModelCrs.ToLonLat(info.Horizontal, (x0 + x1) / 2.0, (y0 + y1) / 2.0);
		}
		catch (Exception ex) when (ex is CrsException || ex is ArgumentException || ex is TerraException)
		{
			return null;
		}
	}

	/// <summary>
	/// The conversion needs a value of the height model over the whole area (the part of it on the data). When the model does not reach the place, nodes would silently become empty and the build would stop much later with
	/// "the area is empty" (E130), which is not the cause: the cause is named here, with the grid, its extent and the place (E342).
	/// </summary>
	private static void RequireCoverage(ConvertedElevationSource converted, IHeightModel model, GridInfo info, Aoi? aoi)
	{
		double dx0 = Math.Min(info.X(0), info.X(info.Cols - 1));
		double dx1 = Math.Max(info.X(0), info.X(info.Cols - 1));
		double dy0 = Math.Min(info.Y(0), info.Y(info.Rows - 1));
		double dy1 = Math.Max(info.Y(0), info.Y(info.Rows - 1));
		double x0 = dx0;
		double x1 = dx1;
		double y0 = dy0;
		double y1 = dy1;
		if (aoi != null)
		{
			x0 = Math.Max(dx0, aoi.XMin);
			x1 = Math.Min(dx1, aoi.XMax);
			y0 = Math.Max(dy0, aoi.YMin);
			y1 = Math.Min(dy1, aoi.YMax);
			if (x0 > x1 || y0 > y1)
			{
				return; // the area misses the data: that is E130, said by the build with its own cause
			}
		}
		double cx = (x0 + x1) / 2.0;
		double cy = (y0 + y1) / 2.0;
		(double X, double Y)[] samples = { (x0, y0), (x1, y0), (x0, y1), (x1, y1), (cx, cy) };
		int missing = samples.Count(p => !converted.Covers(p.X, p.Y));
		bool block = aoi != null ? missing > 0 : missing == samples.Length;
		if (!block)
		{
			return;
		}
		string place = "";
		try
		{
			(double lon, double lat) = ModelCrs.ToLonLat(info.Horizontal, cx, cy);
			place = Bi.T("longitude " + lon.ToString("F4", CultureInfo.InvariantCulture) + ", latitude " + lat.ToString("F4", CultureInfo.InvariantCulture), "longitude " + lon.ToString("F4", CultureInfo.InvariantCulture).Replace('.', ',') + ", latitude " + lat.ToString("F4", CultureInfo.InvariantCulture).Replace('.', ','));
		}
		catch (Exception ex) when (ex is CrsException || ex is ArgumentException || ex is TerraException)
		{
			place = "";
		}
		string extent = "";
		if (model is HeightGrid g)
		{
			string a = g.Lon0.ToString("F2", CultureInfo.InvariantCulture);
			string b = g.LonMax.ToString("F2", CultureInfo.InvariantCulture);
			string c = g.Lat0.ToString("F2", CultureInfo.InvariantCulture);
			string d = g.LatMax.ToString("F2", CultureInfo.InvariantCulture);
			extent = Bi.T(" (it covers longitude " + a + " to " + b + " and latitude " + c + " to " + d + ")", " (elle couvre les longitudes " + a.Replace('.', ',') + " à " + b.Replace('.', ',') + " et les latitudes " + c.Replace('.', ',') + " à " + d.Replace('.', ',') + ")");
		}
		string where = (place.Length > 0) ? Bi.T("; the middle of the area is at " + place, " ; le milieu de la zone est à " + place) : "";
		string kind = aoi != null ? Bi.T("the whole area", "toute la zone") : Bi.T("the data", "les données");
		throw new TerraException(GeodesyMessages.E342(Bi.T("the " + model.Name + " grid" + extent + " does not cover " + kind + where, "la grille " + model.Name + extent + " ne couvre pas " + kind + where)));
	}
}
