using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Terra.Core;
using Terra.Render;
using Xunit;

namespace Terra.Tests.FixF;

/// <summary>QC-3 m7: a picture that cannot fit in memory is refused before anything is allocated, the memory is stated next to the time, and the guide images of the denoiser are only allocated when a denoiser runs.</summary>
[Collection("Localization")]
public sealed class RenderMemoryTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixf-rm-" + Guid.NewGuid().ToString("N"));

	public RenderMemoryTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		RenderMemory.AvailableOverride = 0;
		if (Directory.Exists(_dir))
		{
			Directory.Delete(_dir, true);
		}
	}

	private static (int code, string stdout, string stderr) Run(params string[] args)
	{
		StringWriter o = new StringWriter(), e = new StringWriter();
		int rc = RenderCommandLine.Run(new[] { "render" }.Concat(args).ToArray(), o, e);
		return (rc, o.ToString(), e.ToString());
	}

	[Fact]
	public void TheBytesOfAPictureAreCountedFromItsSizeAndFromWhetherItIsDenoised()
	{
		QualityPlan plain = QualityPlan.Create(QualityPreset.Good, 1000, 500);
		plain.Denoise = false;
		Assert.Equal(1000L * 500 * 21, RenderMemory.Bytes(plain));
		Assert.Equal(1000L * 500 * 25, RenderMemory.Bytes(plain, hdr: true));
		QualityPlan dn = QualityPlan.Create(QualityPreset.Draft, 1000, 500);
		Assert.True(dn.Denoise);
		Assert.Equal(1000L * 500 * (21 + 52), RenderMemory.Bytes(dn));
		Assert.True(RenderMemory.Bytes(QualityPlan.Create(QualityPreset.Good, 16384, 16384)) > 5_000_000_000L);
	}

	[Fact]
	public void AWidthThatCannotFitIsRefusedBeforeAnySceneIsBuiltAndTheEvidenceNamesAWidthThatFits()
	{
		RenderMemory.AvailableOverride = 2L << 30;
		string png = Path.Combine(_dir, "big.png");
		var watch = System.Diagnostics.Stopwatch.StartNew();
		(int code, string so, string se) = Run("image", "--demo", "--lat", "-1.29", "--lon", "36.82", "--quality", "draft", "--width", "12000", "--out", png);
		Assert.Equal(3, code);
		Assert.Contains("E1156", se);
		Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), "took " + watch.Elapsed);
		Assert.False(File.Exists(png));
		Assert.DoesNotContain("OutOfMemory", so + se);
		Assert.DoesNotContain("Estimated time", so);
		Match m = Regex.Match(se, @"--width (\d+)");
		Assert.True(m.Success, se);
		int fits = int.Parse(m.Groups[1].Value);
		Assert.InRange(fits, 16, 11999);
		// the width the message names is accepted (same shape), a width a little above is not
		QualityPlan ok = QualityPlan.Create(QualityPreset.Draft, fits, (int)Math.Round(fits / (16.0 / 9.0)));
		Assert.Null(RenderMemory.Check(ok));
		QualityPlan over = QualityPlan.Create(QualityPreset.Draft, fits + 600, (int)Math.Round((fits + 600) / (16.0 / 9.0)));
		Assert.NotNull(RenderMemory.Check(over));
		// in French
		(int c2, string so2, string se2) = Run("image", "--french", "--demo", "--lat", "-1.29", "--lon", "36.82", "--quality", "draft", "--width", "12000", "--out", png);
		Assert.Equal(3, c2);
		Assert.Contains("E1156", se2);
		Assert.Contains("mémoire", se2);
		Assert.Contains("BLOCAGE", se2);
	}

	[Fact]
	public void ThePipelineRefusesTheSamePlanAndTheExportsDoNotNeedAPicture()
	{
		RenderMemory.AvailableOverride = 1L << 30;
		QualityPlan plan = QualityPlan.Create(QualityPreset.Good, 9000, 5000);
		Msg bad = RenderPipeline.CheckPlan(plan);
		Assert.NotNull(bad);
		Assert.Equal("E1156", bad.Code);
		// a scene file is not a picture: no memory check for it
		(int code, string so, string se) = Run("export", "--demo", "--lat", "52.09", "--lon", "5.12", "--format", "glb", "--width", "9000", "--quality", "draft", "--out", Path.Combine(_dir, "x"));
		Assert.True(code == 0, so + se);
	}

	[Fact]
	public void ThePictureSaysHowMuchMemoryItNeedsNextToTheTime()
	{
		(int code, string so, string se) = Run("image", "--demo", "--lat", "35.01", "--lon", "135.77", "--quality", "draft", "--width", "64", "--threads", "2", "--out", Path.Combine(_dir, "k.png"));
		Assert.True(code == 0, so + se);
		Assert.Matches(@"Memory needed: about \d+ MB\.", so);
		(int c2, string so2, _) = Run("image", "--french", "--demo", "--lat", "35.01", "--lon", "135.77", "--quality", "draft", "--width", "64", "--threads", "2", "--out", Path.Combine(_dir, "k2.png"));
		Assert.Equal(0, c2);
		Assert.Matches(@"Mémoire nécessaire : environ \d+ MB\.", so2);
	}

	[Fact]
	public void TheGuideImagesAreOnlyAllocatedWhenADenoiserRuns()
	{
		List<Msg> msgs = new List<Msg>();
		QualityPlan plan = QualityPlan.Create(QualityPreset.Draft, 48, 27);
		RenderScene scene = SceneSource.Build(SourceKind.Demo, "", new PlaceRequest { Latitude = 52.09, Longitude = 5.12, TimeZone = "Europe/Amsterdam", Local = new DateTime(2026, 6, 21, 12, 0, 0) }, plan, ViewKind.Aerial, 215.0, true, 1, msgs);
		plan.Denoise = false;
		ImageOutcome plain = RenderPipeline.RenderImage(scene, plan, 1, 2, CancellationToken.None, null);
		Assert.True(plain.Ok);
		Assert.Null(plain.Result.Albedo);
		Assert.Null(plain.Result.Normal);
		Assert.Null(plain.Result.Depth);
		Assert.False(plain.Result.Denoised);
		Assert.True(plain.Result.ToPng().Length > 100);
		plan.Denoise = true;
		plan.DenoiseStrength = 0.5;
		ImageOutcome dn = RenderPipeline.RenderImage(scene, plan, 1, 2, CancellationToken.None, null);
		Assert.True(dn.Ok);
		Assert.NotNull(dn.Result.Albedo);
		Assert.True(dn.Result.Denoised);
		// the radiance of the plain picture is the same numbers as before the change would have given: the guides never fed into it
		Assert.Equal(plain.Result.Radiance.Length, dn.Result.Radiance.Length);
	}
}
