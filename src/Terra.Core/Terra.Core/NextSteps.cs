using System.Collections.Generic;

namespace Terra.Core;

public static class NextSteps
{
	public static readonly IReadOnlyList<NextStep> All = new NextStep[3]
	{
		new NextStep("contours", "TerrainContours", "Add contour lines", "Ajouter des courbes de niveau"),
		new NextStep("section", "TerrainSection", "Make a section", "Faire une coupe"),
		new NextStep("export", "TerrainExport", "Export for 3D printing", "Exporter pour l'impression 3D")
	};

	public const string PresetId = "preset";

	public const string ReportId = "report";
}
