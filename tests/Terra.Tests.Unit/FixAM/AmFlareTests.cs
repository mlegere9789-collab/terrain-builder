using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Render;
using Xunit;
using static Terra.Tests.FixAM.AmKit;

namespace Terra.Tests.FixAM;

/// <summary>Lane AM-2: the lens flare of the sun (--flare).</summary>
public sealed class AmFlareTests
{
	/// <summary>The bearing at which the street camera stands so that it looks towards the sun (turned by a few degrees if asked).</summary>
	private static RenderScene Scene(string time, double turn, out string azimuth)
	{
		DateTime local = DateTime.ParseExact("2026-12-21 " + time, "yyyy-MM-dd H:mm", System.Globalization.CultureInfo.InvariantCulture);
		PlaceRequest place = new PlaceRequest { Latitude = -33.05, Longitude = -71.6, TimeZone = "", Local = local };
		QualityPlan plan = QualityPlan.Create(QualityPreset.Draft, 96, 54);
		V3 sun = SceneSource.Build(SourceKind.Demo, "", place, plan, ViewKind.Street, 0.0, true, 1, new List<Terra.Core.Msg>()).SunDirection;
		double az = Math.Atan2(-sun.X, -sun.Y) * 180.0 / Math.PI + turn;
		azimuth = az.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
		return SceneSource.Build(SourceKind.Demo, "", place, plan, ViewKind.Street, az, true, 1, new List<Terra.Core.Msg>());
	}

	/// <summary>The same command with and without --flare.</summary>
	private static ((byte[] Px, int W, int H) Plain, (byte[] Px, int W, int H) Flare) Pair(string time, string azimuth)
	{
		string d = Dir();
		try
		{
			string a = Path.Combine(d, "a.png"), b = Path.Combine(d, "b.png");
			Assert.True(Run(out string t, Demo(time, "image", "--width", "96", "--view", "street", "--azimuth", azimuth, "--out", a)) == 0, t);
			Assert.True(Run(out t, Demo(time, "image", "--width", "96", "--view", "street", "--azimuth", azimuth, "--flare", "--out", b)) == 0, t);
			return (ReadPng(a), ReadPng(b));
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void WithTheSunInThePictureTheFlareBrightensItsSurroundingsAndDarkensNothing()
	{
		RenderScene s = Scene("19:00", 0.0, out string azimuth);
		RenderCamera c = s.Camera;
		V3 f = (c.Target - c.Eye).Unit(), r = V3.Cross(f, c.Up).Unit(), u = V3.Cross(r, f), sun = s.SunDirection;
		double half = Math.Tan(c.FovDeg * Math.PI / 360.0);
		int sx = (int)((1 + V3.Dot(sun, r) / V3.Dot(sun, f) / (half * 96.0 / 54.0)) * 48), sy = (int)((1 - V3.Dot(sun, u) / V3.Dot(sun, f) / half) * 27);
		Assert.True(sx >= 10 && sx < 86 && sy >= 10 && sy < 44, "the test needs the sun well inside the picture: " + sx + ", " + sy);
		var (plain, flare) = Pair("19:00", azimuth);
		double Near((byte[] Px, int W, int H) p) => Cut(p, sx - 8, sy - 8, 17, 17).Average(v => (double)v);
		Assert.True(Near(flare) > Near(plain) + 3.0, "near the sun: " + Near(plain) + " without, " + Near(flare) + " with");
		Assert.All(Enumerable.Range(0, plain.Px.Length), i => Assert.True(flare.Px[i] >= plain.Px[i]));
	}

	[Fact]
	public void WithTheSunBehindTheCameraThereIsNoFlare()
	{
		Scene("19:00", 180.0, out string azimuth);
		var (plain, flare) = Pair("19:00", azimuth);
		Assert.Equal(plain.Px, flare.Px);
	}

	[Fact]
	public void ADarkPictureWithoutSunIsUnchanged()
	{
		var (plain, flare) = Pair("1:00", "0");
		Assert.Equal(plain.Px, flare.Px);
	}

	[Fact]
	public void TheFramesOfAnAnimationAndTheViewsOfABatchHaveTheFlareToo()
	{
		Scene("19:00", 0.0, out string azimuth);
		string d = Dir();
		try
		{
			string views = Path.Combine(d, "v.json");
			File.WriteAllText(views, "{\"views\":[{\"name\":\"sunward\",\"view\":\"street\",\"azimuth\":" + azimuth + "}]}");
			string[][] commands =
			{
				new[] { "animate", "--width", "96", "--view", "street", "--azimuth", azimuth, "--frames", "2" },
				new[] { "batch", "--width", "96", "--views", views },
			};
			foreach (string[] command in commands)
			{
				string plain = Path.Combine(d, command[0]), flare = plain + "-flare";
				Assert.True(Run(out string t, Demo("19:00", command.Concat(new[] { "--out", plain }).ToArray())) == 0, t);
				Assert.True(Run(out t, Demo("19:00", command.Concat(new[] { "--flare", "--out", flare }).ToArray())) == 0, t);
				string first = Path.GetFileName(Directory.GetFiles(plain, "*.png").OrderBy(x => x).First());
				Assert.NotEqual(ReadPng(Path.Combine(plain, first)).Px, ReadPng(Path.Combine(flare, first)).Px);
			}
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void APanoramaHasNoLensAndRefusesTheFlare()
	{
		string d = Dir();
		try
		{
			Assert.Equal(2, Run(out string t, Demo("15:00", "panorama", "--width", "64", "--flare", "--out", Path.Combine(d, "p.png"))));
			Assert.Contains("--flare", t);
			Assert.DoesNotContain("Unknown option", t);
		}
		finally { Directory.Delete(d, true); }
	}
}
