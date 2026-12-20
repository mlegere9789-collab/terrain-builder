using System;
using Terra.Core;

namespace Terra.Verify;

public sealed class KnownSurface
{
	public string Name { get; init; } = "";


	public string Description { get; init; } = "";


	public Func<double, double, double> Height { get; init; } = (double _, double _) => 0.0;


	public double Length { get; init; }

	public double Width { get; init; }

	public double Step { get; init; }

	public double BaseHeight { get; init; } = 100.0;


	public double Integral { get; init; }

	public double Area { get; init; }

	public bool AreaIsClosedForm { get; init; }

	public double MaxHeight { get; init; }

	public Func<double, double> VolumeBound { get; init; } = (double _) => 0.0;


	public Func<double, double> AreaBound { get; init; } = (double _) => 0.0;


	public string BoundBasis { get; init; } = "";


	public double Float32Allowance => Length * Width * MaxHeight * 6E-08 + 1E-09;

	public double ExactVolumeAbove(double baseZ)
	{
		return Integral - baseZ * Length * Width;
	}

	public double VolumeTolerance(double step)
	{
		return VolumeBound(step) + Float32Allowance;
	}

	public double AreaTolerance(double step)
	{
		return AreaBound(step) + Length * Width * (MaxHeight * 6E-08 / step) + 1E-09;
	}

	public ArraySource Build(double x0 = 1059000.0, double yTop = 6306000.0)
	{
		int num = (int)Math.Round(Length / Step) + 1;
		int num2 = (int)Math.Round(Width / Step) + 1;
		GridInfo info = new GridInfo(x0, yTop, Step, 0.0 - Step, num, num2, -9999f, "EPSG:2154", "EPSG:5720");
		double num3 = info.Y(num2 - 1);
		float[] array = new float[(long)num * (long)num2];
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				array[(long)i * (long)num + j] = (float)Height(info.X(j) - x0, info.Y(i) - num3);
			}
		}
		return new ArraySource(info, array);
	}
}
