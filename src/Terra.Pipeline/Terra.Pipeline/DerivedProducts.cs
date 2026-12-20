using System.Collections.Generic;
using System.Linq;
using Terra.Style;
using Terra.Surface;

namespace Terra.Pipeline;

public sealed class DerivedProducts
{
	public List<ContourSet> ContourSets { get; } = new List<ContourSet>();


	public List<ContourLabel> Labels { get; } = new List<ContourLabel>();


	public List<SpotHeight> Spots { get; } = new List<SpotHeight>();


	public GridOverlayResult? Grid { get; set; }

	public List<FootprintResult> Footprints { get; } = new List<FootprintResult>();


	public List<SectionProduct> Sections { get; } = new List<SectionProduct>();


	public UnderBuildingResult? UnderBuilding { get; set; }

	public Dictionary<string, int> WaterVertices { get; } = new Dictionary<string, int>();


	public bool ContoursSmoothed => ContourSets.Any((ContourSet c) => c.Smoothed);
}
