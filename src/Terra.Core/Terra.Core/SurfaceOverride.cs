namespace Terra.Core;

public sealed class SurfaceOverride
{
	public SurfaceMode? Mode { get; set; }

	public double? MaxError { get; set; }

	public DiagonalRule? Diagonal { get; set; }

	public long? FaceBudget { get; set; }

	public NodataPolicy? Nodata { get; set; }

	public SurfaceOptions Apply(SurfaceOptions b)
	{
		return new SurfaceOptions
		{
			Mode = (Mode ?? b.Mode),
			MaxError = (MaxError ?? b.MaxError),
			Diagonal = (Diagonal ?? b.Diagonal),
			FaceBudget = (FaceBudget ?? b.FaceBudget),
			Nodata = (Nodata ?? b.Nodata),
			FillConstant = b.FillConstant,
			MaxFillDistance = b.MaxFillDistance,
			NurbsBlock = b.NurbsBlock,
			NurbsDegree = b.NurbsDegree,
			NurbsOverlap = b.NurbsOverlap,
			Smoothing = b.Smoothing
		};
	}
}
