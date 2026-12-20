using System;
using System.Text.Json.Serialization;

namespace Terra.Core;

public sealed class SolidOptions
{
	public bool Enabled { get; set; } = true;


	public OutputType Output { get; set; }

	public int AutoBrepMaxFaces { get; set; } = 20000;


	public BaseType Base { get; set; }

	[JobCoordinate(JobCoordinateKind.Vertical)]
	public double? BaseElevation { get; set; }

	public double? BaseDepth { get; set; }

	public double ShellThickness { get; set; } = 5.0;


	public double ShellThicknessPrintedMm { get; set; }

	public ShellOffset ShellOffset { get; set; }

	[JsonIgnore]
	public double ModelExaggeration { get; set; } = 1.0;


	public double PlinthWidth { get; set; } = 2.0;


	public double PlinthHeight { get; set; } = 1.0;


	public bool CleanWalls { get; set; } = true;


	public SolidExtras Extras { get; set; } = new SolidExtras();


	public int SplitCols { get; set; } = 1;


	public int SplitRows { get; set; } = 1;


	public double SplitSize { get; set; }

	public SolidOptions ForShellBuild(double thicknessMetres, double exaggeration)
	{
		SolidOptions obj = (SolidOptions)MemberwiseClone();
		obj.ShellThickness = thicknessMetres;
		obj.ShellThicknessPrintedMm = 0.0;
		obj.ModelExaggeration = exaggeration;
		return obj;
	}

	public double ResolveShell(double printScaleDenominator)
	{
		if (!(ShellThicknessPrintedMm > 0.0))
		{
			return ShellThickness;
		}
		return ShellThicknessPrintedMm / 1000.0 * ((printScaleDenominator > 0.0) ? printScaleDenominator : 1.0);
	}

	public double ResolveBase(double lowest)
	{
		double? baseElevation = BaseElevation;
		if (!baseElevation.HasValue)
		{
			double? baseDepth = BaseDepth;
			if (baseDepth.HasValue)
			{
				double valueOrDefault = baseDepth.GetValueOrDefault();
				return lowest - valueOrDefault;
			}
			return Math.Floor(lowest - 5.0);
		}
		return baseElevation.GetValueOrDefault();
	}
}
