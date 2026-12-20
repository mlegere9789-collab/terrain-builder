namespace Terra.IO;

public sealed class PointCensus
{
	public long Total;

	public long[] ByClass = new long[256];

	public long[] ByReturn = new long[16];

	public long FirstReturns;

	public double MinX = double.MaxValue;

	public double MaxX = double.MinValue;

	public double MinY = double.MaxValue;

	public double MaxY = double.MinValue;

	public double MinZ = double.MaxValue;

	public double MaxZ = double.MinValue;

	public long Withheld;

	public double AreaM2;

	public double PointsPerM2
	{
		get
		{
			if (!(AreaM2 > 0.0))
			{
				return 0.0;
			}
			return (double)Total / AreaM2;
		}
	}

	public double PulsesPerM2
	{
		get
		{
			if (!(AreaM2 > 0.0))
			{
				return 0.0;
			}
			return (double)FirstReturns / AreaM2;
		}
	}
}
