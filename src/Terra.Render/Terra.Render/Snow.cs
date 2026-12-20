using System;
using System.Collections.Generic;

namespace Terra.Render;

/// <summary>
/// A simple climate of snow and seasons for any place on Earth: sea-level mean temperature by latitude, a yearly swing that grows with latitude and reverses in the south, a lapse of 6.5 degrees per kilometre,
/// a lag of the coldest day behind the solstice. Snow lies where the smoothed temperature stays below freezing. It is an engineering approximation for the look of a picture (documented in docs/RENDER.md), not a forecast.
/// </summary>
public static class SnowClimate
{
	/// <summary>Mean annual temperature at sea level in degrees Celsius.</summary>
	public static double MeanSeaLevelC(double latitude)
	{
		double c = Math.Cos(Math.Min(Math.Abs(latitude), 90.0) * Rm.DegToRad);
		return -24.0 + 51.0 * Math.Pow(c, 1.4);
	}

	/// <summary>Half the difference between the warmest and the coldest month.</summary>
	public static double Swing(double latitude)
	{
		double s = Math.Sin(Math.Min(Math.Abs(latitude), 90.0) * Rm.DegToRad);
		return 1.5 + 19.0 * Math.Pow(s, 1.6);
	}

	/// <summary>Air temperature in degrees Celsius on a day of the year (1..366) at a latitude and height.</summary>
	public static double TemperatureC(double latitude, double elevationM, int dayOfYear)
	{
		double warmest = latitude >= 0.0 ? 202.0 : 20.0;
		double phase = Rm.TwoPi * (dayOfYear - warmest) / 365.0;
		return MeanSeaLevelC(latitude) + Swing(latitude) * Math.Cos(phase) - 6.5 * elevationM / 1000.0;
	}

	/// <summary>Share of level ground covered by snow, 0 to 1, on a date at a place and height (the temperature of the last 20 days decides, so snow lingers after a cold spell).</summary>
	public static double Cover(double latitude, double elevationM, DateTime date)
	{
		double sum = 0.0;
		int n = 0;
		for (int back = 0; back < 20; back += 4)
		{
			DateTime d = date.AddDays(-back);
			sum += TemperatureC(latitude, elevationM, d.DayOfYear);
			n++;
		}
		double t = sum / n;
		return Rm.Smooth(0.0, 1.0, (-t - 1.5) / 8.0);
	}

	/// <summary>Factor 0..1 for how well snow stays on a surface whose normal points up by this cosine (1 flat, 0 vertical).</summary>
	public static double Retention(double normalZ, SceneKind kind)
	{
		double nz = Rm.Clamp(normalZ, -1.0, 1.0);
		if (kind == SceneKind.Terrain || kind == SceneKind.Lawn)
		{
			return Rm.Smooth(0.45, 0.85, nz);
		}
		return Rm.Smooth(0.5, 0.9, nz);
	}
}

/// <summary>Winter whitening and seasonal tint of the scene.</summary>
public static class SeasonLook
{
	/// <summary>How green grass is on a date at a latitude (1 lush, 0 dormant or brown). The tropics stay green; cold and dry seasons are handled by temperature only.</summary>
	public static double Greenness(double latitude, DateTime date)
	{
		double lat = Math.Abs(latitude);
		if (lat < 12.0)
		{
			return 1.0;
		}
		double doy = date.DayOfYear;
		if (latitude < 0)
		{
			doy += 182.5;
			if (doy > 365.0)
			{
				doy -= 365.0;
			}
		}
		double shift = Rm.Clamp((lat - 45.0) * 1.2, -12.0, 25.0);
		double up = Rm.Smooth(95.0 + shift, 135.0 + shift, doy);
		double down = 1.0 - Rm.Smooth(285.0 - shift * 0.6, 335.0 - shift * 0.6, doy);
		double g = Math.Min(up, down);
		if (lat < 25.0)
		{
			g = 0.5 + 0.5 * g;
		}
		return g;
	}

	/// <summary>Multiplier of the grass colour: lush green in the growing season, yellow-brown and paler when dormant.</summary>
	public static Col GrassTint(double latitude, DateTime date)
	{
		double g = Greenness(latitude, date);
		return Col.Lerp(new Col(1.55, 1.15, 0.65), new Col(1.0, 1.0, 1.0), g);
	}

	/// <summary>Sets per-vertex snow on every mesh from the climate: flat surfaces and gentle slopes at the cover of their own height, steep ones less, walls and figures none.</summary>
	/// <returns>The cover at the place's own height (0..1).</returns>
	public static double ApplySnow(RenderScene scene, bool enabled = true)
	{
		double lat = scene.Place.Latitude;
		DateTime date = scene.Place.Local;
		if (!enabled)
		{
			foreach (SceneMesh mm in scene.Meshes)
			{
				mm.Snow = null;
			}
			return 0.0;
		}
		double baseElev = scene.Place.ElevationM;
		scene.Bounds(out V3 bmin, out V3 bmax);
		double zRef = bmin.Z;
		HashSet<int> done = new HashSet<int>();
		foreach (SceneInstance inst in scene.Instances)
		{
			SceneMesh m = scene.Meshes[inst.Mesh];
			if (m.Kind == SceneKind.Figure || m.Kind == SceneKind.Water)
			{
				m.Snow = null;
				continue;
			}
			if (!done.Add(inst.Mesh))
			{
				continue;
			}
			float[] n = m.EnsureNormals();
			float[] snow = new float[m.VertexCount];
			bool any = false;
			for (int i = 0; i < m.VertexCount; i++)
			{
				V3 p = inst.Transform.Point(new V3(m.Pos[3 * i], m.Pos[3 * i + 1], m.Pos[3 * i + 2]));
				V3 nn = inst.Transform.Normal(new V3(n[3 * i], n[3 * i + 1], n[3 * i + 2])).Unit();
				double elev = baseElev + (p.Z - zRef);
				double c = SnowClimate.Cover(lat, elev, date);
				double v = c * SnowClimate.Retention(nn.Z, m.Kind);
				snow[i] = (float)v;
				if (v > 0.002)
				{
					any = true;
				}
			}
			m.Snow = any ? snow : null;
		}
		return SnowClimate.Cover(lat, baseElev, date);
	}

	/// <summary>Makes the ground below the horizon look like the land: the colour of the largest terrain material (after the seasonal tint) becomes the ground tint of the sky, so far hills fade into the land instead of a grey plane.</summary>
	public static void MatchGround(RenderScene scene)
	{
		double best = 0.0;
		int bestMat = -1;
		foreach (SceneInstance inst in scene.Instances)
		{
			SceneMesh m = scene.Meshes[inst.Mesh];
			if (m.Kind != SceneKind.Terrain)
			{
				continue;
			}
			double area = m.SurfaceArea();
			if (area > best && m.TriMaterial.Length > 0)
			{
				best = area;
				bestMat = m.TriMaterial[0];
			}
		}
		if (bestMat < 0)
		{
			return;
		}
		SceneMaterial mat = scene.Materials[bestMat];
		Col c = mat.BaseColor;
		if (mat.AlbedoTexture >= 0)
		{
			SceneTexture t = scene.Textures[mat.AlbedoTexture];
			double r = 0, g = 0, b = 0;
			int n = Math.Max(1, t.Width * t.Height / 64);
			for (int i = 0; i < n; i++)
			{
				int p = (i * 64 % (t.Width * t.Height)) * t.Channels;
				r += Rm.SrgbToLinear(t.Data[p] / 255.0);
				g += Rm.SrgbToLinear(t.Data[p + 1] / 255.0);
				b += Rm.SrgbToLinear(t.Data[p + 2] / 255.0);
			}
			c = new Col(c.R * r / n, c.G * g / n, c.B * b / n);
		}
		double luma = Math.Max(c.Luma, 1e-3);
		scene.Sky.GroundAlbedo = Rm.Clamp(luma * 1.6, 0.05, 0.9);
		scene.Sky.GroundTint = c / luma;
	}

	/// <summary>Tints the materials flagged as seasonal ground cover for the date and latitude. Returns how many materials changed.</summary>
	public static int ApplyGrassTint(RenderScene scene)
	{
		Col tint = GrassTint(scene.Place.Latitude, scene.Place.Local);
		double top = Math.Max(tint.R, Math.Max(tint.G, tint.B));
		tint = new Col(tint.R / top, tint.G / top, tint.B / top);
		int changed = 0;
		foreach (SceneMaterial m in scene.Materials)
		{
			if (!m.SeasonalGround)
			{
				continue;
			}
			Col source = m.Untinted ?? m.BaseColor;
			m.Untinted = source;
			m.BaseColor = new Col(Math.Min(source.R * tint.R, 1.0), Math.Min(source.G * tint.G, 1.0), Math.Min(source.B * tint.B, 1.0));
			changed++;
		}
		return changed;
	}
}
