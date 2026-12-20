using Terra.Core;

namespace Terra.IO;

public sealed record CloudInfo(string Path, string Name, LasHeader? Header, bool Compressed, bool Copc, string Sha256, string Crs, string CrsBasis, string Vertical, PointCensus? Census, IgnName? NameInfo, Msg? LoadError, long FileLength, string Format = "", long PointCount = 0L, PointBounds? Bounds = null, bool CrsAssumed = false, bool HasClassification = true, int ClasslessAs = 0, long MeshFaces = 0L, double HorizontalUnit = 1.0, double VerticalUnit = 1.0, string OriginalCrs = "")
{
	/// <summary>True when the file's own coordinates were in a unit other than the metre and are presented in metres (HorizontalUnit, VerticalUnit: metres per original unit; OriginalCrs: its coordinate system).</summary>
	public bool UnitsConverted => HorizontalUnit != 1.0 || VerticalUnit != 1.0;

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
