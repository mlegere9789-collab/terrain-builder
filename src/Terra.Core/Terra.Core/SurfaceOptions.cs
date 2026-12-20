namespace Terra.Core;

public sealed class SurfaceOptions
{
	public SurfaceMode Mode { get; set; }

	public DiagonalRule Diagonal { get; set; } = DiagonalRule.BestFit;


	public double MaxError { get; set; } = 0.02;


	public long FaceBudget { get; set; } = 2000000L;


	public NodataPolicy Nodata { get; set; }

	[JobCoordinate(JobCoordinateKind.Vertical)]
	public double FillConstant { get; set; }

	public double MaxFillDistance { get; set; } = 50.0;


	public int NurbsBlock { get; set; } = 33;


	public int NurbsDegree { get; set; } = 3;


	public int NurbsOverlap { get; set; } = 1;


	public double Smoothing { get; set; }

	public MeshPrecision MeshPrecision { get; set; }
}
