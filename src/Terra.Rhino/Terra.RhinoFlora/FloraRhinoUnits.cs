using Rhino;
using Terra.Flora;

namespace Terra.RhinoFlora;

/// <summary>Conversion between metres (what the flora library uses) and the units of the open Rhino document. Everything goes through the unit table of the library, never through raw unit-scale calls.</summary>
public static class FloraRhinoUnits
{
	/// <summary>Model units in one metre.</summary>
	public static double UnitsPerMetre(RhinoDoc doc)
	{
		if (doc.ModelUnitSystem == UnitSystem.CustomUnits)
		{
			double perMetre = Terra.RhinoBuild.RhinoUnits.UnitsPerMetre(doc, out bool assumed);
			if (assumed)
			{
				throw new System.ArgumentException("document units \"CustomUnits\" have no readable length (set the model units in Document Properties first)");
			}
			return perMetre;
		}
		return 1.0 / FloraUnits.MetresPerUnit(doc.ModelUnitSystem.ToString());
	}

	public static bool HasLength(RhinoDoc doc)
	{
		if (doc.ModelUnitSystem == UnitSystem.CustomUnits)
		{
			Terra.RhinoBuild.RhinoUnits.UnitsPerMetre(doc, out bool assumed);
			return !assumed;
		}
		return FloraUnits.Known(doc.ModelUnitSystem.ToString());
	}
}
