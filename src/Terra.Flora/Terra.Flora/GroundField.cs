using System;
using System.Collections.Generic;

namespace Terra.Flora;

/// <summary>A regular grid of ground heights sampled once (for example by ray casting onto the terrain mesh) and read back with bilinear interpolation. Sampling a grid is much cheaper than casting a ray for every lawn vertex or tree.</summary>
public sealed class GroundField
{
	private readonly double _x0;

	private readonly double _y0;

	private readonly double _step;

	private readonly int _nx;

	private readonly int _ny;

	private readonly double[] _z;

	public int Samples => _nx * _ny;

	public int ValidSamples { get; private set; }

	public double Step => _step;

	private GroundField(double x0, double y0, double step, int nx, int ny)
	{
		_x0 = x0;
		_y0 = y0;
		_step = step;
		_nx = nx;
		_ny = ny;
		_z = new double[nx * ny];
	}

	/// <summary>Samples the box [x0,x1] x [y0,y1] (plus one cell of margin) with the given sampler (NaN = no ground). The step grows if the box would need more than maxSamples samples.</summary>
	public static GroundField Build(double x0, double y0, double x1, double y1, double step, Func<double, double, double> sampler, int maxSamples = 250000, Action<int, int> progress = null)
	{
		if (!(step > 0))
		{
			throw new ArgumentOutOfRangeException("step");
		}
		double w = Math.Max(x1 - x0, 1e-9) + 2 * step;
		double h = Math.Max(y1 - y0, 1e-9) + 2 * step;
		double s = step;
		while ((Math.Floor(w / s) + 2) * (Math.Floor(h / s) + 2) > maxSamples)
		{
			s *= 1.25;
		}
		int nx = (int)Math.Floor(w / s) + 2;
		int ny = (int)Math.Floor(h / s) + 2;
		GroundField g = new GroundField(x0 - step, y0 - step, s, nx, ny);
		for (int j = 0; j < ny; j++)
		{
			for (int i = 0; i < nx; i++)
			{
				double z = sampler(g._x0 + i * s, g._y0 + j * s);
				g._z[j * nx + i] = FM.Finite(z) ? z : double.NaN;
				if (FM.Finite(z))
				{
					g.ValidSamples++;
				}
			}
			if (progress != null)
			{
				progress(j + 1, ny);
			}
		}
		return g;
	}

	private double Z(int i, int j)
	{
		i = FM.Clamp(i, 0, _nx - 1);
		j = FM.Clamp(j, 0, _ny - 1);
		return _z[j * _nx + i];
	}

	/// <summary>Ground height at (x, y); NaN outside the sampled box or where no ground was found nearby. When some corners of the cell have no ground the remaining ones are averaged with distance weights.</summary>
	public double At(double x, double y)
	{
		double fx = (x - _x0) / _step;
		double fy = (y - _y0) / _step;
		if (fx < 0 || fy < 0 || fx > _nx - 1 || fy > _ny - 1)
		{
			return double.NaN;
		}
		int i = Math.Min((int)Math.Floor(fx), _nx - 2);
		int j = Math.Min((int)Math.Floor(fy), _ny - 2);
		if (i < 0)
		{
			i = 0;
		}
		if (j < 0)
		{
			j = 0;
		}
		double tx = fx - i;
		double ty = fy - j;
		double z00 = Z(i, j);
		double z10 = Z(i + 1, j);
		double z01 = Z(i, j + 1);
		double z11 = Z(i + 1, j + 1);
		if (!double.IsNaN(z00) && !double.IsNaN(z10) && !double.IsNaN(z01) && !double.IsNaN(z11))
		{
			return (z00 * (1 - tx) + z10 * tx) * (1 - ty) + (z01 * (1 - tx) + z11 * tx) * ty;
		}
		double sw = 0;
		double sz = 0;
		double[] zs = new double[] { z00, z10, z01, z11 };
		double[] dx = new double[] { tx, 1 - tx, tx, 1 - tx };
		double[] dy = new double[] { ty, ty, 1 - ty, 1 - ty };
		for (int k = 0; k < 4; k++)
		{
			if (double.IsNaN(zs[k]))
			{
				continue;
			}
			double d = Math.Sqrt(dx[k] * dx[k] + dy[k] * dy[k]);
			double wgt = 1.0 / Math.Max(d, 1e-6);
			sw += wgt;
			sz += wgt * zs[k];
		}
		return sw > 0 ? sz / sw : double.NaN;
	}

	public Func<double, double, double> AsFunc()
	{
		return At;
	}
}
