using Terra.Core;

namespace Terra.Verify;

public sealed record SolidSpec(string Kind, double BaseZ = double.NaN, double ShellThickness = 0.0, double PlinthWidth = 0.0, double PlinthHeight = 0.0, double Sheet = 0.0, double MinThickness = 0.0, double RotationDeg = 0.0, bool BaseFeatures = false, bool ShellNormal = false, int ShellSmoothing = 0)
{
	public SolidSpec ToModel(ModelTransform xf)
	{
		double num = xf.Exaggeration * xf.Scale;
		double scale = xf.Scale;
		return this with
		{
			BaseZ = (double.IsNaN(BaseZ) ? double.NaN : ((BaseZ + xf.ZOffset) * num)),
			ShellThickness = ShellThickness * (ShellNormal ? scale : num),
			PlinthWidth = PlinthWidth * scale,
			PlinthHeight = PlinthHeight * num,
			Sheet = Sheet * num,
			MinThickness = MinThickness * num,
			RotationDeg = xf.RotationDeg
		};
	}
}
