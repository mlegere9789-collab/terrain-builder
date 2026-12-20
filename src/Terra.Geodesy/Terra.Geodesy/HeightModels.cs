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

	public static IHeightModel Find(string verticalCrsId)
	{
		return TryFind(verticalCrsId) ?? throw new CrsException("No height model is available for " + verticalCrsId + ". Converting between ellipsoidal heights and IGN69 altitudes needs the IGN quasi-geoid grid (RAF20): place fr_ign_RAF20.tif in the Data folder next to the plug-in (or set TERRA_GRID_DIR), or register a grid with HeightModels.Register. See docs/HEIGHT_GRIDS.md.");
	}
}
