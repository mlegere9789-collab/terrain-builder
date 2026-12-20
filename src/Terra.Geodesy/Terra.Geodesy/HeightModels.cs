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

	public static IHeightModel? TryFind(string verticalCrsId)
	{
		lock (Lock)
		{
			if (Models.TryGetValue(verticalCrsId, out IHeightModel value))
			{
				return value;
			}
			string text = ((verticalCrsId == "EPSG:5720") ? "RAF20" : ((!(verticalCrsId == "EPSG:5721")) ? null : "RAC23"));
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
			+ "The grids that come with Terra serve two height systems only (RAF20 for IGN69 EPSG:5720 and RAC23 for IGN78C EPSG:5721); for any other place use the geoid grid published by the national mapping agency or an international model such as EGM2008. "
			+ "Converting between units of the SAME height system (metres, international feet, US survey feet) needs no grid.";
	}
}
