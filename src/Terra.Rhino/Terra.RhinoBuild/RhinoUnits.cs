using Rhino;

namespace Terra.RhinoBuild;

/// <summary>The only place that converts between metres and the model units of a Rhino document.</summary>
public static class RhinoUnits
{
	/// <summary>Model units per metre (1000 for a document in millimetres, 1 for metres, 3.28 for feet).</summary>
	public static double ModelUnitsPerMetre(RhinoDoc doc)
	{
		double s = RhinoMath.UnitScale(UnitSystem.Meters, doc.ModelUnitSystem);
		return (s > 0 && !double.IsNaN(s) && !double.IsInfinity(s)) ? s : 1.0;
	}

	public static double ToModel(RhinoDoc doc, double metres) => metres * ModelUnitsPerMetre(doc);

	public static double ToMetres(RhinoDoc doc, double modelUnits) => modelUnits / ModelUnitsPerMetre(doc);
}
