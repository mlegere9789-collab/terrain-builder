namespace Terra.IO;

public static class PointCloudSourceExtensions
{
	public static bool IsCompressedLaz(this IPointCloudSource s)
	{
		if (s is PointCloudFile pointCloudFile)
		{
			return pointCloudFile.IsCompressed;
		}
		return false;
	}
}
