namespace Terra.Geodesy;

public static class VerticalDatum
{
	public static bool IsEllipsoidal(string id)
	{
		if (id != null)
		{
			int length = id.Length;
			if (length != 9)
			{
				if (length == 11 && id == "ELLIPSOIDAL")
				{
					goto IL_00c2;
				}
			}
			else
			{
				switch (id[8])
				{
				case '9':
					break;
				case '5':
					goto IL_006a;
				case '1':
					goto IL_0079;
				case '7':
					goto IL_0088;
				case '3':
					goto IL_0097;
				case 'D':
					goto IL_00a6;
				default:
					goto IL_00c6;
				}
				if (id == "EPSG:4979")
				{
					goto IL_00c2;
				}
			}
		}
		goto IL_00c6;
		IL_00a6:
		if (id == "ELLIPSOID")
		{
			goto IL_00c2;
		}
		goto IL_00c6;
		IL_00c2:
		return true;
		IL_0079:
		if (id == "EPSG:9781")
		{
			goto IL_00c2;
		}
		goto IL_00c6;
		IL_0097:
		if (id == "EPSG:7683")
		{
			goto IL_00c2;
		}
		goto IL_00c6;
		IL_006a:
		if (id == "EPSG:4965")
		{
			goto IL_00c2;
		}
		goto IL_00c6;
		IL_0088:
		if (id == "EPSG:4937")
		{
			goto IL_00c2;
		}
		goto IL_00c6;
		IL_00c6:
		return false;
	}

	public static bool TryConvert(string from, string to, out string reason)
	{
		reason = "";
		if (from == to)
		{
			return true;
		}
		string text = (IsEllipsoidal(from) ? to : (IsEllipsoidal(to) ? from : null));
		if (text == null)
		{
			reason = $"Conversion between two normal-altitude systems ({from} to {to}) goes through the ellipsoid and needs a grid for each; Terra converts between ellipsoidal heights and one height system at a time (the grids that come with it serve the world geoid EGM96, EPSG:5773, and two national systems, EPSG:5720 and EPSG:5721).";
			return false;
		}
		if (HeightModels.TryFind(text) == null)
		{
			reason = "No conversion grid is available for " + text + ". Give the grid file of this height system (the Height settings, or the folder named by TERRA_GRID_DIR), or list what exists for your place with terra grids list --lon X --lat Y.";
			return false;
		}
		return true;
	}

	public static double Convert(string from, string to, double lonDeg, double latDeg, double z)
	{
		if (!TryConvert(from, to, out string reason))
		{
			throw new CrsException(reason);
		}
		if (from == to)
		{
			return z;
		}
		bool num = IsEllipsoidal(from);
		IHeightModel heightModel = HeightModels.Find(num ? to : from);
		if (!heightModel.TryGetSeparation(lonDeg, latDeg, out var n))
		{
			throw new CrsException($"The point ({lonDeg}, {latDeg}) is outside the {heightModel.Name} grid.");
		}
		if (!num)
		{
			return z + n;
		}
		return z - n;
	}
}
