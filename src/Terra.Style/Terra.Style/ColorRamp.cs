using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Style;

public class ColorRamp
{
	public string Name { get; }

	public IReadOnlyList<RampStop> Stops { get; }

	public ColorRamp(string name, IEnumerable<RampStop> stops)
	{
		Name = name;
		Stops = stops.OrderBy((RampStop s) => s.Elevation).ToList();
		if (Stops.Count < 2)
		{
			throw new ArgumentException("a ramp needs at least two stops");
		}
	}

	public virtual Rgb At(double z)
	{
		if (z <= Stops[0].Elevation)
		{
			return Stops[0].Color;
		}
		IReadOnlyList<RampStop> stops = Stops;
		if (z >= stops[stops.Count - 1].Elevation)
		{
			IReadOnlyList<RampStop> stops2 = Stops;
			return stops2[stops2.Count - 1].Color;
		}
		int i;
		for (i = 1; Stops[i].Elevation < z; i++)
		{
		}
		RampStop rampStop = Stops[i - 1];
		RampStop rampStop2 = Stops[i];
		return Rgb.Lerp(rampStop.Color, rampStop2.Color, (z - rampStop.Elevation) / (rampStop2.Elevation - rampStop.Elevation));
	}

	public Rgb Banded(double z, double interval, double zmin)
	{
		if (interval <= 0.0)
		{
			return At(z);
		}
		double num = Math.Floor((z - zmin) / interval);
		return At(zmin + (num + 0.5) * interval);
	}

	public static ColorRamp Preset(string name, double zmin, double zmax)
	{
		double s = zmax - zmin;
		if (s <= 0.0)
		{
			s = 1.0;
		}
		switch (name.ToLowerInvariant())
		{
		case "terrain":
		case "reference":
			return new ColorRamp("terrain", new RampStop[6]
			{
				St(0.0, 51, 51, 153),
				St(0.15, 0, 153, 255),
				St(0.25, 0, 204, 102),
				St(0.5, 255, 255, 153),
				St(0.75, 128, 92, 84),
				St(1.0, 255, 255, 255)
			});
		case "classic":
		case "classic-atlas":
			return new ColorRamp("classic-atlas", new RampStop[5]
			{
				St(0.0, 60, 120, 60),
				St(0.25, 140, 180, 90),
				St(0.5, 230, 220, 140),
				St(0.75, 190, 140, 90),
				St(1.0, 250, 250, 250)
			});
		case "gray":
		case "grey":
			return new ColorRamp("gray", new RampStop[2]
			{
				St(0.0, 30, 30, 30),
				St(1.0, 235, 235, 235)
			});
		case "high-contrast":
			return new ColorRamp("high-contrast", new RampStop[5]
			{
				St(0.0, 0, 0, 160),
				St(0.25, 0, 160, 200),
				St(0.5, 255, 255, 0),
				St(0.75, 255, 100, 0),
				St(1.0, 200, 0, 0)
			});
		case "colorblind-safe":
		case "colour-blind-safe":
			return new ColorRamp("colorblind-safe", new RampStop[5]
			{
				St(0.0, 68, 1, 84),
				St(0.25, 59, 82, 139),
				St(0.5, 33, 145, 140),
				St(0.75, 94, 201, 98),
				St(1.0, 253, 231, 37)
			});
		default:
			return new ColorRamp("hypsometric-soft", new RampStop[6]
			{
				St(0.0, 120, 170, 200),
				St(0.08, 150, 190, 160),
				St(0.3, 200, 210, 160),
				St(0.55, 215, 195, 150),
				St(0.8, 190, 165, 140),
				St(1.0, 235, 230, 225)
			});
		}
		RampStop St(double f, int r, int g, int b)
		{
			return new RampStop(zmin + f * s, new Rgb((byte)r, (byte)g, (byte)b));
		}
	}

	public static ColorRamp Custom(string name, IEnumerable<(double z, string hex)> stops)
	{
		return new ColorRamp(name, stops.Select<(double, string), RampStop>(((double z, string hex) s) => new RampStop(s.z, ParseHex(s.hex))));
	}

	public static Rgb ParseHex(string h)
	{
		h = h.TrimStart('#');
		return new Rgb(byte.Parse(h.Substring(0, 2), NumberStyles.HexNumber), byte.Parse(h.Substring(2, 2), NumberStyles.HexNumber), byte.Parse(h.Substring(4, 2), NumberStyles.HexNumber));
	}
}
