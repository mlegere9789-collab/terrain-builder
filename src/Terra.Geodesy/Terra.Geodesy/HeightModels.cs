using System.Collections.Generic;

namespace Terra.Geodesy;

public static class HeightModels
{
	private static readonly object Lock = new object();

	private static readonly Dictionary<string, IHeightModel> Models = new Dictionary<string, IHeightModel>();

	public static void Register(IHeightModel m)
	{
		lock (Lock)
		{
			Models[m.VerticalCrsId] = m;
		}
	}

	public static void Clear()
	{
		lock (Lock)
		{
			Models.Clear();
		}
	}

	/// <summary>EPSG id of the height system of the world model that comes with Terra: EGM96 height (the geoid model of NGA, 15 arc-minute grid).</summary>
	public const string WorldVerticalCrsId = "EPSG:5773";

	/// <summary>The world geoid that comes with Terra (EGM96, 15 arc-minute grid, public domain): serves every place on Earth, with an accuracy of about 0.5 to 1 m (see docs/HEIGHT_GRIDS.md).</summary>
	public static IHeightModel World => TryFind(WorldVerticalCrsId) ?? throw new CrsException("The embedded world geoid (EGM96) could not be read.");

	/// <summary>
	/// The height model to use for a place when the data do not state their height system: the national model that comes with Terra if the place lies in the country it serves
	/// (a more accurate local choice), otherwise the world geoid. The place decides; no country is ever the default elsewhere.
	/// </summary>
	public static IHeightModel ForPlace(double lonDeg, double latDeg)
	{
		foreach (HeightMethod m in HeightMethods.ForPlace(lonDeg, latDeg))
		{
			if (m.Status == HeightMethodStatus.DownloadNeeded)
			{
				continue;
			}
			IHeightModel model = m.Grid != null ? GeoidStore.TryLoad(m.Grid) : TryFind(m.VerticalCrs);
			if (model != null && model.TryGetSeparation(lonDeg, latDeg, out _))
			{
				return model;
			}
		}
		return World;
	}

	public static IHeightModel? TryFind(string verticalCrsId)
	{
		lock (Lock)
		{
			if (Models.TryGetValue(verticalCrsId, out IHeightModel value))
			{
				return value;
			}
			string text = ((verticalCrsId == "EPSG:5720") ? "RAF20" : ((verticalCrsId == "EPSG:5721") ? "RAC23" : ((verticalCrsId == WorldVerticalCrsId) ? "EGM96" : null)));
			string text2 = text;
			if (text2 != null)
			{
				HeightGrid heightGrid = HeightGrid.TryLoadDefault(text2);
				if (heightGrid != null)
				{
					Models[verticalCrsId] = heightGrid;
					return heightGrid;
				}
			}
			// the same height system in another unit (NAVD88 in metres, US survey feet, international feet) is served by the same grid (QC-11 m-6)
			foreach (string same in HeightMethods.SameDatumIds(verticalCrsId))
			{
				if (same != verticalCrsId && Models.TryGetValue(same, out IHeightModel sameModel))
				{
					return sameModel;
				}
			}
			return null;
		}
	}

	public static IHeightModel Find(string verticalCrsId, string? verticalCrsName = null)
	{
		return TryFind(verticalCrsId) ?? throw new CrsException(MissingMessage(verticalCrsId, verticalCrsName));
	}

	/// <summary>The text of the "no height model" error: built from the height system itself, never from a country (F-03).</summary>
	public static string MissingMessage(string verticalCrsId, string? verticalCrsName = null)
	{
		string label = string.IsNullOrEmpty(verticalCrsName) ? verticalCrsId : (verticalCrsName + " (" + verticalCrsId + ")");
		return "No height model is available for " + label + ". Converting between ellipsoidal heights and this height system needs a geoid or quasi-geoid grid file that covers the place and belongs to this height system, and none is installed. "
			+ "Give Terra the file: in the settings (Height, Grid) or on the command line with --height-grid <file> --height-grid-crs " + verticalCrsId + ". "
			+ "The grids that come with Terra serve three height systems (RAF20 for IGN69 EPSG:5720, RAC23 for IGN78C EPSG:5721 and the world geoid EGM96, EPSG:5773); other national grids are listed by place (terra grids list --lon X --lat Y) and fetched with your consent (terra grids get <file> --online); or use the geoid grid published by the national mapping agency or an international model such as EGM2008. "
			+ "Converting between units of the SAME height system (metres, international feet, US survey feet) needs no grid.";
	}
}
