namespace Terra.Core;

public sealed class PrinterOptions
{
	public string Profile { get; set; } = "";


	public string CustomProfileJson { get; set; } = "";


	public double UnitsToMm { get; set; } = 1000.0;

}
