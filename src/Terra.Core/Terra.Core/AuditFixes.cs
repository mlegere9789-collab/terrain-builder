using System.Collections.Generic;

namespace Terra.Core;

public static class AuditFixes
{
	private static readonly Dictionary<string, (string label, string[] settings)> Table = new Dictionary<string, (string, string[])>
	{
		["A-04"] = ("fix.resample", new string[1] { "DataOps.Resample.Policy=Bilinear" }),
		["A-09"] = ("fix.overlap", new string[1] { "OverlapRule=NewestEdition" }),
		["A-11"] = ("fix.nodata", new string[1] { "Surface.Nodata=Idw" }),
		["A-13"] = ("fix.spikes", new string[2] { "DataOps.Smoothing.Method=Median", "DataOps.Smoothing.Strength=1" }),
		["A-14"] = ("fix.water", new string[1] { "DataOps.SeaLevel.Detect=true" }),
		// every point of a file that was never classified is class 0: the ground cannot be picked, so class 0 is used as well (FixZ); the report says so
		["A-22"] = ("fix.allclasses", new string[1] { "Points.Classes=0,2,66,9" })
	};

	public static IEnumerable<string> Ids => Table.Keys;

	public static bool TryGet(string auditId, out (string label, string[] settings) fix)
	{
		return Table.TryGetValue(auditId, out fix);
	}
}
