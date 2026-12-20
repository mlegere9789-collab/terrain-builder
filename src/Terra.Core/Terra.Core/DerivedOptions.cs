using System.Collections.Generic;

namespace Terra.Core;

public sealed class DerivedOptions
{
	public ContourOptions Contours { get; set; } = new ContourOptions();


	public LabelOptions Labels { get; set; } = new LabelOptions();


	public SpotHeightOptions Spot { get; set; } = new SpotHeightOptions();


	public GridLineOptions Grid { get; set; } = new GridLineOptions();


	public CurvatureOptions Curvature { get; set; } = new CurvatureOptions();


	public List<SectionSpec> Sections { get; set; } = new List<SectionSpec>();


	[JobPath]
	public List<string> Footprints { get; set; } = new List<string>();


	public UnderBuildingOptions UnderBuilding { get; set; } = new UnderBuildingOptions();

}
