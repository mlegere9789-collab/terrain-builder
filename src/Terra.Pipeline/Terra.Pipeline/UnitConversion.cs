using System;

namespace Terra.Pipeline;

/// <summary>What a preparation converted: the data of a coordinate system in feet (or another unit than the metre) are presented in metres, and the job that asks for them has its own coordinates converted by the same factors. Kept with the preparation's handles.</summary>
public sealed class UnitConversion : IDisposable
{
	/// <summary>Metres per unit of the plan coordinates.</summary>
	public double Horizontal { get; }

	/// <summary>Metres per unit of the heights.</summary>
	public double Vertical { get; }

	public UnitConversion(double horizontal, double vertical)
	{
		Horizontal = horizontal;
		Vertical = vertical;
	}

	public void Dispose()
	{
	}
}
