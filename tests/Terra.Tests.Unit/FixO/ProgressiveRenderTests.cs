using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Terra.Core;
using Terra.Render;
using Xunit;

namespace Terra.Tests.FixO;

/// <summary>ADD6 (fix agent O): the progressive picture of the live preview: its schedule, its restart rules, its block order and its accumulation, all without Rhino.</summary>
public sealed class ProgressiveRenderTests
{
	private static (RenderScene Scene, QualityPlan Plan) Small(int w = 64, int h = 36, int samples = 12, double hour = 12.0, double lat = -33.05, double lon = -71.62)
	{
		QualityPlan plan = QualityPlan.Create(QualityPreset.Draft, w, h);
		plan.Samples = samples;
		PlaceRequest place = new PlaceRequest { Latitude = lat, Longitude = lon, TimeZone = "America/Santiago", Local = new DateTime(2026, 12, 21, (int)hour, 0, 0) };
		RenderScene s = DemoScene.Build(place, plan, new DemoOptions { Buildings = 2, Trees = 3, People = 1, SizeMetres = 120.0 }, new List<Msg>());
		s.Camera = CameraPlanner.Frame(s, ViewKind.Aerial, 225.0, (double)w / h);
		return (s, plan);
	}

	[Theory]
	[InlineData(1, "1")]
	[InlineData(2, "1,1")]
	[InlineData(8, "1,1,2,4")]
	[InlineData(48, "1,1,2,4,8,16,16")]
	[InlineData(256, "1,1,2,4,8,16,16,16,16,16,16,16,16,16,16,16,16,16,16,16")]
	public void TheScheduleStartsQuicklyDoublesAndEndsExactlyOnTheTarget(int total, string expected)
	{
		int[] s = ProgressivePlan.Schedule(total);
		Assert.Equal(total, s.Sum());
		Assert.Equal(expected, string.Join(",", s));
		Assert.All(s, k => Assert.InRange(k, 1, 16));
		Assert.Empty(ProgressivePlan.Schedule(0));
	}

	[Fact]
	public void TheLadderShowsAReducedPictureFirstOnlyWhenTheReducedPictureIsBigEnough()
	{
		Assert.Equal(new[] { 4, 2, 1 }, ProgressivePlan.ScaleLadder(1920, 1080));
		Assert.Equal(new[] { 2, 1 }, ProgressivePlan.ScaleLadder(960, 540));
		Assert.Equal(new[] { 1 }, ProgressivePlan.ScaleLadder(320, 180));
		Assert.Equal(new[] { 1 }, ProgressivePlan.ScaleLadder(64, 36));
		ProgressivePlan.ScaledSize(1921, 1081, 4, out int w, out int h);
		Assert.Equal((481, 271), (w, h));
		ProgressivePlan.ScaledSize(20, 20, 4, out w, out h);
		Assert.Equal((8, 8), (w, h));
	}

	[Fact]
	public void ThePassSizeFollowsTheTimeOfTheLastPassAndNeverRunsAway()
	{
		Assert.Equal(1, ProgressivePlan.NextPassSamples(100, 0.0, 0, 0.25));
		Assert.Equal(0, ProgressivePlan.NextPassSamples(0, 0.1, 4, 0.25));
		// 4 samples took 0.05 s: 0.25 s allows 20, but a pass grows at most four times
		Assert.Equal(16, ProgressivePlan.NextPassSamples(100, 0.05, 4, 0.25));
		// a slow pass shrinks the next one to the minimum of one
		Assert.Equal(1, ProgressivePlan.NextPassSamples(100, 3.0, 8, 0.25));
		// never more than what is left
		Assert.Equal(3, ProgressivePlan.NextPassSamples(3, 0.01, 4, 0.25));
		Assert.Equal(1, ProgressivePlan.NextPassSamples(10, double.NaN, 4, 0.25));
	}

	[Fact]
	public void TheBlocksAreShownFromTheMiddleOutAndEveryBlockOnce()
	{
		int[] order = TileOrder.CenterOut(5, 3);
		Assert.Equal(15, order.Length);
		Assert.Equal(Enumerable.Range(0, 15), order.OrderBy(i => i));
		Assert.Equal(7, order[0]);   // the middle block of a 5 x 3 grid
		double Dist(int i) => Math.Pow(i % 5 - 2.0, 2) + Math.Pow(i / 5 - 1.0, 2);
		for (int k = 1; k < order.Length; k++)
		{
			Assert.True(Dist(order[k]) >= Dist(order[k - 1]), "block " + k);
		}
		Assert.Equal(new[] { 0 }, TileOrder.CenterOut(1, 1));
		Assert.Empty(TileOrder.CenterOut(0, 4));
		// an even grid is deterministic: the same order every time
		Assert.Equal(TileOrder.CenterOut(4, 4), TileOrder.CenterOut(4, 4));
	}

	[Fact]
	public void TheRestartRulesFollowOneTable()
	{
		var (scene, plan) = Small();
		ProgressiveState basis = ProgressiveState.Of(scene, plan, 1);
		Assert.Equal(ProgressiveChange.None, ProgressiveRules.Compare(basis, ProgressiveState.Of(scene, plan, 1)));
		Assert.Equal(ProgressiveChange.RebuildScene, ProgressiveRules.Compare(null, basis));

		RenderScene moved = scene.ShallowCopy();
		moved.Camera.Eye = new V3(moved.Camera.Eye.X + 0.5, moved.Camera.Eye.Y, moved.Camera.Eye.Z);
		Assert.Equal(ProgressiveChange.Resample, ProgressiveRules.Compare(basis, ProgressiveState.Of(moved, plan, 1)));

		RenderScene zoomed = scene.ShallowCopy();
		zoomed.Camera.FovDeg += 1.0;
		Assert.Equal(ProgressiveChange.Resample, ProgressiveRules.Compare(basis, ProgressiveState.Of(zoomed, plan, 1)));

		var (evening, _) = Small(hour: 19.0);
		evening.Camera = scene.Camera.Clone();
		Assert.Equal(ProgressiveChange.Resample, ProgressiveRules.Compare(basis, ProgressiveState.Of(evening, plan, 1)));

		RenderScene cloudy = scene.ShallowCopy();
		cloudy.Sky.CloudCover = 0.6;
		Assert.Equal(ProgressiveChange.Resample, ProgressiveRules.Compare(basis, ProgressiveState.Of(cloudy, plan, 1)));

		QualityPlan bigger = plan.Clone();
		bigger.Width = 80;
		Assert.Equal(ProgressiveChange.Resample, ProgressiveRules.Compare(basis, ProgressiveState.Of(scene, bigger, 1)));

		RenderScene brighter = scene.ShallowCopy();
		brighter.ExposureEv = 1.0;
		Assert.Equal(ProgressiveChange.DisplayOnly, ProgressiveRules.Compare(basis, ProgressiveState.Of(brighter, plan, 1)));

		// geometry or materials: the revision the caller raises
		Assert.Equal(ProgressiveChange.RebuildScene, ProgressiveRules.Compare(basis, ProgressiveState.Of(scene, plan, 2)));
		// more samples asked for does not restart anything
		QualityPlan more = plan.Clone();
		more.Samples = 100;
		Assert.Equal(ProgressiveChange.None, ProgressiveRules.Compare(basis, ProgressiveState.Of(scene, more, 1)));
	}

	[Fact]
	public void ThePictureImprovesPassByPassAndEndsOnTheTargetWithAPlausibleBrightness()
	{
		var (scene, plan) = Small(samples: 12);
		var session = new ProgressiveSession(scene, plan, seed: 5, threads: 2, targetPassSeconds: 0.0);
		List<ProgressiveFrame> frames = new List<ProgressiveFrame>();
		int guard = 0;
		while (!session.Finished && guard++ < 60)
		{
			frames.Add(session.Step(CancellationToken.None));
		}
		Assert.True(session.Finished);
		Assert.Equal(12, session.SamplesDone);
		Assert.Equal(12, frames[frames.Count - 1].Samples);
		Assert.True(frames[frames.Count - 1].Finished);
		Assert.False(frames[frames.Count - 1].Preview);
		Assert.True(frames.Count >= 2);
		// every frame has the full picture size and RGB bytes
		Assert.All(frames, f => Assert.Equal(64 * 36 * 3, f.Srgb8.Length));
		// the samples only ever go up
		for (int i = 1; i < frames.Count; i++)
		{
			Assert.True(frames[i].Samples >= frames[i - 1].Samples);
		}
		// the same brightness as a one-shot render with the same number of samples (the random streams differ: a few percent)
		RenderResult oneShot = RenderPipeline.RenderImage(scene, plan, 99, 2, CancellationToken.None, null).Result;
		double a = Mean(frames[frames.Count - 1].Srgb8), b = Mean(oneShot.ToSrgb8());
		Assert.InRange(a / b, 0.93, 1.07);
	}

	private static double Mean(byte[] b)
	{
		return b.Select(x => (double)x).Average();
	}

	[Fact]
	public void MoreSamplesMakeAQuieterPicture()
	{
		var (scene, plan) = Small(samples: 1);
		// the noise of one sample against the noise of many: compare each with the picture of 64 samples
		QualityPlan ref64 = plan.Clone();
		ref64.Samples = 64;
		byte[] reference = RenderPipeline.RenderImage(scene, ref64, 11, 2, CancellationToken.None, null).Result.ToSrgb8();
		double Err(byte[] x) => Enumerable.Range(0, x.Length).Average(i => Math.Abs(x[i] - reference[i]));
		QualityPlan one = plan.Clone(); one.Samples = 1;
		QualityPlan many = plan.Clone(); many.Samples = 16;
		var s1 = new ProgressiveSession(scene, one, 3, 2, 0.0);
		var s16 = new ProgressiveSession(scene, many, 3, 2, 0.0);
		ProgressiveFrame f1 = s1.Step(CancellationToken.None);
		ProgressiveFrame f16 = null;
		while (!s16.Finished) { f16 = s16.Step(CancellationToken.None); }
		Assert.True(Err(f16.Srgb8) < Err(f1.Srgb8), Err(f16.Srgb8) + " vs " + Err(f1.Srgb8));
	}

	[Fact]
	public void ACameraOrSunChangeRestartsAnExposureChangeOnlyRedrawsAndAGeometryChangeRebuilds()
	{
		var (scene, plan) = Small(samples: 8);
		var session = new ProgressiveSession(scene, plan, 2, 2, 0.0);
		while (session.SamplesDone < 4) { session.Step(CancellationToken.None); }
		int before = session.SamplesDone;
		Assert.Equal(1, session.Rebuilds);
		ProgressiveFrame dark = session.Current();
		// nothing changed: keep going
		Assert.Equal(ProgressiveChange.None, session.Update(scene, plan, 0));
		Assert.Equal(before, session.SamplesDone);
		// exposure: the samples stay, the picture gets brighter (one stop is a factor of two before the tone curve)
		RenderScene brighter = scene.ShallowCopy();
		brighter.ExposureEv = 1.0;
		Assert.Equal(ProgressiveChange.DisplayOnly, session.Update(brighter, plan, 0));
		Assert.Equal(before, session.SamplesDone);
		Assert.Equal(1, session.Rebuilds);
		Assert.True(Mean(session.Current().Srgb8) > Mean(dark.Srgb8));
		// the camera moves: start again from the first sample, no new acceleration structure
		RenderScene moved = brighter.ShallowCopy();
		moved.Camera.Eye = new V3(moved.Camera.Eye.X + 3.0, moved.Camera.Eye.Y, moved.Camera.Eye.Z);
		Assert.Equal(ProgressiveChange.Resample, session.Update(moved, plan, 0));
		Assert.Equal(0, session.SamplesDone);
		Assert.Equal(1, session.Rebuilds);
		session.Step(CancellationToken.None);
		Assert.True(session.SamplesDone >= 1);
		// the geometry changes: the structure is built again
		Assert.Equal(ProgressiveChange.RebuildScene, session.Update(moved, plan, 1));
		Assert.Equal(0, session.SamplesDone);
		Assert.Equal(2, session.Rebuilds);
	}

	[Fact]
	public void ACancelledPassChangesNothingAndTheSameSeedGivesTheSamePicture()
	{
		var (scene, plan) = Small(samples: 4);
		var a = new ProgressiveSession(scene, plan, 4, 2, 0.0);
		var b = new ProgressiveSession(scene, plan, 4, 2, 0.0);
		CancellationTokenSource cts = new CancellationTokenSource();
		cts.Cancel();
		Assert.Throws<OperationCanceledException>(() => a.Step(cts.Token));
		Assert.Equal(0, a.SamplesDone);
		ProgressiveFrame fa = null, fb = null;
		while (!a.Finished) { fa = a.Step(CancellationToken.None); }
		while (!b.Finished) { fb = b.Step(CancellationToken.None); }
		Assert.Equal(fb.Srgb8, fa.Srgb8);
		// a finished session stays finished and does no more work
		Assert.True(a.Step(CancellationToken.None).Finished);
		Assert.Equal(4, a.SamplesDone);
	}

	[Fact]
	public void ABigPictureShowsAReducedPreviewFirst()
	{
		var (scene, plan) = Small(w: 640, h: 360, samples: 2);
		var session = new ProgressiveSession(scene, plan, 1, 2, 0.0);
		ProgressiveFrame first = session.Step(CancellationToken.None);
		Assert.True(first.Preview);
		Assert.Equal(0, first.Samples);
		Assert.Equal(640 * 360 * 3, first.Srgb8.Length);
		int guard = 0;
		while (!session.Finished && guard++ < 20) { session.Step(CancellationToken.None); }
		Assert.True(session.Finished);
		Assert.False(session.Current().Preview);
	}
}
