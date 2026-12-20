using Rhino;
using Terra.Flora;

namespace Terra.RhinoBuild;

/// <summary>
/// The only place that converts between Rhino's model units and metres. It reads one table (the one of Terra.Flora's FloraUnits, keyed by the names of Rhino's unit systems, so the same value
/// comes out in every Rhino version and without Rhino) and no file calls RhinoMath.UnitScale (a guard test checks that). The sun and the flora shells ask here too.
/// </summary>
public static class RhinoUnits
{
	/// <summary>Metres in one unit of the system, from the table. 1 for None and Unset (the unit is unknown; <see cref="UnitsPerMetre(UnitSystem, out bool)"/> says so).</summary>
	public static double MetresPerUnit(UnitSystem us)
	{
		string name = us.ToString();
		return FloraUnits.Known(name) ? FloraUnits.MetresPerUnit(name) : 1.0;
	}

	/// <summary>Model units in one metre for a unit system. A system with no length unit (None, Unset) and the two that no model uses (Angstroms, Nanometers: almost always a wrongly set document) give 1 with assumed set, so that the caller says "metres assumed".</summary>
	public static double UnitsPerMetre(UnitSystem us, out bool assumed)
	{
		assumed = false;
		// "custom units" carry their scale in the document, which this overload cannot see: the document overload reads it; here the unit is unknown and metres are assumed, loudly
		if (us == UnitSystem.None || us == UnitSystem.Unset || us == UnitSystem.Angstroms || us == UnitSystem.Nanometers || us == UnitSystem.CustomUnits)
		{
			assumed = true;
			return 1.0;
		}
		double m = MetresPerUnit(us);
		if (!(m > 0.0) || double.IsInfinity(m) || double.IsNaN(m))
		{
			assumed = true;
			return 1.0;
		}
		return 1.0 / m;
	}

	/// <summary>Model units in one metre for the document. When the document has no length unit, 1 is returned and assumed is set. A null document (Grasshopper with no Rhino document open) counts as metres.</summary>
	public static double UnitsPerMetre(RhinoDoc doc, out bool assumed)
	{
		if (doc == null)
		{
			assumed = false;
			return 1.0;
		}
		if (doc.ModelUnitSystem == UnitSystem.CustomUnits)
		{
			// the document's own scale ("1 unit = x metres"); never silently metres (QC-4 m-4)
			bool read = doc.GetCustomUnitSystem(true, out string _, out double metresPerCustomUnit);
			return FloraUnits.UnitsPerMetreOfCustom(read, metresPerCustomUnit, out assumed);
		}
		return UnitsPerMetre(doc.ModelUnitSystem, out assumed);
	}

	/// <summary>Metres in one model unit of the document (the document's own scale for custom units).</summary>
	public static double MetresPerUnit(RhinoDoc doc)
	{
		return 1.0 / UnitsPerMetre(doc, out bool _);
	}

	/// <summary>Millimetres in one model unit (what the printer check needs). A unitless document is taken as metres.</summary>
	public static double MillimetresPerUnit(RhinoDoc doc)
	{
		return 1000.0 / UnitsPerMetre(doc, out bool _);
	}

	public static double MillimetresPerUnit(UnitSystem us)
	{
		return 1000.0 / UnitsPerMetre(us, out bool _);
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
