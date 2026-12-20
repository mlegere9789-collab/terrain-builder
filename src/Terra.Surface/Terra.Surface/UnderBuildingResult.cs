using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Surface;

public sealed class UnderBuildingResult
{
	public CoverageGrid Grid { get; init; }

	public string Origin { get; init; } = "";


	public string Crs { get; set; } = "EPSG:2154";


	public List<UnderBuildingRegion> Regions { get; } = new List<UnderBuildingRegion>();


	public long CellsAnalysed { get; set; }

	public long CellsInGaps { get; set; }

	public int DiscardedSmall { get; set; }

	public double GapArea => Regions.Sum((UnderBuildingRegion r) => r.Area);

	public double AnalysedArea => (double)CellsAnalysed * Grid.Cell * Grid.Cell;

	public List<string> Notes { get; } = new List<string>();


	public IEnumerable<string> ToLines()
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		int value = Regions.Count((UnderBuildingRegion r) => r.Kind == "UnderBuilding");
		yield return $"{Regions.Count} region(s) without support in the data ({value} under buildings), {GapArea.ToString("0.0", invariantCulture)} m2 of {AnalysedArea.ToString("0.0", invariantCulture)} m2 analysed ({((AnalysedArea > 0.0) ? (100.0 * GapArea / AnalysedArea) : 0.0).ToString("0.00", invariantCulture)} %), cells of {Grid.Cell.ToString("0.###", invariantCulture)} m, source {Origin}" + ((DiscardedSmall > 0) ? $"; {DiscardedSmall} smaller gap(s) ignored" : "");
		foreach (UnderBuildingRegion region in Regions)
		{
			yield return region.ToText();
		}
		foreach (string note in Notes)
		{
			yield return note;
		}
	}
}
