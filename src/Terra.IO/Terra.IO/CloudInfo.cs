using Terra.Core;

namespace Terra.IO;

public sealed record CloudInfo(string Path, string Name, LasHeader? Header, bool Compressed, bool Copc, string Sha256, string Crs, string CrsBasis, string Vertical, PointCensus? Census, IgnName? NameInfo, Msg? LoadError, long FileLength, string Format = "", long PointCount = 0L, PointBounds? Bounds = null, bool CrsAssumed = false, bool HasClassification = true, int ClasslessAs = 0, long MeshFaces = 0L)
{
	public string Family
	{
		get
		{
			if (!Copc)
			{
				if (!Compressed)
				{
					if (Header == null)
					{
						return Format.Split(' ', ',')[0];
					}
					return "LAS";
				}
				return "LAZ";
			}
			return "COPC";
		}
	}
}
