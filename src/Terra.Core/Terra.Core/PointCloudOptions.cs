using System.Collections.Generic;

namespace Terra.Core;

public sealed class PointCloudOptions
{
	public int[] Classes { get; set; } = new int[3] { 2, 66, 9 };


	public bool ExcludeWithheld { get; set; } = true;


	public double Margin { get; set; } = 5.0;


	public double LatticeMm { get; set; } = 1.0;


	public PointThinning Thinning { get; set; }

	public double ThinningCell { get; set; } = 1.0;


	public double RasterStep { get; set; } = 0.5;


	public int? MaxCopcLevel { get; set; }

	public HashSet<int> ClassSet()
	{
		return new HashSet<int>(Classes);
	}
}
