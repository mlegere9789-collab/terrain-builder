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
		["A-14"] = ("fix.water", new string[1] { "DataOps.SeaLevel.Detect=true" })
	};

	public static IEnumerable<string> Ids => Table.Keys;

	public static bool TryGet(string auditId, out (string label, string[] settings) fix)
	{
		return Table.TryGetValue(auditId, out fix);
	}
}
