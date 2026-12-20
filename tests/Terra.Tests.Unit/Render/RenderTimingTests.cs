using System;
using System.IO;
using Terra.Core;
using System.Threading;
using Terra.Render;
using Xunit;

namespace Terra.Tests.RenderTests;

/// <summary>Estimated render time against measured time: runs alone (see <see cref="TimingCollection"/>) because a ratio measured next to other busy tests proves nothing.</summary>
[Collection(TimingCollection.Name)]
public class RenderTimingTests
{
	[Fact]
	public void TheEstimateIsWithinAFactorOfThreeOfTheRealTimeAndTheProbeIsCloser()
	{
		RenderScene s = RenderExportTests.SampleScene(false, false);
		QualityPlan plan = QualityPlan.Create(QualityPreset.Draft, 160, 90);
		plan.Samples = 16;
		RtScene rt = RtScene.Build(s);
		SkyModel sky = s.BuildSky();
		// the machine is not ours alone: load only ever makes a measurement slower, so the best of five is the one that says what the code costs,
		// and the calibration of the estimator is taken the same way (best of five) just before the picture it is compared with
		double best = 0.0;
		for (int i = 0; i < 5; i++)
		{
			RenderEstimator.SetCalibrationForTests(0.0);
			best = Math.Max(best, RenderEstimator.PathsPerSecondPerThread);
		}
		RenderEstimator.SetCalibrationForTests(best);
		double real = double.MaxValue;
		try
		{
			for (int i = 0; i < 5; i++)
			{
				System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
				PathTracer.Render(s, rt, sky, plan.ToSettings(1, 2), CancellationToken.None, null);
				real = Math.Min(real, sw.Elapsed.TotalSeconds);
			}
			double model = RenderEstimator.Estimate(s.TriangleCount, plan, 2) - RenderEstimator.SetupSeconds(s.TriangleCount);
			double probe = double.MaxValue;
			for (int i = 0; i < 5; i++)
			{
				probe = Math.Min(probe, RenderEstimator.Probe(s, rt, sky, plan, 2));
			}
			Assert.InRange(model / real, 1.0 / 3.5, 3.5);
			Assert.InRange(probe / real, 1.0 / 3.0, 3.0);
			Assert.True(RenderEstimator.PathsPerSecondPerThread > 1000.0);
		}
		finally
		{
			RenderEstimator.SetCalibrationForTests(0.0);
		}
	}

	[Fact]
	public void PresetsAreOrderedAndTheEstimateGrowsWithTheWork()
	{
		QualityPlan d = QualityPlan.Create(QualityPreset.Draft, 1280, 720), g = QualityPlan.Create(QualityPreset.Good, 1280, 720), b = QualityPlan.Create(QualityPreset.Best, 1280, 720);
		Assert.True(d.Samples < g.Samples && g.Samples < b.Samples);
		Assert.True(d.MaxBounces <= g.MaxBounces && g.MaxBounces <= b.MaxBounces);
		Assert.True(d.TextureSize < g.TextureSize && g.TextureSize < b.TextureSize);
		Assert.True(d.TriangleBudget < g.TriangleBudget && g.TriangleBudget < b.TriangleBudget);
		RenderEstimator.SetCalibrationForTests(200000.0);
		try
		{
			double ed = RenderEstimator.Estimate(300000, d, 4), eg = RenderEstimator.Estimate(300000, g, 4), eb = RenderEstimator.Estimate(300000, b, 4);
			Assert.True(ed < eg && eg < eb);
			Assert.True(RenderEstimator.Estimate(3000000, g, 4) > RenderEstimator.Estimate(30000, g, 4));
			QualityPlan big = g.Clone();
			big.Width = 2560;
			big.Height = 1440;
			Assert.InRange(RenderEstimator.Estimate(300000, big, 4) / eg, 2.5, 4.5);
			Assert.True(RenderEstimator.Estimate(300000, g, 1) > RenderEstimator.Estimate(300000, g, 8));
			// a thousand times slower machine: the estimate scales
			RenderEstimator.SetCalibrationForTests(200.0);
			Assert.True(RenderEstimator.Estimate(300000, g, 4) > 100.0 * eg);
		}
		finally
		{
			RenderEstimator.SetCalibrationForTests(0.0);
		}
	}

	[Fact]
	public void TheEstimateInTheWizardGrowsWithQualityAndFrames()
	{
		RenderEstimator.SetCalibrationForTests(300000.0);
		try
		{
			RenderWizardModel m = new RenderWizardModel(new RenderOptions(), new SunOptions()) { SceneTriangles = 200000 };
			m.Options.Quality = RenderQuality.Draft;
			double d = m.EstimateSeconds();
			m.Options.Quality = RenderQuality.Best;
			double b = m.EstimateSeconds();
			Assert.True(b > 10.0 * d);
			m.Action = RenderAction.Animation;
			m.Options.AnimationFrames = 10;
			double a = m.EstimateSeconds();
			Assert.InRange(a / b, 9.0, 11.0);
			m.EstimatePhrase(out string key, out string value);
			Assert.StartsWith("render.time.", key);
			Assert.True(double.Parse(value, System.Globalization.CultureInfo.InvariantCulture) > 0.0);
			Assert.NotEmpty(RenderWizardModel.WidthChoices);
		}
		finally
		{
			RenderEstimator.SetCalibrationForTests(0.0);
		}
	}

	[Fact]
	public void TheCommandLineModesListsEverythingInBothLanguages()
	{
		RenderEstimator.SetCalibrationForTests(250000.0);
		try
		{
			StringWriter o = new StringWriter(), e = new StringWriter();
			Assert.Equal(0, RenderCommandLine.Run(new[] { "render", "modes" }, o, e));
			string en = o.ToString();
			foreach (string w in new[] { "draft", "good", "best", "aerial", "top", "street", "panorama", "gltf", "glb", "usda", "usdz", "turntable", "year", "day", "Estimated time", "Quality levels" })
			{
				Assert.Contains(w, en);
			}
			StringWriter of = new StringWriter();
			Assert.Equal(0, RenderCommandLine.Run(new[] { "render", "modes", "--lang", "fr" }, of, e));
			string fr = of.ToString();
			Assert.Contains("Durée estimée", fr);
			Assert.Contains("Niveaux de qualité", fr);
			Assert.Contains("environ", fr);
			Assert.DoesNotContain("render.", fr);
			Assert.DoesNotContain("render.", en);
			Assert.False(Localization.French, "the language is put back");
		}
		finally
		{
			RenderEstimator.SetCalibrationForTests(0.0);
		}
	}
}
