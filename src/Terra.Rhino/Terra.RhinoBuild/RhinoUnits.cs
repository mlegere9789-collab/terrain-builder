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

	/// <summary>The factor that turns a length in one Rhino unit system into the other (the one call to RhinoMath.UnitScale of the plug-in).</summary>
	public static double Scale(UnitSystem from, UnitSystem to)
	{
		return RhinoMath.UnitScale(from, to);
	}

	public static string Describe(RhinoDoc doc)
	{
		return doc.ModelUnitSystem.ToString();
	}

	/// <summary>Model units per metre (1000 for a document in millimetres, 1 for metres, 3.28 for feet); used by the figures module.</summary>
	public static double ModelUnitsPerMetre(RhinoDoc doc)
	{
		return UnitsPerMetre(doc, out bool _);
	}

	public static double ToModel(RhinoDoc doc, double metres) => metres * ModelUnitsPerMetre(doc);

	public static double ToMetres(RhinoDoc doc, double modelUnits) => modelUnits / ModelUnitsPerMetre(doc);
}
