using Rhino;

namespace Terra.RhinoSun;

/// <summary>Metres per model unit for the document's unit system, from a fixed table (never from the RhinoCommon scale helper, so that the value is the same in every Rhino version and testable without Rhino).</summary>
public static class RhinoSunUnits
{
	/// <summary>Metres in one unit of the system; 1 for None/Unset or any system not in the table.</summary>
	public static double MetresPerUnit(UnitSystem u)
	{
		switch (u)
		{
			case UnitSystem.Microns: return 1e-6;
			case UnitSystem.Millimeters: return 0.001;
			case UnitSystem.Centimeters: return 0.01;
			case UnitSystem.Decimeters: return 0.1;
			case UnitSystem.Meters: return 1.0;
			case UnitSystem.Dekameters: return 10.0;
			case UnitSystem.Hectometers: return 100.0;
			case UnitSystem.Kilometers: return 1000.0;
			case UnitSystem.Inches: return 0.0254;
			case UnitSystem.Feet: return 0.3048;
			case UnitSystem.Yards: return 0.9144;
			case UnitSystem.Miles: return 1609.344;
			case UnitSystem.NauticalMiles: return 1852.0;
			case UnitSystem.Mils: return 0.0000254;
			case UnitSystem.Angstroms: return 1e-10;
			case UnitSystem.Nanometers: return 1e-9;
			default: return 1.0;
		}
	}
}
