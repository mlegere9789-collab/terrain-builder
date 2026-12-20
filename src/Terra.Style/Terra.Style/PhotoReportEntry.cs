using System;
using System.Collections.Generic;

namespace Terra.Style;

public sealed class PhotoReportEntry
{
	public string Name { get; set; } = "";


	public string Path { get; set; } = "";


	public string Role { get; set; } = "Ortho";


	public string Format { get; set; } = "";


	public int Width { get; set; }

	public int Height { get; set; }

	public string Georeference { get; set; } = "";


	public string Crs { get; set; } = "";


	public double? RmsMetres { get; set; }

	public double GroundPixelSize { get; set; }

	public double[] Footprint { get; set; } = Array.Empty<double>();


	public double CoveragePercent { get; set; }

	public string Sha256 { get; set; } = "";


	public List<string> Notes { get; set; } = new List<string>();


	public double? CameraRmsPixels { get; set; }

	public string Camera { get; set; } = "";

}
