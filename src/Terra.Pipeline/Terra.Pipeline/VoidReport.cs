using Terra.Core;

namespace Terra.Pipeline;

public sealed record VoidReport(GridWindow Window, long Nodes, long Nodata, int Holes, long LargestVoid, int MaxDepthNodes, (int Col0, int Row0, int Cols, int Rows)? FullRect)
{
	public double Fraction
	{
		get
		{
			if (Nodes != 0L)
			{
				return (double)Nodata / (double)Nodes;
			}
			return 0.0;
		}
	}

	public double LargestFraction
	{
		get
		{
			if (Nodes != 0L)
			{
				return (double)LargestVoid / (double)Nodes;
			}
			return 0.0;
		}
	}
}
