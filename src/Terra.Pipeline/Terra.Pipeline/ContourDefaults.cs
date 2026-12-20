using System;
using Terra.Core;

namespace Terra.Pipeline;

/// <summary>
/// The default contour interval of a command, scaled to the relief (QC-4 m-9): the job's own default of 1 is right for a hill of 20 m and absurd for a mountain of 3,000 m (thousands of lines) or a
/// plain of 2 m. When the interval in the job is still that untouched default and the relief is known, the command offers the interval of the quick path (about 25 lines or fewer, in a 1-2-5 series);
/// a value the person has chosen is never changed. The job's default itself stays 1 (the command-line tool and old jobs depend on it).
/// </summary>
public static class ContourDefaults
{
	public static double Suggest(double jobInterval, double reliefMetres)
	{
		double untouched = new StyleOptions().ContourInterval;
		bool personsOwn = jobInterval > 0.0 && Math.Abs(jobInterval - untouched) > 1E-9;
		if (personsOwn)
		{
			return jobInterval;
		}
		if (!(reliefMetres > 0.0) || double.IsInfinity(reliefMetres) || double.IsNaN(reliefMetres))
		{
			return jobInterval > 0.0 ? jobInterval : untouched;
		}
		return QuickPath.ContourIntervalFor(reliefMetres);
	}
}
