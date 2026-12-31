using System;
using System.IO;
using Terra.Geodesy;

namespace Terra.Audit;

/// <summary>A .prj file beside a data file that names another coordinate system than the file states itself (fix round AF). The file's own system is the one used; the line says the .prj disagrees.</summary>
public static class PrjCheck
{
	private const long MaxPrjBytes = 65536L;

	/// <summary>How far apart (in the units of the system) the same place may be in the two systems and still count as the same system (realizations of one datum differ by a metre or two).</summary>
	private const double ToleranceUnits = 10.0;

	/// <summary>True when the same place has the same numbers in both systems: names differ between registries (NAD83 / UTM zone 19N, NAD_1983_UTM_Zone_19N), numbers do not.</summary>
	public static bool SameSystem(ICrs a, ICrs b, double[]? extent)
	{
		if (a.Id.Length > 0 && string.Equals(a.Id, b.Id, StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		double x = (extent != null && extent.Length >= 4) ? (extent[0] + extent[1]) / 2.0 : 500000.0;
		double y = (extent != null && extent.Length >= 4) ? (extent[2] + extent[3]) / 2.0 : 4500000.0;
		try
		{
			(double X, double Y, double Z) moved = CrsTransformer.Create(a, b).Transform(x, y);
			return Math.Abs(moved.X - x) <= ToleranceUnits && Math.Abs(moved.Y - y) <= ToleranceUnits;
		}
		catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is CrsException || ex is NotSupportedException)
		{
			return false;
		}
	}

	/// <summary>True when a .prj file next to <paramref name="dataPath"/> resolves to a system other than <paramref name="fileCrs"/> (the id the file states).</summary>
	public static bool Differs(string dataPath, string fileCrs, double[]? extent, out string prjFile, out string prjCrsName)
	{
		prjFile = "";
		prjCrsName = "";
		try
		{
			foreach (string candidate in new[] { Path.ChangeExtension(dataPath, ".prj"), dataPath + ".prj" })
			{
				if (!File.Exists(candidate) || new FileInfo(candidate).Length > MaxPrjBytes)
				{
					continue;
				}
				ICrs? fromPrj = ModelCrs.TryResolve(File.ReadAllText(candidate));
				ICrs? own = ModelCrs.TryResolve(fileCrs);
				if (fromPrj == null || own == null)
				{
					return false;
				}
				if (SameSystem(own, fromPrj, extent))
				{
					return false;
				}
				prjFile = Path.GetFileName(candidate);
				prjCrsName = (fromPrj.Name.Length > 0 ? fromPrj.Name : fromPrj.Id).Replace('_', ' ');
				return true;
			}
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidOperationException || ex is CrsException || ex is NotSupportedException)
		{
		}
		return false;
	}
}
