namespace Terra.Core;

public sealed class ResampleOptions
{
	public ResamplePolicy Policy { get; set; }

	public double TargetStep { get; set; }
}
