using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Terra.Core;

namespace Terra.Geodesy;

public static class HeightHandling
{
	public sealed record Applied(IElevationSource Source, double ZOffset, string Description, IReadOnlyList<Msg> Messages, ConvertedElevationSource? Converted);

	public static Applied Apply(HeightOptions? o, IElevationSource source)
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
		string text3 = (string.IsNullOrEmpty(source.Info.Vertical) ? "EPSG:5720" : source.Info.Vertical);
		if (o.Mode == HeightMode.EllipsoidalToIgn69 && text3 != "EPSG:5720" && text3 != "EPSG:5721")
		{
			text3 = "EPSG:5720";
		}
		if (o.Mode == HeightMode.Ign69ToEllipsoidal && text3 != "EPSG:5720" && text3 != "EPSG:5721")
		{
			throw new TerraException(GeodesyMessages.E342("the source height system '" + text3 + "' has no conversion grid (supported: EPSG:5720 mainland IGN69, EPSG:5721 Corsica IGN78)"));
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
		string text4 = (flag ? ("ellipsoidal heights converted to " + ((text3 == "EPSG:5721") ? "IGN78 (Corsica)" : "IGN69") + " altitudes") : "IGN69 altitudes converted to ellipsoidal heights") + $" with {heightModel.Name} (N from {convertedElevationSource.SeparationRange.Min.ToString("0.000", CultureInfo.InvariantCulture)} to {convertedElevationSource.SeparationRange.Max.ToString("0.000", CultureInfo.InvariantCulture)} m over the data){text}";
		if (convertedElevationSource.SeparationRange.Max - convertedElevationSource.SeparationRange.Min > 0.001)
		{
			list.Add(GeodesyMessages.W342(convertedElevationSource.SeparationRange.Max - convertedElevationSource.SeparationRange.Min, heightModel.Name));
		}
		list.Add(GeodesyMessages.I341(text4));
		return new Applied(convertedElevationSource, o.Offset, text4, list, convertedElevationSource);
	}
}
