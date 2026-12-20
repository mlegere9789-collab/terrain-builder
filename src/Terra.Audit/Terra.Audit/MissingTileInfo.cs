namespace Terra.Audit;

public sealed record MissingTileInfo(string Key, double XMin, double YMin, double XMax, double YMax, double AoiOverlapM2, double AoiOverlapFraction)
{
	public bool TouchesAoi => AoiOverlapM2 > 0.0;
}
