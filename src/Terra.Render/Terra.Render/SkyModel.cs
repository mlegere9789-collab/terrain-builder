using System;
using Terra.Sun;

namespace Terra.Render;

/// <summary>Everything that decides the light of the sky and the sun, apart from where the sun is.</summary>
public sealed class SkySettings
{
	/// <summary>Atmospheric turbidity, 1.7 (very clean) to 10 (hazy). The Hosek-Wilkie tables cover 1 to 10.</summary>
	public double Turbidity { get; set; } = 2.5;

	/// <summary>Reflectance of the ground that lights the sky from below, 0 to 1.</summary>
	public double GroundAlbedo { get; set; } = 0.25;

	/// <summary>0 = cloudless, 1 = completely overcast (a smooth overcast dome, no sun).</summary>
	public double CloudCover { get; set; }

	/// <summary>Procedural clouds drawn in the sky dome, 0 (none) to 1 (the whole sky). They are seen, reflected and shade surfaces from the sun (<see cref="SkyModel.CloudShadow"/>).</summary>
	public double Clouds { get; set; }

	/// <summary>Which pattern of clouds.</summary>
	public int CloudSeed { get; set; } = 1;

	/// <summary>Distance in metres at which fog hides all but 2 percent of what is behind it (at the lowest point of the scene); 0 = no fog.</summary>
	public double FogVisibilityM { get; set; }

	/// <summary>Earth-Sun distance in astronomical units (scales the sun a little through the year).</summary>
	public double DistanceAu { get; set; } = 1.0;

	/// <summary>Light the scene with the moon instead of the sun (a dim, bluish disc). The light direction given to the sky is then the direction of the moon.</summary>
	public bool Moon { get; set; }

	/// <summary>With <see cref="Moon"/>: the share of the disc that is lit, 0 (new) to 1 (full).</summary>
	public double MoonIlluminatedFraction { get; set; } = 1.0;

	/// <summary>With <see cref="Moon"/>: the angle Sun-Moon-Earth in degrees (0 at full moon, 180 at new moon).</summary>
	public double MoonPhaseAngleDeg { get; set; }

	/// <summary>With <see cref="Moon"/>: unit vector towards the Sun in scene coordinates, which decides which edge of the disc is lit; the zero vector draws the disc full.</summary>
	public V3 MoonSunDirection { get; set; } = V3.Zero;

	/// <summary>When set, the sky has this constant radiance in every direction and there is no sun and no ground (the "furnace" environment used to test energy conservation).</summary>
	public bool Uniform { get; set; }

	public Col UniformRadiance { get; set; } = Col.White;

	/// <summary>Colour of the ground below the horizon (multiplies the lit ground radiance); set from the terrain so that the horizon looks like the land.</summary>
	public Col GroundTint { get; set; } = Col.White;

	/// <summary>Switch the sun disc off (sky only).</summary>
	public bool NoSun { get; set; }

	/// <summary>Switch the sky dome off (sun only, black sky and ground).</summary>
	public bool NoSky { get; set; }

	public SkySettings Clone()
	{
		return (SkySettings)MemberwiseClone();
	}
}

/// <summary>
/// The light of a clear, hazy or overcast day for a sun direction: sky dome radiance (Hosek-Wilkie, scaled to a physical diffuse irradiance), a sun disc and a ground below the horizon.
/// Units: radiance in W/(m2 sr) per colour channel and irradiance in W/m2, as in <see cref="LightModel"/>. The direct and diffuse strengths follow engineering clear-sky relations
/// (Meinel direct normal irradiance with a turbidity factor, Haurwitz global irradiance); they are documented in docs/RENDER.md and are not measurements.
/// </summary>
public sealed class SkyModel
{
	public const double SunAngularRadius = 0.2666 * Rm.DegToRad;

	private readonly HosekWilkie _hw;

	private readonly SkySettings _s;

	private readonly double _skyScale;

	private readonly Col _overcastTint;

	private readonly double _overcastScale;

	private readonly double _cloud;

	private readonly Col _ground;

	/// <summary>Unit vector towards the sun (or the moon).</summary>
	public V3 SunDirection { get; }

	/// <summary>Geometric elevation of the sun's centre in degrees.</summary>
	public double ElevationDeg { get; }

	/// <summary>Irradiance of the sun on a surface facing it, per channel (zero when the sun is below the horizon or switched off).</summary>
	public Col SunIrradiance { get; }

	/// <summary>Radiance of the sun disc, per channel.</summary>
	public Col SunRadiance { get; }

	/// <summary>Diffuse irradiance of the sky on a horizontal plane, per channel.</summary>
	public Col SkyIrradianceHorizontal { get; }

	public SkySettings Settings => _s;

	public bool IsUniform => _s.Uniform;

	public bool HasSun => !SunIrradiance.IsBlack;

	/// <summary>Cosine of the sun disc's angular radius.</summary>
	public static double CosSunRadius => Math.Cos(SunAngularRadius);

	public SkyModel(V3 sunDirection, SkySettings settings)
	{
		_s = (settings ?? new SkySettings()).Clone();
		_s.Turbidity = Rm.Clamp(_s.Turbidity, 1.0, 10.0);
		_s.GroundAlbedo = Rm.Sat(_s.GroundAlbedo);
		_s.CloudCover = Rm.Sat(_s.CloudCover);
		V3 d = sunDirection.Unit();
		if (d.LengthSquared < 0.5)
		{
			d = new V3(0, 0, 1);
		}
		SunDirection = d;
		ElevationDeg = Math.Asin(Rm.Clamp(d.Z, -1.0, 1.0)) / Rm.DegToRad;
		_cloud = _s.CloudCover;
		if (_s.Uniform)
		{
			SunIrradiance = Col.Black;
			SunRadiance = Col.Black;
			SkyIrradianceHorizontal = _s.UniformRadiance * Rm.Pi;
			return;
		}
		double e = ElevationDeg;
		double sinE = Math.Max(0.0, d.Z);
		double dni = DirectNormal(e, _s.Turbidity, _s.DistanceAu);
		double dhi = DiffuseHorizontal(e, _s.Turbidity);
		double sunScale = Math.Pow(1.0 - _cloud, 1.5);
		double phaseFactor = 1.0;
		if (_s.Moon)
		{
			// full moon at the zenith gives about 0.0016 W/m2 (0.25 lux); the phase follows the usual magnitude law of the Moon (0.026 per degree of phase angle and a small fourth-power term),
			// and the light is dimmed by the air it crosses (0.2 magnitudes per air mass)
			double alpha = Rm.Clamp(_s.MoonPhaseAngleDeg, 0.0, 180.0);
			phaseFactor = Math.Pow(10.0, -0.4 * (0.026 * alpha + 4E-9 * Math.Pow(alpha, 4.0)));
			double am = e > 0.0 ? LightModel.AirMass(e) : 38.0;
			double extinction = Math.Pow(10.0, -0.4 * 0.2 * (am - 1.0));
			dni = 0.0016 * phaseFactor * extinction;
			dhi = 0.00001 + 0.00007 * phaseFactor * Math.Max(0.0, Math.Min(1.0, 0.25 + e / 30.0));
			sunScale = 1.0 - 0.8 * _cloud;
		}
		double sunLum = dni * sunScale;
		if (_s.NoSun || e < (_s.Moon ? -0.5667 : -0.8333))
		{
			sunLum = 0.0;
		}
		double cct = _s.Moon ? 4100.0 : LightModel.ColorTemperatureK(Math.Max(e, 0.0));
		LightModel.ColorTemperatureToLinearRgb(cct, out double cr, out double cg, out double cb);
		Col tint = new Col(cr, cg, cb);
		tint = tint / Math.Max(1e-9, tint.Luma);
		SunIrradiance = tint * sunLum;
		SunRadiance = SunIrradiance / (Rm.Pi * Math.Sin(SunAngularRadius) * Math.Sin(SunAngularRadius));
		if (_s.Moon)
		{
			SetUpMoonDisc(d);
		}
		double eClear = Math.Max(e, 0.0);
		_hw = new HosekWilkie(_s.Turbidity, _s.GroundAlbedo, eClear * Rm.DegToRad);
		Col ed = IntegrateDiffuse(_hw, d);
		_skyScale = dhi / Math.Max(1e-12, ed.Luma);
		double ocE = _s.Moon ? dhi : OvercastDiffuse(e);
		_overcastScale = ocE / (Rm.Pi * 7.0 / 9.0);
		_overcastTint = new Col(0.96, 1.0, 1.06);
		_overcastTint = _overcastTint / _overcastTint.Luma;
		if (_s.NoSky)
		{
			SkyIrradianceHorizontal = Col.Black;
		}
		else
		{
			SkyIrradianceHorizontal = Col.Lerp(ed * _skyScale, _overcastTint * ocE, _cloud);
		}
		_stars = StarStrength();
		Col eh = SunIrradiance * sinE + SkyIrradianceHorizontal;
		_ground = _s.NoSky ? Col.Black : eh * _s.GroundTint * (_s.GroundAlbedo / Rm.Pi);
	}

	/// <summary>Direct normal irradiance in W/m2 for a clear sky, scaled for turbidity (2.5 is the reference of the Meinel relation).</summary>
	public static double DirectNormal(double elevationDeg, double turbidity, double distanceAu)
	{
		double dni = LightModel.DirectNormalIrradiance(elevationDeg, distanceAu);
		if (dni <= 0.0)
		{
			return 0.0;
		}
		double am = LightModel.AirMass(elevationDeg);
		return dni * Math.Exp(-0.12 * (turbidity - 2.5) * Math.Pow(am, 0.9));
	}

	/// <summary>Diffuse irradiance on a horizontal plane in W/m2 for a clear sky (Haurwitz global minus the direct part, with a twilight floor and an exponential fall below the horizon).</summary>
	public static double DiffuseHorizontal(double elevationDeg, double turbidity)
	{
		double e = elevationDeg;
		double hazy = 1.0 + 0.25 * (turbidity - 2.5);
		double floorAt0 = 1.7;
		if (e <= 0.0)
		{
			return floorAt0 * Math.Pow(10.0, 0.35 * e) * hazy + 2e-4;
		}
		double sinE = Math.Sin(e * Rm.DegToRad);
		double ghi = 1098.0 * sinE * Math.Exp(-0.057 / sinE);
		double dniH = DirectNormal(e, 2.5, 1.0) * sinE;
		double d = ghi - dniH;
		double floor = floorAt0 + (10.0 - floorAt0) * Rm.Sat(e / 6.0);
		return Math.Max(d, floor) * hazy;
	}

	/// <summary>Diffuse horizontal irradiance under a completely overcast sky in W/m2.</summary>
	public static double OvercastDiffuse(double elevationDeg)
	{
		if (elevationDeg <= 0.0)
		{
			return 1.7 * Math.Pow(10.0, 0.35 * elevationDeg) + 2e-4;
		}
		return 40.0 + 180.0 * Math.Pow(Math.Sin(elevationDeg * Rm.DegToRad), 0.7);
	}

	private static Col IntegrateDiffuse(HosekWilkie hw, V3 sun)
	{
		const int nt = 48;
		const int np = 96;
		double er = 0, eg = 0, eb = 0;
		double sinTs = Math.Sqrt(Math.Max(0.0, 1.0 - sun.Z * sun.Z));
		double azS = Math.Atan2(sun.Y, sun.X);
		for (int i = 0; i < nt; i++)
		{
			double th = (i + 0.5) / nt * (Rm.Pi / 2.0);
			double ct = Math.Cos(th);
			double st = Math.Sin(th);
			double dw = st * (Rm.Pi / 2.0 / nt) * (Rm.TwoPi / np);
			for (int j = 0; j < np; j++)
			{
				double ph = (j + 0.5) / np * Rm.TwoPi;
				double cg = ct * sun.Z + st * sinTs * Math.Cos(ph - azS);
				Col l = hw.Radiance(ct, cg);
				er += l.R * ct * dw;
				eg += l.G * ct * dw;
				eb += l.B * ct * dw;
			}
		}
		return new Col(er, eg, eb);
	}

	/// <summary>Height in metres over which the fog thins to about a third.</summary>
	public const double FogScaleHeightM = 300.0;

	public bool HasFog => _s.FogVisibilityM > 0.0 && !_s.Uniform;

	/// <summary>
	/// What is left of the light <paramref name="radiance"/> that comes from <paramref name="distance"/> metres along <paramref name="dir"/> (infinite for the sky) after the fog, plus the light the fog itself
	/// sends towards the eye (the colour of the clear sky near the horizon in that direction). The density falls with the height above <paramref name="floorZ"/>; at the floor a thing at the visibility distance keeps 2 percent.
	/// </summary>
	public Col ThroughFog(Col radiance, V3 eye, V3 dir, double distance, double floorZ)
	{
		if (!HasFog)
		{
			return radiance;
		}
		double sigma = 3.912 / _s.FogVisibilityM * Math.Exp(-Math.Max(0.0, eye.Z - floorZ) / FogScaleHeightM);
		double rise = dir.Z / FogScaleHeightM;
		double depth;
		if (Math.Abs(rise) < 1e-9)
		{
			depth = sigma * distance;
		}
		else if (double.IsPositiveInfinity(distance))
		{
			depth = rise > 0.0 ? sigma / rise : double.PositiveInfinity;
		}
		else
		{
			depth = sigma * (1.0 - Math.Exp(Math.Min(50.0, -rise * distance))) / rise;
		}
		double through = Math.Exp(-depth);
		V3 level = new V3(dir.X, dir.Y, 0.0);
		level = level.LengthSquared < 1e-12 ? new V3(1, 0, 0.03) : level.Unit() + new V3(0, 0, 0.03);
		return radiance * through + ClearRadiance(level.Unit()) * (1.0 - through);
	}

	/// <summary>How much of the direction is covered by a drawn cloud, 0 to 1.</summary>
	public double CloudAlpha(V3 dir)
	{
		if (_s.Clouds <= 0.0 || _s.Uniform || dir.Z <= 0.0)
		{
			return 0.0;
		}
		// the dome is looked at as a flat cloud layer, so clouds get smaller and flatter towards the horizon
		return Cover(dir.X / (dir.Z + 0.12) * 1.6, dir.Y / (dir.Z + 0.12) * 1.6, dir.Z);
	}

	/// <summary>Height of the cloud layer above z = 0 in metres, used only for the shadows.</summary>
	public const double CloudLayerHeightM = 1500.0;

	/// <summary>Share of the direct light a full cloud takes away.</summary>
	private const double CloudShade = 0.9;

	/// <summary>
	/// Share of the direct light of the sun (or moon) that gets past the drawn clouds to <paramref name="point"/> (scene metres, Z up): 1 in a gap or without clouds. The layer is flat, at
	/// <see cref="CloudLayerHeightM"/>; seen from the scene origin the shadows agree with the clouds drawn around the sun. Depends only on the seed, the amount, the sun and the point.
	/// </summary>
	public double CloudShadow(V3 point)
	{
		V3 s = SunDirection;
		if (_s.Clouds <= 0.0 || _s.Uniform || s.Z <= 0.0)
		{
			return 1.0;
		}
		// slide along the sun ray to z = 0, so that every point of one sun ray has the same shadow
		double along = point.Z / Math.Max(s.Z, 0.05);
		double x = (s.X / (s.Z + 0.12) + (point.X - s.X * along) / CloudLayerHeightM) * 1.6;
		double y = (s.Y / (s.Z + 0.12) + (point.Y - s.Y * along) / CloudLayerHeightM) * 1.6;
		return 1.0 - CloudShade * Cover(x, y, s.Z);
	}

	private double Cover(double x, double y, double z)
	{
		double sum = 0.0, weight = 0.5, total = 0.0;
		for (int octave = 0; octave < 5; octave++)
		{
			sum += weight * ValueNoise(x, y, _s.CloudSeed * 31 + octave);
			total += weight;
			weight *= 0.55;
			x *= 2.03;
			y *= 2.03;
		}
		double n = sum / total;
		double edge = Rm.Lerp(0.78, 0.2, Rm.Sat(_s.Clouds));
		return Rm.Smooth(edge - 0.07, edge + 0.07, n) * Rm.Smooth(0.0, 0.08, z);
	}

	private static double ValueNoise(double x, double y, int seed)
	{
		double fx = Math.Floor(x), fy = Math.Floor(y);
		int ix = (int)fx, iy = (int)fy;
		double tx = x - fx, ty = y - fy;
		tx = tx * tx * (3.0 - 2.0 * tx);
		ty = ty * ty * (3.0 - 2.0 * ty);
		return Rm.Lerp(Rm.Lerp(Hash(ix, iy, seed), Hash(ix + 1, iy, seed), tx), Rm.Lerp(Hash(ix, iy + 1, seed), Hash(ix + 1, iy + 1, seed), tx), ty);
	}

	private static double Hash(int x, int y, int seed)
	{
		unchecked
		{
			uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
			h = (h ^ (h >> 13)) * 1274126177u;
			return (h ^ (h >> 16)) / 4294967296.0;
		}
	}

	/// <summary>Sky, clouds and ground radiance in a direction, without the sun disc.</summary>
	public Col Radiance(V3 dir)
	{
		Col c = ClearRadiance(dir);
		double a = CloudAlpha(dir);
		if (a <= 0.0 || _s.NoSky)
		{
			return c;
		}
		// a cloud is white: it scatters the sun and the sky that reach it, brighter on the side towards the sun
		double toSun = Rm.Sat(V3.Dot(dir, SunDirection));
		Col lit = (SunIrradiance * (0.35 + 0.45 * toSun * toSun * toSun) + SkyIrradianceHorizontal) * (0.8 / Rm.Pi);
		return Col.Lerp(c, lit, a);
	}

	/// <summary>Sky and ground radiance without drawn clouds and without the sun disc.</summary>
	private Col ClearRadiance(V3 dir)
	{
		if (_s.Uniform)
		{
			return _s.UniformRadiance;
		}
		if (_s.NoSky)
		{
			return Col.Black;
		}
		double z = dir.Z;
		Col sky = Col.Black;
		if (z > -0.05)
		{
			double zc = Math.Max(z, 0.0);
			double cg = Rm.Clamp(V3.Dot(dir, SunDirection), -1.0, 1.0);
			Col clear = _hw.Radiance(zc, cg) * _skyScale;
			if (_cloud > 0.0)
			{
				double oc = (1.0 + 2.0 * zc) / 3.0;
				Col over = _overcastTint * (oc * _overcastScale);
				sky = Col.Lerp(clear, over, _cloud);
			}
			else
			{
				sky = clear;
			}
		}
		if (z >= 0.0)
		{
			return sky;
		}
		double w = Rm.Smooth(-0.05, 0.0, z);
		return Col.Lerp(_ground, sky, w);
	}

	private V3 _moonU;

	private V3 _moonV;

	private double _sinPhase;

	private double _cosPhase = 1.0;

	private bool _moonShaped;

	private double _moonLitBoost = 1.0;

	/// <summary>The frame of the moon's disc: u points towards the sun along the sky, v across, so that the lit part is where the point of the disc faces the sun.</summary>
	private void SetUpMoonDisc(V3 moon)
	{
		V3 s = _s.MoonSunDirection;
		if (s.LengthSquared < 0.5)
		{
			return;
		}
		V3 sun = s.Unit();
		V3 u = sun - moon * V3.Dot(sun, moon);
		if (u.LengthSquared < 1e-12)
		{
			// the sun is straight behind or in front of the moon on the sky: any direction will do
			moon.Basis(out V3 t, out V3 b);
			u = t;
		}
		_moonU = u.Unit();
		_moonV = V3.Cross(moon, _moonU);
		double a = Rm.Clamp(_s.MoonPhaseAngleDeg, 0.0, 180.0) * Rm.DegToRad;
		_sinPhase = Math.Sin(a);
		_cosPhase = Math.Cos(a);
		_moonShaped = true;
		// the light that reaches the ground comes from the lit part only, so that part shines brighter than a full disc of the same irradiance would
		_moonLitBoost = 1.0 / Math.Max(0.02, Rm.Sat(_s.MoonIlluminatedFraction));
	}

	/// <summary>True when the direction lies inside the sun disc (for the moon: inside the lit part of the disc).</summary>
	public bool InSunDisc(V3 dir)
	{
		if (!HasSun || V3.Dot(dir, SunDirection) < CosSunRadius)
		{
			return false;
		}
		if (!_moonShaped)
		{
			return true;
		}
		// a point of the disc seen as a point of a sphere: lit when its normal has a positive part along the direction of the sun
		V3 o = dir - SunDirection * V3.Dot(dir, SunDirection);
		double sinR = Math.Sin(SunAngularRadius);
		double x = V3.Dot(o, _moonU) / sinR;
		double y = V3.Dot(o, _moonV) / sinR;
		double r2 = x * x + y * y;
		if (r2 > 1.0)
		{
			return true;
		}
		double z = Math.Sqrt(1.0 - r2);
		return x * _sinPhase + z * _cosPhase > 0.0;
	}

	/// <summary>Sky, ground and (for directions inside the disc) the sun or the lit part of the moon.</summary>
	public Col RadianceWithSun(V3 dir)
	{
		Col c = Radiance(dir);
		if (InSunDisc(dir))
		{
			c = c + SunRadiance * (_moonLitBoost * (1.0 - CloudAlpha(dir)));
		}
		else if (_stars > 0.0 && dir.Z > 0.0)
		{
			double star = StarRadiance(dir);
			if (star > 0.0)
			{
				c = c + new Col(star * _stars * (1.0 - CloudAlpha(dir)) * Rm.Smooth(0.0, 0.1, dir.Z));
			}
		}
		return c;
	}

	private double _stars;

	/// <summary>
	/// How strongly the stars show: none until the sun is 6 degrees below the horizon, fully from 12 degrees; hidden by cloud cover; with the moon as the light, by the sun's real height
	/// (no stars when it is not known), and a moon above the horizon dims them by up to 80 percent at full moon.
	/// </summary>
	private double StarStrength()
	{
		if (_s.Uniform || _s.NoSky)
		{
			return 0.0;
		}
		double sunElevation = ElevationDeg;
		double moonDim = 1.0;
		if (_s.Moon)
		{
			if (_s.MoonSunDirection.LengthSquared < 0.5)
			{
				return 0.0;
			}
			sunElevation = Math.Asin(Rm.Clamp(_s.MoonSunDirection.Unit().Z, -1.0, 1.0)) / Rm.DegToRad;
			if (ElevationDeg > 0.0)
			{
				moonDim = 1.0 - 0.8 * Rm.Sat(_s.MoonIlluminatedFraction);
			}
		}
		return Rm.Smooth(6.0, 12.0, -sunElevation) * Math.Pow(1.0 - _cloud, 1.5) * moonDim;
	}

	private const int StarCells = 128;

	private const double StarRadius = 0.08 * Rm.DegToRad;

	private const double StarPeak = 0.008;

	/// <summary>
	/// A decorative star field, the same in every picture and fixed in scene coordinates (it is not a star catalogue and does not turn through the night): each face of a cube around the viewer
	/// is cut into cells, about 3 in 100 cells hold one star, and faint stars are far more common than bright ones.
	/// </summary>
	private static double StarRadiance(V3 d)
	{
		double ax = Math.Abs(d.X), ay = Math.Abs(d.Y), az = Math.Abs(d.Z);
		int face;
		double major, u, v;
		if (ax >= ay && ax >= az)
		{
			face = d.X > 0.0 ? 0 : 1;
			major = ax;
			u = d.Y;
			v = d.Z;
		}
		else if (ay >= az)
		{
			face = d.Y > 0.0 ? 2 : 3;
			major = ay;
			u = d.X;
			v = d.Z;
		}
		else
		{
			face = d.Z > 0.0 ? 4 : 5;
			major = az;
			u = d.X;
			v = d.Y;
		}
		u /= major;
		v /= major;
		int i = Math.Min(StarCells - 1, (int)((u + 1.0) * 0.5 * StarCells));
		int j = Math.Min(StarCells - 1, (int)((v + 1.0) * 0.5 * StarCells));
		int x = i + face * StarCells;
		if (Hash(x, j, 7001) >= 0.03)
		{
			return 0.0;
		}
		// the star keeps away from the cell's edges, so only its own cell has to be looked at
		double su = (i + 0.2 + 0.6 * Hash(x, j, 7002)) * 2.0 / StarCells - 1.0;
		double sv = (j + 0.2 + 0.6 * Hash(x, j, 7003)) * 2.0 / StarCells - 1.0;
		double du = u - su, dv = v - sv;
		// the angle between the two directions, from their offset on the cube face
		double dot = du * su + dv * sv;
		double angle2 = (du * du + dv * dv - dot * dot / (1.0 + su * su + sv * sv)) / (1.0 + su * su + sv * sv);
		if (angle2 > StarRadius * StarRadius)
		{
			return 0.0;
		}
		double m = Hash(x, j, 7004);
		return StarPeak * (0.08 + 0.92 * m * m * m * m);
	}

	/// <summary>Horizontal illuminance-like total for exposure choices: sun on a horizontal plane plus sky, luminance in W/m2.</summary>
	public double HorizontalIrradianceLuma
	{
		get
		{
			if (_s.Uniform)
			{
				return SkyIrradianceHorizontal.Luma;
			}
			return SunIrradiance.Luma * Math.Max(0.0, SunDirection.Z) + SkyIrradianceHorizontal.Luma;
		}
	}
}
