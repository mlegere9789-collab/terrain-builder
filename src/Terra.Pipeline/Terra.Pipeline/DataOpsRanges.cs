using System.Globalization;
using Terra.Core;

namespace Terra.Pipeline;

public static class DataOpsRanges
{
	public const int MaxBlendWidth = 50;

	public const double MinWaterArea = 1000.0;

	public const double MaxWaterArea = 1000000.0;

	public static Msg E192(string setting, string value, string allowed)
	{
		return JobValidator.E192(setting, value, allowed);
	}

	public static void Check(Job job)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		DataOpsOptions dataOps = job.DataOps;
		if (dataOps.Seams.BlendWidth < 0 || dataOps.Seams.BlendWidth > 50)
		{
			throw new TerraException(E192("DataOps.Seams.BlendWidth", dataOps.Seams.BlendWidth.ToString(invariantCulture), $"0 to {50} nodes"));
		}
		if (dataOps.SeaLevel.Detect || dataOps.SeaLevel.Flatten)
		{
			double minAreaM = dataOps.SeaLevel.MinAreaM2;
			if (!(minAreaM >= 1000.0) || !(minAreaM <= 1000000.0))
			{
				throw new TerraException(E192("DataOps.SeaLevel.MinAreaM2", minAreaM.ToString("R", invariantCulture), System.FormattableString.Invariant($"{1000.0:N0} to {1000000.0:N0} m2")));
			}
			if (!(dataOps.SeaLevel.ThresholdM >= 0.0) || !(dataOps.SeaLevel.ThresholdM <= 100.0))
			{
				throw new TerraException(E192("DataOps.SeaLevel.ThresholdM", dataOps.SeaLevel.ThresholdM.ToString("R", invariantCulture), "0 to 100 m"));
			}
		}
	}
}
