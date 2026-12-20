namespace Terra.Core;

public static class FirstRun
{
	public static bool ShouldOffer(Job j)
	{
		if (j.Sources.Count == 0 && j.Images.Count == 0)
		{
			return j.Aoi == null;
		}
		return false;
	}

	public static string Explain(bool french)
	{
		if (!french)
		{
			return "Terrain Builder turns IGN LiDAR HD tiles into a verified 3D terrain model in Rhino.";
		}
		return "Terrain Builder transforme des dalles LiDAR HD de l'IGN en un modèle 3D vérifié dans Rhino.";
	}
}
