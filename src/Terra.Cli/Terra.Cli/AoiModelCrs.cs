using System;
using System.Linq;
using Terra.Core;

namespace Terra.Cli;

/// <summary>
/// The coordinate system of the MODEL that an imported boundary is converted to: the one the command line names (--model-crs), else the one the job names (Place.Crs, else the first source that states one). Never a country
/// default: with none of them the import stops with E201 and says how to name it (QC-6 neutrality review; the import used to take a French system when nothing was given).
/// </summary>
internal static class AoiModelCrs
{
	public static string Of(string given, Job job)
	{
		if (!string.IsNullOrWhiteSpace(given))
		{
			return given.Trim();
		}
		if (job != null)
		{
			if (!string.IsNullOrWhiteSpace(job.Place.Crs))
			{
				return job.Place.Crs.Trim();
			}
			JobSource named = job.Sources.FirstOrDefault(s => !string.IsNullOrWhiteSpace(s.Crs));
			if (named != null)
			{
				return named.Crs.Trim();
			}
		}
		throw new TerraException(Messages.E201(Bi.T("the coordinate system of the model is not named: give --model-crs EPSG:n, or --job with a job that names it (Place.Crs, or the CRS of a source)", "le système de coordonnées du modèle n'est pas nommé : donnez --model-crs EPSG:n, ou --job avec un job qui le nomme (Place.Crs, ou le CRS d'une source)")));
	}
}
