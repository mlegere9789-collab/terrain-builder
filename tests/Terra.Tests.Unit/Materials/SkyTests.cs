using System;
using System.Linq;
using Terra.Materials;
using Xunit;

namespace Terra.Tests.Materials;

public class SkyTests
{
	private static readonly System.Collections.Generic.Dictionary<string, SkyImage> Cache = new System.Collections.Generic.Dictionary<string, SkyImage>();

	private static SkyImage Sky(string id, int width = 512)
	{
		string key = id + width;
		lock (Cache)
		{
			SkyImage i;
			if (!Cache.TryGetValue(key, out i))
			{
				i = SkyBaker.Bake(SkyLibrary.Get(id), width);
				Cache[key] = i;
			}
			return i;
		}
	}

	private static double Lum(SkyImage s, int x, int y)
	{
		int i = (y * s.Width + x) * 3;
		return 0.2126 * s.Rgb[i] + 0.7152 * s.Rgb[i + 1] + 0.0722 * s.Rgb[i + 2];
	}

	[Fact]
	public void TheSetHasAtLeastTwelveSkiesWithBothLanguages()
	{
		Assert.True(SkyLibrary.All.Count >= 12);
		Assert.Equal(SkyLibrary.All.Count, SkyLibrary.All.Select(s => s.Id).Distinct().Count());
		foreach (SkySpec s in SkyLibrary.All)
		{
			Assert.Matches("^[a-z0-9][a-z0-9-]{0,47}$", s.Id);
			Assert.False(string.IsNullOrWhiteSpace(s.NameEn));
			Assert.False(string.IsNullOrWhiteSpace(s.NameFr));
			Assert.True(s.KeywordsEn.Length >= 2 && s.KeywordsFr.Length >= 2);
		}
		Assert.NotNull(SkyLibrary.Find("clear-noon"));
		Assert.Null(SkyLibrary.Find("nope"));
	}

	[Theory]
	[MemberData(nameof(Data.AllSkyIds), MemberType = typeof(Data))]
	public void EverySkyBakesToFiniteNonNegativeValues(string id)
	{
		SkyImage s = Sky(id);
		Assert.Equal(512, s.Width);
		Assert.Equal(256, s.Height);
		foreach (float v in s.Rgb)
		{
			Assert.True(!float.IsNaN(v) && !float.IsInfinity(v) && v >= 0f);
		}
		Assert.True(s.MaxValue > 0f);
	}

	[Theory]
	[MemberData(nameof(Data.AllSkyIds), MemberType = typeof(Data))]
	public void TheImageHasNoSeamAtTheLeftAndRightEdges(string id)
	{
		SkyImage s = Sky(id);
		double edge = 0.0;
		double interior = 0.0;
		int rows = 0;
		for (int y = 8; y < s.Height / 2 - 8; y++)
		{
			edge += Math.Abs(Lum(s, 0, y) - Lum(s, s.Width - 1, y));
			interior += Math.Abs(Lum(s, 100, y) - Lum(s, 101, y)) + Math.Abs(Lum(s, 300, y) - Lum(s, 301, y)) + Math.Abs(Lum(s, 200, y) - Lum(s, 201, y));
			rows++;
		}
		double peak = Math.Max(1e-6, Enumerable.Range(0, s.Height / 2).Max(y => Lum(s, 0, y)));
		// the image wraps: the step across the join is no bigger than typical steps (or tiny against the peak)
		Assert.True(edge / rows <= interior / rows / 3.0 * 3.0 + peak * 0.02 + 1e-5, id + " edge " + edge / rows + " interior " + interior / rows / 3.0);
	}

	[Fact]
	public void TheBrightestPointIsTheSunInTheRightDirection()
	{
		foreach (string id in new[] { "clear-noon", "clear-morning", "clear-afternoon", "golden-hour", "winter-low-sun" })
		{
			SkySpec spec = SkyLibrary.Get(id);
			SkyImage s = Sky(id, 1024);
			int bx = 0, by = 0;
			double best = -1;
			for (int y = 0; y < s.Height; y++)
			{
				for (int x = 0; x < s.Width; x++)
				{
					double l = Lum(s, x, y);
					if (l > best)
					{
						best = l;
						bx = x;
						by = y;
					}
				}
			}
			Vec3 d = s.DirectionOf(bx, by);
			Vec3 sun = SkyBaker.SunDirection(spec);
			double angle = Math.Acos(Math.Min(1.0, d.Dot(sun))) * 180.0 / Math.PI;
			Assert.True(angle < 1.0, id + " sun is " + angle + " degrees from where it should be");
			Assert.True(best > 1000.0, id + " the sun is far brighter than the sky: " + best);
		}
	}

	[Fact]
	public void SunAzimuthIsClockwiseFromNorthWithNorthInTheCentre()
	{
		SkySpec east = SkyLibrary.Get("clear-noon").Clone();
		east.SunAzimuthDeg = 90;
		east.SunElevationDeg = 30;
		SkyImage s = SkyBaker.Bake(east, 512);
		int bx = 0;
		double best = -1;
		int y = (int)((90.0 - 30.0) / 180.0 * s.Height);
		for (int x = 0; x < s.Width; x++)
		{
			double l = Lum(s, x, y);
			if (l > best)
			{
				best = l;
				bx = x;
			}
		}
		// north is the middle column, east is a quarter turn to the right
		Assert.InRange(bx, (int)(s.Width * 0.75) - 4, (int)(s.Width * 0.75) + 4);
		Vec3 d = s.DirectionOf(s.Width / 2, s.Height / 2);
		Assert.True(d.Y > 0.99, "centre looks north");
	}

	[Fact]
	public void SunEnergyMatchesAClearDay()
	{
		SkySpec spec = SkyLibrary.Get("clear-noon");
		SkyImage s = Sky("clear-noon", 2048);
		// integrate the bright disc: radiance times solid angle of each pixel
		double e = 0.0;
		double threshold = 2000.0;
		for (int y = 0; y < s.Height; y++)
		{
			double th = (y + 0.5) / s.Height * Math.PI;
			double omega = (2.0 * Math.PI / s.Width) * (Math.PI / s.Height) * Math.Sin(th);
			for (int x = 0; x < s.Width; x++)
			{
				double l = Lum(s, x, y);
				if (l > threshold)
				{
					Vec3 d = s.DirectionOf(x, y);
					e += l * omega * Math.Max(0.0, d.Z);
				}
			}
		}
		// back to lux: output units are 8 kcd/m2, so lux = value * 8 * 1000 * sr
		double lux = e * 8.0 * 1000.0;
		Assert.InRange(lux, 60000.0, 120000.0);
	}

	[Fact]
	public void ClearSkyIsBlueAtTheZenithAndWarmAtLowSun()
	{
		SkyImage noon = Sky("clear-noon", 1024);
		int zx = noon.Width / 4;
		int i = (4 * noon.Width + zx) * 3;
		Assert.True(noon.Rgb[i + 2] > noon.Rgb[i], "blue beats red near the zenith");
		SkyImage golden = Sky("golden-hour", 1024);
		// near the sun on the horizon red beats blue
		SkySpec g = SkyLibrary.Get("golden-hour");
		int gx = (int)((g.SunAzimuthDeg / 360.0 + 0.5) % 1.0 * golden.Width);
		int gy = (int)((90.0 - g.SunElevationDeg - 6.0) / 180.0 * golden.Height);
		int j = (gy * golden.Width + gx) * 3;
		Assert.True(golden.Rgb[j] > golden.Rgb[j + 2], "warm glow next to a low sun");
	}

	[Fact]
	public void OvercastIsFlatAndHasNoSunDisc()
	{
		SkyImage s = Sky("overcast", 512);
		double max = 0;
		double min = double.MaxValue;
		for (int y = 8; y < s.Height / 2 - 20; y++)
		{
			for (int x = 0; x < s.Width; x += 8)
			{
				double l = Lum(s, x, y);
				max = Math.Max(max, l);
				min = Math.Min(min, l);
			}
		}
		Assert.True(max / min < 2.5, "overcast sky is nearly uniform around the dome: " + max / min);
		Assert.True(s.MaxValue < 5.0, "no sun disc: " + s.MaxValue);
	}

	[Fact]
	public void PartlyCloudyHasCloudsAndASun()
	{
		SkyImage clear = Sky("clear-noon", 512);
		SkyImage part = Sky("partly-cloudy", 512);
		Func<SkyImage, double> variance = s =>
		{
			double m = 0, m2 = 0;
			int n = 0;
			for (int y = 20; y < s.Height / 2 - 20; y++)
			{
				for (int x = 0; x < s.Width; x += 4)
				{
					double l = Math.Log(1e-4 + Lum(s, x, y));
					m += l;
					m2 += l * l;
					n++;
				}
			}
			m /= n;
			return m2 / n - m * m;
		};
		Assert.True(variance(part) > variance(clear) * 1.2, "clouds add structure");
	}

	[Fact]
	public void NightIsDarkAndHasAMoon()
	{
		SkyImage night = Sky("moonlit-night", 1024);
		SkyImage day = Sky("clear-noon", 1024);
		double nightMean = 0, dayMean = 0;
		for (int y = 10; y < 100; y++)
		{
			for (int x = 0; x < night.Width; x += 5)
			{
				nightMean += Lum(night, x, y);
				dayMean += Lum(day, x, y);
			}
		}
		Assert.True(nightMean < dayMean * 1e-3);
		Assert.True(night.MaxValue > 0.1f && night.MaxValue < 100f, "the moon is bright but not a sun: " + night.MaxValue);
	}

	[Fact]
	public void BelowTheHorizonIsALitGround()
	{
		SkyImage s = Sky("clear-noon", 512);
		double ground = Lum(s, 100, s.Height - 20);
		double sky = Lum(s, 100, s.Height / 4);
		Assert.True(ground > 0.0);
		Assert.True(ground < sky * 2.0);
		// a bright ground reflects more
		SkySpec snow = SkyLibrary.Get("clear-noon").Clone();
		snow.GroundAlbedo = 0.8;
		SkyImage snowy = SkyBaker.Bake(snow, 512);
		Assert.True(Lum(snowy, 100, snowy.Height - 20) > ground * 2.5);
	}

	[Fact]
	public void ExposureScalesLinearly()
	{
		SkySpec a = SkyLibrary.Get("overcast").Clone();
		SkySpec b = a.Clone();
		b.Exposure = 2.0;
		SkyImage ia = SkyBaker.Bake(a, 256);
		SkyImage ib = SkyBaker.Bake(b, 256);
		for (int i = 0; i < ia.Rgb.Length; i += 97)
		{
			Assert.Equal(ia.Rgb[i] * 2.0, ib.Rgb[i], 3);
		}
	}

	[Fact]
	public void BakingIsDeterministicAndSeedChangesClouds()
	{
		SkySpec p = SkyLibrary.Get("partly-cloudy").Clone();
		SkyImage a = SkyBaker.Bake(p, 256);
		SkyImage b = SkyBaker.Bake(p, 256);
		Assert.Equal(a.Rgb, b.Rgb);
		p.Seed = 99;
		SkyImage c = SkyBaker.Bake(p, 256);
		Assert.NotEqual(a.Rgb, c.Rgb);
		Assert.Equal(a.ToRadianceHdr(), b.ToRadianceHdr());
	}

	[Fact]
	public void BadValuesAreSanitised()
	{
		SkySpec s = new SkySpec { SunElevationDeg = 500, SunAzimuthDeg = -90, Turbidity = 99, CloudCover = 7, GroundAlbedo = -2, Exposure = double.NaN }.Sanitised();
		Assert.Equal(90.0, s.SunElevationDeg);
		Assert.Equal(270.0, s.SunAzimuthDeg);
		Assert.Equal(10.0, s.Turbidity);
		Assert.Equal(1.0, s.CloudCover);
		Assert.Equal(0.0, s.GroundAlbedo);
		Assert.Equal(1.0, s.Exposure);
		Assert.Equal(256, SkyBaker.Bake(s, 10).Width);
		Assert.Equal(8192, SkyBaker.Bake(new SkySpec { CloudCover = 1.0, SunElevationDeg = -30 }, 100000, () => false).Width / 1);
	}

	[Fact]
	public void RollingTurnsTheSky()
	{
		SkyImage s = Sky("clear-noon", 512);
		SkyImage r = s.Rolled(90.0);
		Assert.Equal(s.Spec.SunAzimuthDeg + 90.0, r.Spec.SunAzimuthDeg);
		for (int y = 0; y < s.Height; y += 31)
		{
			for (int x = 0; x < s.Width; x += 17)
			{
				int sx = (x - 128 + 512) % 512;
				Assert.Equal(s.Rgb[(y * 512 + sx) * 3], r.Rgb[(y * 512 + x) * 3]);
			}
		}
		Assert.Equal(s.Rgb, s.Rolled(0.0).Rgb);
		Assert.Equal(s.Rgb, s.Rolled(360.0).Rgb);
		Assert.Equal(s.Rgb, s.Rolled(double.NaN).Rgb);
	}

	[Fact]
	public void BakingCanBeCancelled()
	{
		Assert.Throws<OperationCanceledException>(() => SkyBaker.Bake(SkyLibrary.Get("clear-noon"), 1024, () => true));
	}

	[Fact]
	public void PreviewIsAnImageOfTheRightSize()
	{
		SkyImage s = Sky("clear-noon", 512);
		int w, h;
		byte[] rgb = s.PreviewRgb(256, true, out w, out h);
		Assert.Equal(256, w);
		Assert.Equal(128, h);
		Assert.Equal(w * h * 3, rgb.Length);
		Assert.True(rgb.Max() > 200 && rgb.Min() < 100, "auto exposure uses the range");
		byte[] png = s.PreviewPng(256);
		Assert.Equal(137, png[0]);
		SkyImage night = Sky("moonlit-night", 512);
		byte[] nrgb = night.PreviewRgb(256, true, out w, out h);
		Assert.True(nrgb.Average(b => (double)b) > 8, "a night sky is still readable in the preview");
	}
}

public class HdrFormatTests
{
	[Theory]
	[InlineData(8, 4)]
	[InlineData(256, 128)]
	[InlineData(7, 3)]
	[InlineData(33, 5)]
	public void RoundTripKeepsValuesWithinTheRgbeQuantisation(int w, int h)
	{
		float[] px = new float[w * h * 3];
		Random r = new Random(5);
		for (int i = 0; i < px.Length; i += 3)
		{
			double mag = Math.Pow(10.0, r.NextDouble() * 8.0 - 4.0);
			px[i] = (float)(mag * r.NextDouble());
			px[i + 1] = (float)(mag * r.NextDouble());
			px[i + 2] = (float)(mag * r.NextDouble());
		}
		// runs, to exercise the run-length coding
		for (int i = 0; i < Math.Min(px.Length, 60); i++)
		{
			px[i] = 0.5f;
		}
		byte[] file = RadianceHdr.Encode(px, w, h);
		int w2, h2;
		float[] back = RadianceHdr.Decode(file, out w2, out h2);
		Assert.Equal(w, w2);
		Assert.Equal(h, h2);
		for (int i = 0; i < px.Length; i += 3)
		{
			float peak = Math.Max(px[i], Math.Max(px[i + 1], px[i + 2]));
			for (int c = 0; c < 3; c++)
			{
				Assert.True(Math.Abs(px[i + c] - back[i + c]) <= peak / 128.0 + 1e-30, "pixel " + i / 3 + " channel " + c);
			}
		}
	}

	[Fact]
	public void HeaderIsStandard()
	{
		byte[] file = RadianceHdr.Encode(new float[8 * 2 * 3], 8, 2);
		string head = System.Text.Encoding.ASCII.GetString(file, 0, 70);
		Assert.StartsWith("#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n", head);
		Assert.Contains("-Y 2 +X 8", head);
	}

	[Fact]
	public void BlackAndHugeValues()
	{
		float[] px = { 0f, 0f, 0f, 1e30f, 2e30f, 3e30f, 1e-30f, 0f, 0f, 3f, 3f, 3f, 0f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 1f, 1f };
		int w, h;
		float[] back = RadianceHdr.Decode(RadianceHdr.Encode(px, 8, 1), out w, out h);
		Assert.Equal(0f, back[0]);
		Assert.InRange(back[5] / 3e30f, 0.99f, 1.01f);
		Assert.InRange(back[6] / 1e-30f, 0.99f, 1.01f);
		Assert.Equal(0f, back[7]);
	}

	[Fact]
	public void BadFilesAreRejectedNotCrashed()
	{
		int w, h;
		Assert.Throws<System.IO.InvalidDataException>(() => RadianceHdr.Decode(new byte[] { 1, 2, 3 }, out w, out h));
		Assert.Throws<System.IO.InvalidDataException>(() => RadianceHdr.Decode(System.Text.Encoding.ASCII.GetBytes("#?RADIANCE\nFORMAT=32-bit_rle_xyze\n\n-Y 2 +X 2\n"), out w, out h));
		Assert.Throws<System.IO.InvalidDataException>(() => RadianceHdr.Decode(System.Text.Encoding.ASCII.GetBytes("#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y 2 +X 2\n"), out w, out h));
		byte[] ok = RadianceHdr.Encode(new float[16 * 4 * 3], 16, 4);
		for (int cut = 40; cut < ok.Length; cut += 7)
		{
			byte[] part = ok.Take(cut).ToArray();
			try
			{
				RadianceHdr.Decode(part, out w, out h);
			}
			catch (System.IO.InvalidDataException)
			{
			}
		}
		Assert.Throws<ArgumentException>(() => RadianceHdr.Encode(new float[3], 4, 4));
	}
}
