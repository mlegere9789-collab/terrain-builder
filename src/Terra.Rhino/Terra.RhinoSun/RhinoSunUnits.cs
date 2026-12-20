using Rhino;

namespace Terra.RhinoSun;

/// <summary>Metres per model unit for the document's unit system, from a fixed table (never from the RhinoCommon scale helper, so that the value is the same in every Rhino version and testable without Rhino).</summary>
public static class RhinoSunUnits
{
	/// <summary>Metres in one unit of the system; 1 for None/Unset or any system not in the table.</summary>
	/// <summary>Metres in one model unit of the document, including the scale of custom units (QC-4 m-4).</summary>
	public static double MetresPerUnit(RhinoDoc doc)
	{
		return Terra.RhinoBuild.RhinoUnits.MetresPerUnit(doc);
	}

	public static double MetresPerUnit(UnitSystem u)
	{
		// the one table of the plug-in (RhinoUnits); this class keeps its name for the sun code
		return Terra.RhinoBuild.RhinoUnits.MetresPerUnit(u);
	}
}
