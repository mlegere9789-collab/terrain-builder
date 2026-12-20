using System.Globalization;
using Terra.Core;

namespace Terra.Pipeline;

public static class UnderBuildingMessages
{
	public static Msg I570(int regions, double area, int underBuildings)
	{
		return new Msg("I570", Severity.Info, $"{regions} region(s) of the terrain model hold no ground point in the data ({area.ToString("0.0", CultureInfo.InvariantCulture)} m2); {underBuildings} of them lie under buildings.", "Derived.UnderBuilding", "The model there is interpolated between the surrounding ground points; do not read heights inside the marked areas as measured.");
	}
}
