using System;
using Terra.Render;
using Xunit;

namespace Terra.Tests.FixI;

/// <summary>QC-5 m9: <see cref="RenderMemory.Available"/> is what is FREE (the total the process may use less what is in use now), between a floor and a conservative cap, as its comment says.</summary>
[Collection("Localization")]
public sealed class RenderMemoryFreeTests : IDisposable
{
	public void Dispose()
	{
		RenderMemory.AvailableOverride = 0;
	}

	private const long Gb = 1L << 30;

	[Fact]
	public void TheFreeMemoryIsTheTotalLessWhatIsInUse()
	{
		// a computer of 16 GB of which 12 GB are in use has 4 GB for a picture, not 16
		Assert.Equal(4 * Gb, RenderMemory.FromFigures(16 * Gb, 12 * Gb, true));
		Assert.Equal(15 * Gb, RenderMemory.FromFigures(16 * Gb, 1 * Gb, true));
		// a container limit of 8 GB with 7.5 GB used
		Assert.Equal(Gb / 2, RenderMemory.FromFigures(8 * Gb, 7 * Gb + Gb / 2, true));
	}

	[Fact]
	public void ABigComputerIsCappedAndAFullOneKeepsAFloorForASmallPicture()
	{
		Assert.Equal(RenderMemory.CapBytes, RenderMemory.FromFigures(256 * Gb, 8 * Gb, true));
		Assert.Equal(RenderMemory.FloorBytes, RenderMemory.FromFigures(8 * Gb, 8 * Gb - 1000, true));
		Assert.Equal(RenderMemory.FloorBytes, RenderMemory.FromFigures(4 * Gb, 4 * Gb + 5, true));
		// 32 bits: at most 1 GB
		Assert.Equal(Gb, RenderMemory.FromFigures(64 * Gb, 0, false));
		// unknown figures are 8 GB with nothing in use
		Assert.Equal(8 * Gb, RenderMemory.FromFigures(0, 0, true));
		Assert.Equal(8 * Gb, RenderMemory.FromFigures(-1, -1, true));
	}

	[Fact]
	public void AFullerComputerAllowsASmallerPicture()
	{
		QualityPlan plan = QualityPlan.Create(QualityPreset.Good, 4000, 2250);
		plan.Denoise = false;
		RenderMemory.AvailableOverride = RenderMemory.FromFigures(16 * Gb, 1 * Gb, true);
		int roomy = RenderMemory.LargestWidth(plan);
		RenderMemory.AvailableOverride = RenderMemory.FromFigures(16 * Gb, 15 * Gb, true);
		int tight = RenderMemory.LargestWidth(plan);
		Assert.True(tight < roomy, tight + " against " + roomy);
		Assert.NotNull(RenderMemory.Check(QualityPlan.Create(QualityPreset.Good, 16384, 9216)));
	}

	[Fact]
	public void TheLiveFigureIsBetweenTheFloorAndTheCapAndNeverMoreThanTheMemoryTheProcessMayUse()
	{
		long available = RenderMemory.Available();
		long total = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
		Assert.InRange(available, RenderMemory.FloorBytes, RenderMemory.CapBytes);
		Assert.True(available <= Math.Max(total, RenderMemory.FloorBytes), available + " above the total " + total);
	}
}
