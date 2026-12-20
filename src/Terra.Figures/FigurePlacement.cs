using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Figures;

/// <summary>One figure instance to put in the document, in model-independent terms (metres, degrees).</summary>
public sealed class PlacementItem
{
	public double X;

	public double Y;

	public double Z;

	public double HeadingDeg;

	public double Scale = 1.0;

	public int Variant;

	public bool OnTerrain;
}

/// <summary>Decides the height of each figure from a terrain lookup; no Rhino types so that the rule is tested exactly.</summary>
public static class FigurePlacement
{
	/// <summary>
	/// Sets Z from the terrain at each (x, y). A figure with no terrain below stays at <paramref name="fallbackZ"/>.
	/// Returns the number of figures that could not be put on the terrain.
	/// </summary>
	public static int Resolve(IList<PlacementItem> items, Func<double, double, double?> terrainZ, double fallbackZ, bool snap)
	{
		int missed = 0;
		foreach (PlacementItem it in items)
		{
			if (!snap || terrainZ == null)
			{
				it.Z = fallbackZ;
				it.OnTerrain = false;
				continue;
			}
			double? z = terrainZ(it.X, it.Y);
			if (z.HasValue && M.Finite(z.Value))
			{
				it.Z = z.Value;
				it.OnTerrain = true;
			}
			else
			{
				it.Z = fallbackZ;
				it.OnTerrain = false;
				missed++;
			}
		}
		return missed;
	}

	/// <summary>Rotation about the vertical axis (radians, counter-clockwise) that turns a figure facing +Y to the heading (degrees clockwise from +Y).</summary>
	public static double YawRadians(double headingDeg) => -headingDeg * M.Deg;

	public static List<PlacementItem> FromCrowd(CrowdResult crowd)
	{
		List<PlacementItem> list = new List<PlacementItem>();
		foreach (CrowdMember m in crowd.Members)
		{
			list.Add(new PlacementItem { X = m.X, Y = m.Y, HeadingDeg = m.HeadingDeg, Scale = m.Scale, Variant = m.Variant });
		}
		return list;
	}
}
