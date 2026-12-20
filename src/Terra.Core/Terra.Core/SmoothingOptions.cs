namespace Terra.Core;

public sealed class SmoothingOptions
{
	public SmoothingMethod Method { get; set; }

	public double Strength { get; set; } = 1.0;


	public int Iterations { get; set; } = 1;


	public bool Enabled
	{
		get
		{
			if (Method != 0)
			{
				return Strength > 0.0;
			}
			return false;
		}
	}
}
