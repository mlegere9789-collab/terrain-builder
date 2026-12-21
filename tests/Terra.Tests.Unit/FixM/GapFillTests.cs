using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Surface;
using Xunit;

namespace Terra.Tests.FixM;

/// <summary>Known-answer tests of the nodata handling and the gap fills: a hole punched into an analytic surface is refilled and compared with the surface itself.</summary>
public class GapFillTests
{
	private const float Nd = -9999f;

	private static float[] Surface(int w, int h, Func<int, int, double> f, Func<int, int, bool> hole = null)
	{
		float[] z = new float[w * h];
		for (int r = 0; r < h; r++)
		{
			for (int c = 0; c < w; c++)
			{
				z[r * w + c] = (hole != null && hole(c, r)) ? Nd : (float)f(c, r);
			}
		}
		return z;
	}

	private static double Plane(int c, int r) => 100 + 0.5 * c - 0.25 * r;

	private static double Bowl(int c, int r) => 100 + 0.03125 * ((c - 10) * (c - 10) + (r - 10) * (r - 10));

	// ---- Nodata.Fill: constant and onion-peel interpolation -----------------------------------------------------------------------------

	[Fact]
	public void Nodata_ConstantPolicy_FillsEveryHoleNodeWithinTheDistanceWithTheConstant_AndNothingElse()
	{
		const int w = 12, h = 12;
		float[] z = Surface(w, h, Plane, (c, r) => c >= 4 && c <= 7 && r >= 4 && r <= 7);   // a 4 x 4 hole: depth 1 (rim) and 2 (core)
		bool[] filled = Nodata.Fill(z, w, h, Nd, NodataPolicy.Constant, 7.5, maxDistNodes: 10, new BuildLog());
		Assert.Equal(16, filled.Count(f => f));
		for (int r = 0; r < h; r++)
		{
			for (int c = 0; c < w; c++)
			{
				bool inHole = c >= 4 && c <= 7 && r >= 4 && r <= 7;
				Assert.Equal(inHole, filled[r * w + c]);
				Assert.Equal(inHole ? 7.5f : (float)Plane(c, r), z[r * w + c]);
			}
		}
	}

	[Fact]
	public void Nodata_AMaximumDistance_LeavesTheDeeperNodesVoid()
	{
		const int w = 14, h = 14;
		float[] z = Surface(w, h, Plane, (c, r) => c >= 3 && c <= 10 && r >= 3 && r <= 10);   // 8 x 8 hole: depths 1..4
		bool[] filled = Nodata.Fill(z, w, h, Nd, NodataPolicy.Constant, 1.0, maxDistNodes: 2.0, new BuildLog());
		// depth d = 1 + min(distance to the hole edge): rings 1 and 2 are filled: 64 - 16 = 48 nodes; the 4 x 4 core stays nodata
		Assert.Equal(48, filled.Count(f => f));
		Assert.Equal(Nd, z[6 * w + 6]);
		Assert.Equal(1.0f, z[3 * w + 3]);
	}

	[Fact]
	public void Nodata_Interpolate_ReproducesAPlaneAtAnIsolatedNode_AndAveragesTheRingElsewhere()
	{
		const int w = 9, h = 9;
		float[] z = Surface(w, h, Plane, (c, r) => c == 4 && r == 4);
		bool[] filled = Nodata.Fill(z, w, h, Nd, NodataPolicy.Interpolate, 0.0, 5, new BuildLog());
		Assert.Single(filled, f => f);
		// eight valid neighbours with weights 1 (axial) and sqrt(1/2) (diagonal), symmetric: the weighted mean of a linear function is its value at the centre
		Assert.InRange(Math.Abs(z[4 * w + 4] - Plane(4, 4)), 0.0, 1e-5);
		// a wide hole: the onion peel is a weighted mean of values that already exist, so it never leaves their range
		float[] big = Surface(w, h, Bowl, (c, r) => c >= 2 && c <= 6 && r >= 2 && r <= 6);
		float lo = big.Where(v => v != Nd).Min(), hi = big.Where(v => v != Nd).Max();
		Nodata.Fill(big, w, h, Nd, NodataPolicy.Interpolate, 0.0, 9, new BuildLog());
		Assert.DoesNotContain(Nd, big);
		Assert.All(big, v => Assert.InRange(v, lo, hi));
	}

	[Fact]
	public void Nodata_NaNCountsAsNodata_AndAFullGridReportsNothingToFill()
	{
		float[] z = Surface(5, 5, Plane);
		z[12] = float.NaN;
		BuildLog log = new BuildLog();
		bool[] filled = Nodata.Fill(z, 5, 5, Nd, NodataPolicy.Constant, 3.0, 5, log);
		Assert.True(filled[12]);
		Assert.Equal(3.0f, z[12]);
		float[] full = Surface(5, 5, Plane);
		BuildLog log2 = new BuildLog();
		Assert.DoesNotContain(true, Nodata.Fill(full, 5, 5, Nd, NodataPolicy.Interpolate, 0, 5, log2));
		Assert.Contains("no nodata nodes in the area", log2.Lines.Single());
	}

	// ---- GapFill: inverse distance, TIN, minimum curvature, another source ---------------------------------------------------------------

	[Fact]
	public void Idw_ReproducesAPlaneAtAnIsolatedNode_AndReportsTheHole()
	{
		const int w = 11, h = 11;
		float[] z = Surface(w, h, Plane, (c, r) => c == 5 && r == 5);
		(bool[] filled, FillReport rep) = GapFill.Fill(z, w, h, Nd, NodataPolicy.Idw, new FillOptions(), 5, null);
		Assert.Single(filled, f => f);
		Assert.InRange(Math.Abs(z[5 * w + 5] - Plane(5, 5)), 0.0, 1e-5);   // 8 neighbours (4 at distance 1, 4 at sqrt 2), weights symmetric about the node
		Assert.Equal(1, rep.HoleNodes);
		Assert.Equal(1, rep.Components);
		Assert.Equal(1, rep.ComponentsFilled);
		Assert.Equal(0, rep.ComponentsSkipped);
		Assert.Equal(1, rep.Filled);
		Assert.Equal(0, rep.Remaining);
		Assert.Equal(1.0, rep.MaxDepthNodes);
	}

	[Fact]
	public void Idw_StaysInsideTheRangeOfTheSurroundingValues_ForAWideHole()
	{
		const int w = 21, h = 21;
		float[] z = Surface(w, h, Bowl, (c, r) => c >= 7 && c <= 13 && r >= 7 && r <= 13);
		float lo = z.Where(v => v != Nd).Min(), hi = z.Where(v => v != Nd).Max();
		(bool[] filled, FillReport rep) = GapFill.Fill(z, w, h, Nd, NodataPolicy.Idw, new FillOptions(), 10, null);
		Assert.Equal(49, rep.Filled);
		Assert.Equal(49, filled.Count(f => f));
		Assert.All(z, v => Assert.InRange(v, lo, hi));
	}

	[Theory]
	[InlineData(NodataPolicy.Tin)]
	[InlineData(NodataPolicy.MinCurvature)]
	public void TinAndMinimumCurvature_ReproduceAPlaneInAWideHole(NodataPolicy method)
	{
		const int w = 21, h = 21;
		float[] z = Surface(w, h, Plane, (c, r) => c >= 6 && c <= 14 && r >= 6 && r <= 14);
		(bool[] filled, FillReport rep) = GapFill.Fill(z, w, h, Nd, method, new FillOptions(), 10, null);
		Assert.Equal(81, rep.HoleNodes);
		Assert.Equal(81, rep.Filled);
		Assert.Equal(0, rep.Remaining);
		for (int r = 6; r <= 14; r++)
		{
			for (int c = 6; c <= 14; c++)
			{
				Assert.InRange(Math.Abs(z[r * w + c] - Plane(c, r)), 0.0, 1e-3);
			}
		}
		if (method == NodataPolicy.MinCurvature)
		{
			Assert.True(rep.Converged);
			Assert.InRange(rep.Residual, 0.0, 1e-6);
		}
	}

	[Fact]
	public void MinimumCurvature_FillsABowlCloserThanInverseDistance_AndCloseToTheBowlItself()
	{
		const int w = 25, h = 25;
		Func<int, int, double> bowl = (c, r) => 100 + 0.03125 * ((c - 12) * (c - 12) + (r - 12) * (r - 12));
		Func<int, int, bool> hole = (c, r) => c >= 9 && c <= 15 && r >= 9 && r <= 15;
		double Worst(NodataPolicy m)
		{
			float[] z = Surface(w, h, bowl, hole);
			GapFill.Fill(z, w, h, Nd, m, new FillOptions(), 10, null);
			double worst = 0;
			for (int r = 9; r <= 15; r++) for (int c = 9; c <= 15; c++) worst = Math.Max(worst, Math.Abs(z[r * w + c] - bowl(c, r)));
			return worst;
		}
		double mc = Worst(NodataPolicy.MinCurvature), idw = Worst(NodataPolicy.Idw), tin = Worst(NodataPolicy.Tin);
		Assert.True(mc < 0.2, "minimum curvature worst " + mc);   // the bowl is quadratic: a biharmonic fill is close to it
		Assert.True(mc < idw, "minimum curvature " + mc + " must beat inverse distance " + idw + " on a smooth bowl");
		Assert.True(tin < 1.0 && idw < 1.0, "every method stays within a metre on a gentle bowl");
	}

	[Fact]
	public void AHoleLargerThanTheMaximumGap_IsSkippedAndCounted_WhileASmallOneIsFilled()
	{
		const int w = 30, h = 20;
		// a 1-node hole (depth 1) and a 9 x 9 hole (depth 5)
		float[] z = Surface(w, h, Plane, (c, r) => (c == 3 && r == 3) || (c >= 14 && c <= 22 && r >= 4 && r <= 12));
		(bool[] filled, FillReport rep) = GapFill.Fill(z, w, h, Nd, NodataPolicy.Idw, new FillOptions(), maxGapNodes: 3, aoiMask: null);
		Assert.Equal(1 + 81, rep.HoleNodes);
		Assert.Equal(2, rep.Components);
		Assert.Equal(1, rep.ComponentsFilled);
		Assert.Equal(1, rep.ComponentsSkipped);
		Assert.Equal(1, rep.Filled);
		Assert.Equal(81, rep.Remaining);
		Assert.Equal(5.0, rep.MaxDepthNodes);
		Assert.True(filled[3 * w + 3]);
		Assert.Equal(Nd, z[8 * w + 18]);
		Assert.Contains("larger than the maximum gap", rep.Describe());
	}

	[Fact]
	public void HolesOutsideTheAreaMask_AreLeftAlone()
	{
		const int w = 20, h = 10;
		float[] z = Surface(w, h, Plane, (c, r) => (c == 4 && r == 5) || (c == 15 && r == 5));
		bool[] mask = new bool[w * h];
		for (int r = 0; r < h; r++) for (int c = 0; c < 10; c++) mask[r * w + c] = true;   // only the left half is in the area
		(bool[] filled, FillReport rep) = GapFill.Fill(z, w, h, Nd, NodataPolicy.Idw, new FillOptions(), 5, mask);
		Assert.True(filled[5 * w + 4]);
		Assert.False(filled[5 * w + 15]);
		Assert.Equal(Nd, z[5 * w + 15]);
		Assert.Equal(1, rep.HoleNodes);
	}

	[Fact]
	public void ANodataFreeGrid_IsReportedAsNothingToFill_AndAFillMethodThatIsNotInterpolatingIsRefused()
	{
		float[] z = Surface(6, 6, Plane);
		(bool[] filled, FillReport rep) = GapFill.Fill(z, 6, 6, Nd, NodataPolicy.Idw, new FillOptions(), 5, null);
		Assert.DoesNotContain(true, filled);
		Assert.Equal(0, rep.HoleNodes);
		Assert.True(rep.Converged);
		Assert.Contains("no nodata nodes in the area", rep.Detail);
		Assert.Throws<ArgumentException>(() => GapFill.Fill(Surface(6, 6, Plane), 6, 6, Nd, NodataPolicy.Constant, new FillOptions(), 5, null));
		Assert.Throws<ArgumentException>(() => GapFill.Fill(Surface(6, 6, Plane), 6, 6, Nd, NodataPolicy.Void, new FillOptions(), 5, null));
	}

	[Fact]
	public void AHoleOnTheBorder_IsFilledByInverseDistanceWhereTheTriangulationDoesNotReach()
	{
		const int w = 12, h = 12;
		float[] z = Surface(w, h, Plane, (c, r) => c <= 1 && r <= 1);   // the north-west corner
		(bool[] filled, FillReport rep) = GapFill.Fill(z, w, h, Nd, NodataPolicy.Tin, new FillOptions(), 5, null);
		Assert.Equal(4, rep.Filled);
		Assert.True(rep.Extrapolated > 0, "corner nodes lie outside the convex hull of the data around them");
		Assert.All(new[] { 0, 1, w, w + 1 }, i => Assert.True(filled[i]));
	}

	[Fact]
	public void FillFromAnotherSource_UsesItsBilinearHeights_AndLeavesWhatItDoesNotCover()
	{
		const int w = 12, h = 12;
		float[] z = Surface(w, h, Plane, (c, r) => c >= 3 && c <= 6 && r >= 3 && r <= 6);
		// the other source is a coarser grid (2 m, twice the step of the 1 m main grid) of a plane that differs by +10, covering only the left half of the area
		GridInfo main = new GridInfo(1000, 2000, 1, -1, w, h, Nd, "EPSG:32631", "");
		GridInfo oi = new GridInfo(1000, 2000, 2, -2, 6, 12, Nd, "EPSG:32631", "");   // x 1000..1010, y 2000..1978
		float[] oz = new float[6 * 12];
		for (int r = 0; r < 12; r++) for (int c = 0; c < 6; c++) oz[r * 6 + c] = (float)(110 + 0.5 * (2 * c) - 0.25 * (2 * r));
		ArraySource other = new ArraySource(oi, oz);
		(bool[] filled, FillReport rep) = GapFill.Fill(z, w, h, Nd, NodataPolicy.OtherSource, new FillOptions(), 5, null, nodeX: (c, r) => main.X(c), nodeY: (c, r) => main.Y(r), other: other, window: new GridWindow(0, 0, w, h));
		Assert.Equal(16, rep.Filled);
		for (int r = 3; r <= 6; r++) for (int c = 3; c <= 6; c++) Assert.InRange(Math.Abs(z[r * w + c] - (Plane(c, r) + 10)), 0.0, 1e-4);
		Assert.Throws<ArgumentException>(() => GapFill.Fill(Surface(w, h, Plane, (c, r) => c == 3), w, h, Nd, NodataPolicy.OtherSource, new FillOptions(), 5, null));
	}
}
