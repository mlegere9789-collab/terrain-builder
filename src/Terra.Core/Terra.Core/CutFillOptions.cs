namespace Terra.Core;

public sealed class CutFillOptions
{
	public CutFillDesign Design { get; set; }

	public double A { get; set; }

	public double B { get; set; }

	public double C { get; set; }

	public double X0 { get; set; }

	public double Y0 { get; set; }

	[JobPath]
	public string DesignFile { get; set; } = "";

}
