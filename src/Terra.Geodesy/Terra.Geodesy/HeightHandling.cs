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
		string text3 = (stated.Length == 0) ? (userGrid ? "" : "EPSG:5720") : stated;
		bool isFrench = text3 == "EPSG:5720" || text3 == "EPSG:5721";
		// a height model that was registered for the stated height system (HeightModels.Register: a grid the person gave) serves it like a grid file
		bool registered = stated.Length > 0 && !isFrench && HeightModels.TryFind(stated) != null;
		if (o.Mode == HeightMode.EllipsoidalToIgn69 && !isFrench && !userGrid && !registered)
		{
			text3 = "EPSG:5720";
		}
		if (o.Mode == HeightMode.Ign69ToEllipsoidal && !isFrench && !userGrid && !registered)
		{
			throw new TerraException(GeodesyMessages.E342(Bi.T("the source height system '" + text3 + "' has no conversion grid that comes with Terra (they serve EPSG:5720, IGN69 mainland France, and EPSG:5721, IGN78 Corsica)", "le système altimétrique source '" + text3 + "' n'a pas de grille de conversion livrée avec Terra (elles servent EPSG:5720, IGN69 France métropolitaine, et EPSG:5721, IGN78 Corse)")));
		}
		IHeightModel heightModel;
		try
		{
			heightModel = ((o.Grid.Length == 0) ? HeightModels.Find(text3) : ((!File.Exists(o.Grid)) ? (HeightGrid.TryLoadDefault(o.Grid) ?? throw new CrsException("grid '" + o.Grid + "' not found")) : HeightGrid.FromFile(o.Grid, text3)));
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
		string system = (text3 == "EPSG:5721") ? "IGN78 (Corsica)" : ((text3 == "EPSG:5720") ? "IGN69" : "normal");
		string text4 = (flag ? ("ellipsoidal heights converted to " + system + " altitudes") : (system + " altitudes converted to ellipsoidal heights")) + $" with {heightModel.Name} (N from {convertedElevationSource.SeparationRange.Min.ToString("0.000", CultureInfo.InvariantCulture)} to {convertedElevationSource.SeparationRange.Max.ToString("0.000", CultureInfo.InvariantCulture)} m over the data){text}";
		if (convertedElevationSource.SeparationRange.Max - convertedElevationSource.SeparationRange.Min > 0.001)
		{
			list.Add(GeodesyMessages.W342(convertedElevationSource.SeparationRange.Max - convertedElevationSource.SeparationRange.Min, heightModel.Name));
		}
		list.Add(GeodesyMessages.I341(text4));
		return new Applied(convertedElevationSource, o.Offset, text4, list, convertedElevationSource);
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
