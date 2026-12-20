namespace Terra.IO.Imaging;

public sealed class GeoTags
{
	public double[]? PixelScale { get; set; }

	public double[]? TiePoints { get; set; }

	public double[]? Transformation { get; set; }

	public bool PixelIsPoint { get; set; }

	public bool RasterTypeKnown { get; set; }

	public int ModelType { get; set; }

	public int ProjectedEpsg { get; set; }

	public int GeographicEpsg { get; set; }

	public string Citation { get; set; } = "";


	public double? NoData { get; set; }

	public string? Wkt { get; set; }

	public bool HasPlacement
	{
		get
		{
			double[] transformation = Transformation;
			if (transformation == null || transformation.Length != 16)
			{
				transformation = PixelScale;
				if (transformation != null && transformation.Length >= 2)
				{
					transformation = TiePoints;
					if (transformation != null)
					{
						return transformation.Length >= 6;
					}
					return false;
				}
				return false;
			}
			return true;
		}
	}
}
