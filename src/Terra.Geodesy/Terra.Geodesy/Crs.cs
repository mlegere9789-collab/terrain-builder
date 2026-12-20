namespace Terra.Geodesy;

public static class Crs
{
	public const string Lambert93 = "EPSG:2154";

	public const string Igny69 = "EPSG:5720";

	public const string Ign78C = "EPSG:5721";

	public static bool IsKnownHorizontal(string s)
	{
		return s == "EPSG:2154";
	}

	public static bool IsKnown(string s)
	{
		ICrs crs;
		return CrsRegistry.TryGet(s, out crs);
	}

	public static bool IsMainlandVertical(string s)
	{
		return s == "EPSG:5720";
	}
}
