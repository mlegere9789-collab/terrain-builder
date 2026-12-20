using System;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Fix;

/// <summary>AUD-2 m-8: moving the area curve of a history-enabled terrain no longer freezes Rhino with a full rebuild on every call.</summary>
public class HistoryReplayTests
{
	[Fact]
	public void TheFirstReplayIsFull_aSlowFullBuildMakesTheNextOnesPreviews_andAFastOneKeepsThemFull()
	{
		var p = new HistoryReplayPolicy();
		Assert.False(p.UsePreview("job1"));          // nothing is known yet: a full build, which is then timed
		p.RecordFull("job1", 0.4);
		Assert.False(p.UsePreview("job1"));          // fast enough for a drag
		p.RecordFull("job1", HistoryReplayPolicy.BudgetSeconds + 0.1);
		Assert.True(p.UsePreview("job1"));           // too slow: previews from now on
		Assert.False(p.UsePreview("job2"));          // another terrain is unaffected
		p.Forget("job1");
		Assert.False(p.UsePreview("job1"));
	}

	[Fact]
	public void OnlyOneReplayRunsAtATime()
	{
		var p = new HistoryReplayPolicy();
		Assert.True(p.TryBegin());
		Assert.True(p.Running);
		Assert.False(p.TryBegin());                  // Rhino calls again from the message loop: no second build
		p.End();
		Assert.False(p.Running);
		Assert.True(p.TryBegin());
	}

	[Fact]
	public void ThePreviewJobIsCoarseAndLeavesTheOriginalAlone()
	{
		var full = new Job();
		full.Surface.Mode = SurfaceMode.ExactGrid;
		full.Surface.MaxError = 0.2;
		full.Solid.Enabled = true;
		full.Verify.AfterBuild = true;
		full.Style.ContourInterval = 2.0;
		full.Tin.Lod = new LodOptions { Enabled = true };
		Job quick = HistoryReplayPolicy.ToPreview(full);
		Assert.Equal(SurfaceMode.AdaptiveTin, quick.Surface.Mode);
		Assert.Equal(2.0, quick.Surface.MaxError, 9);
		Assert.False(quick.Solid.Enabled);
		Assert.False(quick.Verify.AfterBuild);
		Assert.Equal(0.0, quick.Style.ContourInterval);
		Assert.False(quick.Tin.Lod.Enabled);
		Assert.True(quick.AcknowledgeAllWarnings);
		// the stored job is untouched
		Assert.Equal(SurfaceMode.ExactGrid, full.Surface.Mode);
		Assert.Equal(0.2, full.Surface.MaxError, 9);
		Assert.True(full.Solid.Enabled);
		Assert.True(full.Verify.AfterBuild);
		Assert.Equal(2.0, full.Style.ContourInterval);
		// an already coarse job is not made finer
		full.Surface.MaxError = 0.02;
		Assert.Equal(0.5, HistoryReplayPolicy.ToPreview(full).Surface.MaxError, 9);
	}

	[Fact]
	public void TheReplayRunsOnAWorkerWithEscAndSkipsReentrantCalls()
	{
		string r = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/HistoryRebuild.cs"));
		Assert.Contains("NativeStage.Run(", r);
		Assert.Contains("Policy.TryBegin()", r);
		Assert.Contains("Policy.End()", r);
		Assert.Contains("Policy.UsePreview(jobId)", r);
		Assert.Contains("Policy.RecordFull(", r);
		Assert.Contains("OperationCanceledException", r);
		Assert.DoesNotMatch(@"PipelineRunner\.Run\(job, null", r);
		string h = SourceTree.Code(SourceTree.Path_("src/Terra.Rhino/Terra.RhinoBuild/TerrainHistoryCommand.cs"));
		Assert.Contains("return LastReplaySkipped;", h);
		foreach (string lang in new[] { "en", "fr" })
		{
			foreach (string k in new[] { "history.areaError", "history.rebuilding", "history.previewDone", "history.done.verified", "history.done.unverified", "history.cancelled", "history.failed" })
			{
				Assert.False(string.IsNullOrWhiteSpace(Localization.Table(lang)[k]), lang + " " + k);
			}
		}
	}
}
