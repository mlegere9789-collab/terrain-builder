using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Terra.Sun;

/// <summary>The skyline seen from a point: for each azimuth the highest elevation at which a ray is blocked by the scene (0 when the sky is open down to the horizon).</summary>
public sealed class HorizonProfile
{
	/// <summary>Azimuth step in degrees.</summary>
	public double StepDeg { get; }
	/// <summary>Blocked elevation in degrees for azimuth i * StepDeg.</summary>
	public double[] Elevation { get; }
	public Vec3 Origin { get; }

	private HorizonProfile(double step, double[] elev, Vec3 origin)
	{
		StepDeg = step;
		Elevation = elev;
		Origin = origin;
	}

	/// <summary>Computes the profile with rays every <paramref name="stepDeg"/> in azimuth and <paramref name="elevStepDeg"/> in elevation (the profile is the highest blocked ray, so holes under bridges are respected within that resolution).</summary>
	public static HorizonProfile Compute(ShadowScene scene, SunFrame frame, Vec3 origin, double stepDeg = 1.0, double elevStepDeg = 0.5, double maxDistance = 0.0)
	{
		if (!(stepDeg > 0.0 && stepDeg <= 45.0)) throw new ArgumentOutOfRangeException("stepDeg");
		if (!(elevStepDeg > 0.0 && elevStepDeg <= 10.0)) throw new ArgumentOutOfRangeException("elevStepDeg");
		int n = (int)Math.Round(360.0 / stepDeg);
		var elev = new double[n];
		double reach = maxDistance > 0.0 ? maxDistance : scene.Diagonal * 2.0 + 1.0;
		int levels = (int)Math.Floor(89.5 / elevStepDeg);
		Parallel.For(0, n, i =>
		{
			double az = i * stepDeg;
			double best = 0.0;
			for (int k = levels; k >= 0; k--)
			{
				double el = k * elevStepDeg;
				Vec3 d = frame.Direction(az, el);
				if (!scene.IsClear(origin, d, reach))
				{
					best = el;
					break;
				}
			}
			elev[i] = best;
		});
		return new HorizonProfile(360.0 / n, elev, origin);
	}

	/// <summary>Profile elevation at any azimuth, linearly interpolated.</summary>
	public double At(double azimuthDeg)
	{
		double a = azimuthDeg - 360.0 * Math.Floor(azimuthDeg / 360.0);
		double f = a / StepDeg;
		int i = (int)Math.Floor(f);
		double t = f - i;
		int n = Elevation.Length;
		return Elevation[i % n] * (1.0 - t) + Elevation[(i + 1) % n] * t;
	}

	/// <summary>True when the Sun at the given sky position is above the skyline.</summary>
	public bool IsSunVisible(double azimuthDeg, double elevationDeg)
	{
		return elevationDeg > At(azimuthDeg);
	}
}
