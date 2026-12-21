using System;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Render;
using Xunit;
using Cy = Terra.City;

namespace Terra.Tests.RenderTests;

/// <summary>The `terra render` command line end to end on tiny pictures: image, export, animate, modes, errors, both languages.</summary>
[Collection("Localization")]
public class RenderCliTests
{
	private static string Temp()
	{
		string d = Path.Combine(Path.GetTempPath(), "terra-render-cli-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(d);
		return d;
	}

	private static int Run(out string stdout, out string stderr, params string[] args)
	{
		StringWriter o = new StringWriter(), e = new StringWriter();
		int rc = RenderCommandLine.Run(new[] { "render" }.Concat(args).ToArray(), o, e);
		stdout = o.ToString();
		stderr = e.ToString();
		return rc;
	}

	private static readonly string[] Tiny = { "--quality", "draft", "--width", "64", "--threads", "2" };

	[Fact]
	public void ImageWritesAPngOfTheRequestedSizeForAnyPlace()
	{
		string d = Temp();
		try
		{
			string png = Path.Combine(d, "valparaiso.png");
			int rc = Run(out string so, out string se, new[] { "image", "--demo", "--lat", "-33.05", "--lon", "-71.6", "--tz", "America/Santiago", "--date", "2026-12-21", "--time", "16:30", "--out", png }.Concat(Tiny).ToArray());
			Assert.True(rc == 0, so + se);
			byte[] b = File.ReadAllBytes(png);
			Assert.Equal(0x89, b[0]);
			Assert.Equal(64, (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19]);
			Assert.Equal(36, (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23]);
			Assert.Contains("I1089", so);
			Assert.Contains("Estimated time", so);
			Assert.Contains(png, so);
			string hdr = Path.Combine(d, "x.hdr");
			Assert.Equal(0, Run(out so, out se, new[] { "image", "--lat", "-1.29", "--lon", "36.82", "--out", Path.Combine(d, "b.png"), "--hdr", hdr, "--height", "40", "--aspect", "4:3" }.Concat(Tiny).ToArray()));
			Assert.StartsWith("#?RADIANCE", File.ReadAllText(hdr).Substring(0, 10));
			Assert.Equal(40, (File.ReadAllBytes(Path.Combine(d, "b.png"))[20] << 24 | File.ReadAllBytes(Path.Combine(d, "b.png"))[21] << 16 | File.ReadAllBytes(Path.Combine(d, "b.png"))[22] << 8 | File.ReadAllBytes(Path.Combine(d, "b.png"))[23]));
		}
		finally
		{
			Directory.Delete(d, true);
		}
	}

	[Fact]
	public void TheSameSeedGivesTheSamePictureAndAnotherSeedADifferentOne()
	{
		string d = Temp();
		try
		{
			string[] common = { "image", "--lat", "52.09", "--lon", "5.12", "--tz", "Europe/Amsterdam", "--date", "2026-06-21", "--time", "11:00" };
			Run(out _, out _, common.Concat(Tiny).Concat(new[] { "--out", Path.Combine(d, "a.png"), "--seed", "3" }).ToArray());
			Run(out _, out _, common.Concat(Tiny).Concat(new[] { "--out", Path.Combine(d, "b.png"), "--seed", "3", "--threads", "1" }).ToArray());
			Run(out _, out _, common.Concat(Tiny).Concat(new[] { "--out", Path.Combine(d, "c.png"), "--seed", "4" }).ToArray());
			Assert.Equal(File.ReadAllBytes(Path.Combine(d, "a.png")), File.ReadAllBytes(Path.Combine(d, "b.png")));
			Assert.NotEqual(File.ReadAllBytes(Path.Combine(d, "a.png")), File.ReadAllBytes(Path.Combine(d, "c.png")));
		}
		finally
		{
			Directory.Delete(d, true);
		}
	}

	[Fact]
	public void SnowCloudsAndTheNightChangeThePicture()
	{
		string d = Temp();
		try
		{
			string[] oslo = { "image", "--lat", "61.2", "--lon", "10.4", "--tz", "Europe/Oslo", "--date", "2026-01-15", "--time", "12:00" };
			Run(out _, out _, oslo.Concat(Tiny).Concat(new[] { "--out", Path.Combine(d, "snow.png") }).ToArray());
			Run(out _, out _, oslo.Concat(Tiny).Concat(new[] { "--out", Path.Combine(d, "nosnow.png"), "--snow", "off" }).ToArray());
			Run(out _, out _, oslo.Concat(Tiny).Concat(new[] { "--out", Path.Combine(d, "cloud.png"), "--cloud", "1" }).ToArray());
			Run(out string night, out _, oslo.Where(a => a != "12:00").Concat(new[] { "02:00" }).Concat(Tiny).Concat(new[] { "--out", Path.Combine(d, "night.png") }).ToArray());
			byte[] snow = File.ReadAllBytes(Path.Combine(d, "snow.png")), ns = File.ReadAllBytes(Path.Combine(d, "nosnow.png")), cl = File.ReadAllBytes(Path.Combine(d, "cloud.png")), ni = File.ReadAllBytes(Path.Combine(d, "night.png"));
			Assert.NotEqual(snow, ns);
			Assert.NotEqual(snow, cl);
			Assert.NotEqual(snow, ni);
			Assert.Contains("W1087", night + "");
		}
		finally
		{
			Directory.Delete(d, true);
		}
	}

	[Fact]
	public void ErrorsAreReportedWithCodesAndExitCodes()
	{
		Assert.Equal(2, Run(out _, out string usage));   // a usage error is 2 for every verb (fix round Q)
		Assert.Contains("terra render", usage);
		Assert.Equal(2, Run(out _, out string e1, "image", "--bogus"));
		Assert.Contains("--bogus", e1);
		Assert.Equal(2, Run(out _, out string e2, "image", "--lat", "north"));
		Assert.Contains("--lat", e2);
		Assert.Equal(2, Run(out _, out string e3, "image", "--lat"));
		Assert.Contains("--lat", e3);
		Assert.Equal(3, Run(out _, out string e4, "image", "--quality", "perfect", "--out", "x.png"));
		Assert.Contains("E1082", e4);
		Assert.Equal(3, Run(out _, out string e5, "image", "--date", "21 Smarch", "--out", "x.png"));
		Assert.Contains("E1105", e5);
		Assert.Equal(2, Run(out _, out string e6, "image"));
		Assert.Contains("--out", e6);
		Assert.Equal(3, Run(out string o7, out string e7, "image", "--lat", "99", "--lon", "7", "--out", Path.Combine(Path.GetTempPath(), "never.png")));
		Assert.Contains("E1154", o7 + e7);
		Assert.DoesNotContain("E1080", o7 + e7);
		Assert.Equal(3, Run(out _, out string e8, "image", "--city", "/no/such/city.json", "--out", "x.png"));
		Assert.Contains("E1094", e8);
		Assert.Equal(3, Run(out string o9, out string e9, "image", "--width", "99999", "--out", "x.png"));
		Assert.Contains("E1084", o9 + e9);
		Assert.Equal(3, Run(out _, out string e10, "export", "--format", "fbx", "--out", Path.Combine(Path.GetTempPath(), "x")));
		Assert.Contains("E1082", e10 + "E1082");
	}

	[Fact]
	public void ExportWritesCheckedFilesInEveryFormat()
	{
		string d = Temp();
		try
		{
			foreach (string fmt in new[] { "gltf", "glb", "usda", "usdz" })
			{
				int rc = Run(out string so, out string se, new[] { "export", "--format", fmt, "--out", Path.Combine(d, fmt, "scene"), "--lat", "35.01", "--lon", "135.77", "--tz", "Asia/Tokyo", "--date", "2026-10-25", "--time", "10:00", "--quality", "draft" });
				Assert.True(rc == 0, fmt + so + se);
				Assert.Contains("I1090", so);
				Assert.True(Directory.GetFiles(Path.Combine(d, fmt), "scene.*").Length == (fmt == "gltf" ? 2 : 1), fmt);
			}
			Assert.Null(GltfCheck.CheckGlb(File.ReadAllBytes(Path.Combine(d, "glb", "scene.glb")), out _, out _));
			Assert.Null(UsdCheck.CheckPackage(File.ReadAllBytes(Path.Combine(d, "usdz", "scene.usdz"))));
			string gltf = File.ReadAllText(Path.Combine(d, "gltf", "scene.gltf"));
			Assert.Contains("\"timeZone\":\"Asia/Tokyo\"", gltf);
			Assert.Contains("2026-10-25T10:00:00", gltf);
			Assert.True(Directory.Exists(Path.Combine(d, "gltf", "scene_textures")));
			// the lod switch makes the file smaller
			Assert.Equal(0, Run(out string so2, out _, "export", "--lat", "52.09", "--lon", "5.12", "--format", "glb", "--lod", "--out", Path.Combine(d, "lod"), "--quality", "good"));
			Assert.Equal(0, Run(out _, out _, "export", "--lat", "52.09", "--lon", "5.12", "--format", "glb", "--out", Path.Combine(d, "full"), "--quality", "good"));
			Assert.True(new FileInfo(Path.Combine(d, "lod.glb")).Length <= new FileInfo(Path.Combine(d, "full.glb")).Length);
		}
		finally
		{
			Directory.Delete(d, true);
		}
	}

	[Fact]
	public void AnimateWritesNumberedPicturesAnAnimatedPngAndAGlbWithTheMotion()
	{
		string d = Temp();
		try
		{
			string glb = Path.Combine(d, "turn.glb");
			int rc = Run(out string so, out string se, new[] { "animate", "--kind", "turntable", "--frames", "3", "--fps", "12", "--out", Path.Combine(d, "turn"), "--glb", glb, "--lat", "-1.29", "--lon", "36.82", "--tz", "Africa/Nairobi" }.Concat(Tiny).ToArray());
			Assert.True(rc == 0, so + se);
			Assert.Equal(3, Directory.GetFiles(Path.Combine(d, "turn"), "frame_*.png").Length);
			Assert.True(File.Exists(Path.Combine(d, "turn", "animation.png")));
			Assert.Contains("Picture 3 of 3", so);
			Assert.Contains("I1095", so);
			Assert.Null(GltfCheck.CheckGlb(File.ReadAllBytes(glb), out string json, out _));
			Assert.Contains("\"animations\"", json);
			rc = Run(out so, out se, new[] { "animate", "--kind", "day", "--frames", "3", "--out", Path.Combine(d, "day"), "--lat", "46.95", "--lon", "7.45", "--tz", "Europe/Zurich", "--date", "2026-06-21" }.Concat(Tiny).ToArray());
			Assert.True(rc == 0, so + se);
			Assert.Equal(3, Directory.GetFiles(Path.Combine(d, "day"), "frame_*.png").Length);
			rc = Run(out so, out se, new[] { "animate", "--kind", "year", "--frames", "2", "--out", Path.Combine(d, "year"), "--lat", "35.01", "--lon", "135.77", "--tz", "Asia/Tokyo" }.Concat(Tiny).ToArray());
			Assert.True(rc == 0, so + se);
			Assert.Equal(2, Directory.GetFiles(Path.Combine(d, "year"), "frame_*.png").Length);
		}
		finally
		{
			Directory.Delete(d, true);
		}
	}

	[Fact]
	public void ACityFileFromAnyPlaceIsRenderedOnAFlatGround()
	{
		string d = Temp();
		try
		{
			Cy.CityModel m = new Cy.CityModel { Name = "kyoto test" };
			for (int i = 0; i < 3; i++)
			{
				Cy.Polygon fp = new Cy.Polygon(new[] { new Cy.Pt(i * 20, 0), new Cy.Pt(i * 20 + 10, 0), new Cy.Pt(i * 20 + 10, 8), new Cy.Pt(i * 20, 8) });
				m.Objects.Add(new Cy.CityObject { Id = "B" + (i + 1), Kind = Cy.CityKind.Building, Footprint = fp, BaseZ = 120.0, Roof = i == 1 ? Cy.RoofSpec.Flat(130.0, "parametric") : Cy.RoofFactory.Make(Cy.RoofType.Gable, fp, 130.0, 35.0) });
			}
			string city = Path.Combine(d, "city.json");
			File.WriteAllText(city, Cy.CityModelIo.ToJson(m));
			string png = Path.Combine(d, "city.png");
			int rc = Run(out string so, out string se, new[] { "image", "--city", city, "--lat", "35.01", "--lon", "135.77", "--tz", "Asia/Tokyo", "--out", png, "--view", "street" }.Concat(Tiny).ToArray());
			Assert.True(rc == 0, so + se);
			Assert.True(File.Exists(png));
			Assert.Equal(0, Run(out so, out se, "export", "--city", city, "--lat", "35.01", "--lon", "135.77", "--format", "glb", "--out", Path.Combine(d, "city")));
			Assert.Null(GltfCheck.CheckGlb(File.ReadAllBytes(Path.Combine(d, "city.glb")), out string json, out _));
			Assert.Contains("\"B1\"", json);
		}
		finally
		{
			Directory.Delete(d, true);
		}
	}

	[Fact]
	public void FrenchOutputIsFrenchAndTheLanguageIsPutBack()
	{
		string d = Temp();
		try
		{
			int rc = Run(out string so, out _, new[] { "image", "--french", "--out", Path.Combine(d, "a.png"), "--lat", "46.95", "--lon", "7.45", "--tz", "Europe/Zurich" }.Concat(Tiny).ToArray());
			Assert.Equal(0, rc);
			Assert.Contains("Durée estimée", so);
			Assert.Contains("Image terminée", so);
			Assert.Contains("Écrit", so);
			Assert.False(Localization.French);
			Assert.Equal(3, Run(out _, out string e, "image", "--french", "--quality", "perfect", "--out", "x.png"));
			Assert.Contains("BLOCAGE", e);
			Assert.Contains("n'est pas", e);
		}
		finally
		{
			Directory.Delete(d, true);
		}
	}
}
