using Rhino;

namespace Terra.RhinoBuild;

/// <summary>The only place that converts between Rhino's model units and metres (every other file asks here instead of calling RhinoMath.UnitScale).</summary>
public static class RhinoUnits
{
	/// <summary>Model units in one metre for the document. When the document has no length unit, 1 is returned and assumed is set.</summary>
	public static double UnitsPerMetre(RhinoDoc doc, out bool assumed)
	{
		UnitSystem us = doc.ModelUnitSystem;
		assumed = false;
		if (us == UnitSystem.None || us == UnitSystem.Unset || us == UnitSystem.Angstroms || us == UnitSystem.Nanometers)
		{
			assumed = true;
			return 1.0;
		}
		double k = RhinoMath.UnitScale(UnitSystem.Meters, us);
		if (!(k > 0.0) || double.IsInfinity(k) || double.IsNaN(k))
		{
			assumed = true;
			return 1.0;
		}
		return k;
	}

	public static string Describe(RhinoDoc doc)
	{
		return doc.ModelUnitSystem.ToString();
	}
}
