using System;
using Terra.Core;

namespace Terra.IO.Photos;

public sealed class HomographyMap : IPixelMap
{
	private readonly double[] _h;

	private readonly double[] _inv;

	public string Kind => "projective";

	public double[] Parameters => (double[])_h.Clone();

	public HomographyMap(double[] h8)
	{
		_h = h8;
		double[] array = new double[9]
		{
			h8[0],
			h8[1],
			h8[2],
			h8[3],
			h8[4],
			h8[5],
			h8[6],
			h8[7],
			1.0
		};
		double num = array[0] * (array[4] * array[8] - array[5] * array[7]) - array[1] * (array[3] * array[8] - array[5] * array[6]) + array[2] * (array[3] * array[7] - array[4] * array[6]);
		if (!(Math.Abs(num) > 1E-300))
		{
			throw new TerraException(Messages.E201("degenerate ground control points (the homography is singular)"));
		}
		_inv = new double[9]
		{
			(array[4] * array[8] - array[5] * array[7]) / num,
			(array[2] * array[7] - array[1] * array[8]) / num,
			(array[1] * array[5] - array[2] * array[4]) / num,
			(array[5] * array[6] - array[3] * array[8]) / num,
			(array[0] * array[8] - array[2] * array[6]) / num,
			(array[2] * array[3] - array[0] * array[5]) / num,
			(array[3] * array[7] - array[4] * array[6]) / num,
			(array[1] * array[6] - array[0] * array[7]) / num,
			(array[0] * array[4] - array[1] * array[3]) / num
		};
	}

	public (double x, double y) ToGround(double c, double r)
	{
		double num = _h[6] * c + _h[7] * r + 1.0;
		return (x: (_h[0] * c + _h[1] * r + _h[2]) / num, y: (_h[3] * c + _h[4] * r + _h[5]) / num);
	}

	public (double col, double row) ToPixel(double x, double y)
	{
		double num = _inv[6] * x + _inv[7] * y + _inv[8];
		return (col: (_inv[0] * x + _inv[1] * y + _inv[2]) / num, row: (_inv[3] * x + _inv[4] * y + _inv[5]) / num);
	}
}
