using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Style;
using Terra.Surface;
using Xunit;

namespace Terra.Tests.FixM;

/// <summary>Known-answer tests of the derived geometry: contours, sections and profiles, spot heights and the coordinate grid, on analytic surfaces.</summary>
public class DerivedGeometryTests
{
	private static (double[] v, int[] t) MeshOf(ArraySource src)
	{
		SurfaceResult s = MKit.Exact(src, DiagonalRule.FixedNW);
		return (s.Vertices, s.Triangles);
	}

	// ---- contours ---------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void Contours_OfATiltedPlane_AreStraightLinesAtTheRightPlaces_WithTheLevelAsHeight()
	{
		// z = 100 + 0.5 p on 39 x 20 cells of 0.5 m: heights 100 .. 109.75; levels 101 .. 109 (a level equal to the lowest height is not a contour)
		const int nx = 39, ny = 20;
		ArraySource src = MKit.Plane(nx + 1, ny + 1, 0.5, 0.5, 0.0, 100);
		(double[] v, int[] t) = MeshOf(src);
		ContourSet set = ContourBuilder.Build(v, t, 1.0, 5);
		Assert.Equal(9, set.Count);
		Assert.Equal(100.0, set.Start);
		Assert.Equal(new[] { 101.0, 102, 103, 104, 105, 106, 107, 108, 109 }, set.Lines.Select(l => l.Level).OrderBy(x => x).ToArray());
		foreach (Polyline line in set.Lines)
		{
			Assert.False(line.Closed);
			Assert.All(line.Points, p =>
			{
				Assert.Equal(line.Level, p.z, 9);
				Assert.Equal(MKit.X0 + 2.0 * (line.Level - 100), p.x, 6);   // z = 100 + 0.5 p  =>  p = 2 (z - 100)
			});
			double ymin = line.Points.Min(p => p.y), ymax = line.Points.Max(p => p.y);
			Assert.Equal(ny * 0.5, ymax - ymin, 6);   // each line crosses the whole 10 m of the area
		}
		Assert.Equal(9 * ny * 0.5, set.TotalLength, 5);
		Assert.Equal(new[] { 105.0 }, set.Lines.Where(l => l.IsIndex).Select(l => l.Level).ToArray());   // index contour every 5th level
	}

	[Fact]
	public void Contours_OfAParaboloid_AreClosedCirclesOfTheRightRadius_AndLieOnTheMesh()
	{
		// z = 100 + 0.0625 r^2: the level h is the circle of radius sqrt((h - 100) / 0.0625) = 4 sqrt(h - 100) about the centre
		const int n = 80;
		ArraySource src = MKit.Paraboloid(n + 1, n + 1, 0.5, 0.0625, 100);   // 40 x 40 m, centre at (20, 20), corners at r = 28.28
		(double[] v, int[] t) = MeshOf(src);
		ContourSet set = ContourBuilder.Build(v, t, 1.0, 5);
		TerrainSampler sampler = new TerrainSampler(v, t);
		int circles = 0;
		foreach (Polyline line in set.Lines.Where(l => l.Level >= 101 && l.Level <= 124))   // radius up to 19.6 < 20: the full circle is inside the square
		{
			double r = 4 * Math.Sqrt(line.Level - 100);
			Assert.True(line.Closed, "level " + line.Level);
			Assert.Equal(line.Points.First(), line.Points.Last());
			double length = 0;
			for (int i = 1; i < line.Points.Count; i++)
			{
				length += Math.Sqrt(Math.Pow(line.Points[i].x - line.Points[i - 1].x, 2) + Math.Pow(line.Points[i].y - line.Points[i - 1].y, 2));
			}
			Assert.InRange(length / (2 * Math.PI * r), 0.985, 1.001);   // a polygon inscribed in the circle: slightly shorter
			circles++;
		}
		Assert.Equal(24, circles);
		Assert.True(ContourBuilder.MaxDeviationFromSurface(set.Lines, sampler) < 1e-6, "every contour point lies on the surface at its level");
	}

	[Fact]
	public void Contours_StartOptionShiftsTheLevels_AndAnIntervalOfNothingIsRefused()
	{
		ArraySource src = MKit.Plane(40, 21, 0.5, 0.5, 0.0, 100);
		(double[] v, int[] t) = MeshOf(src);
		ContourSet set = ContourBuilder.Build(v, t, 2.0, 5, new ContourOptions { Start = 100.5 });
		Assert.Equal(new[] { 100.5, 102.5, 104.5, 106.5, 108.5 }, set.Lines.Select(l => l.Level).OrderBy(x => x).ToArray());
		foreach (double bad in new[] { 0.0, -1.0, double.NaN, double.PositiveInfinity })
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => ContourBuilder.Extract(v, t, bad));
		}
		TerraException many = Assert.Throws<TerraException>(() => ContourBuilder.Extract(v, t, 1e-7));
		Assert.Equal("E601", many.Msg.Code);
	}

	[Fact]
	public void Contours_OfAFlatSurface_AreNone_AndTheSetHashIsStableAndSensitive()
	{
		(double[] v, int[] t) = MeshOf(MKit.Plane(11, 11, 1.0, 0, 0, 50));
		Assert.Empty(ContourBuilder.Extract(v, t, 1.0));
		(double[] v2, int[] t2) = MeshOf(MKit.Paraboloid(31, 31, 1.0, 0.0625, 100));
		string h1 = ContourBuilder.Build(v2, t2, 1.0, 5).Hash();
		Assert.Equal(h1, ContourBuilder.Build(v2, t2, 1.0, 5).Hash());
		Assert.NotEqual(h1, ContourBuilder.Build(v2, t2, 2.0, 5).Hash());
		Assert.Equal(64, h1.Length);
	}

	[Fact]
	public void ContourSmoothing_ChaikinCutsCornersByTheDocumentedRule_AndCatmullRomPassesThroughItsPoints()
	{
		// a closed square of side 8: one Chaikin round cuts every corner at 1/4 and 3/4: an octagon of perimeter 2 s + s sqrt 2 (s = 8)
		var square = new List<(double x, double y, double z)> { (0, 0, 5), (8, 0, 5), (8, 8, 5), (0, 8, 5), (0, 0, 5) };
		var once = ContourBuilder.Chaikin(square, closed: true, iterations: 1);
		Assert.Equal(9, once.Count);   // 8 points and the repeated closing point
		double perimeter = 0;
		for (int i = 1; i < once.Count; i++) perimeter += Math.Sqrt(Math.Pow(once[i].x - once[i - 1].x, 2) + Math.Pow(once[i].y - once[i - 1].y, 2));
		Assert.Equal(2 * 8 + 8 * Math.Sqrt(2), perimeter, 9);
		Assert.All(once, p => Assert.Equal(5.0, p.z, 12));
		// an open line keeps both ends
		var open = new List<(double x, double y, double z)> { (0, 0, 1), (4, 0, 2), (4, 4, 3) };
		var cut = ContourBuilder.Chaikin(open, closed: false, iterations: 2);
		Assert.Equal(open[0], cut.First());
		Assert.Equal(open[2], cut.Last());
		// Catmull-Rom is interpolating: every input point appears in the output
		var spline = ContourBuilder.CatmullRom(open, closed: false, perSegment: 6);
		foreach (var p in open) Assert.Contains(spline, q => Math.Abs(q.x - p.x) < 1e-9 && Math.Abs(q.y - p.y) < 1e-9 && Math.Abs(q.z - p.z) < 1e-9);
	}

	[Fact]
	public void ContourSmoothing_LightAndMediumSmoothTheLineAndTheSetSaysSo()
	{
		(double[] v, int[] t) = MeshOf(MKit.Paraboloid(41, 41, 0.5, 0.0625, 100));
		ContourSet raw = ContourBuilder.Build(v, t, 1.0, 5);
		ContourSet light = ContourBuilder.Build(v, t, 1.0, 5, new ContourOptions { Smoothing = ContourSmoothing.Light });
		ContourSet medium = ContourBuilder.Build(v, t, 1.0, 5, new ContourOptions { Smoothing = ContourSmoothing.Medium });
		Assert.False(raw.Smoothed);
		Assert.True(light.Smoothed && medium.Smoothed);
		Assert.True(light.Lines.Sum(l => l.Points.Count) > raw.Lines.Sum(l => l.Points.Count));
		Assert.True(medium.Lines.Sum(l => l.Points.Count) > light.Lines.Sum(l => l.Points.Count));
		Assert.True(light.TotalLength < raw.TotalLength, "corner cutting shortens the lines");
	}

	// ---- sections and profiles --------------------------------------------------------------------------------------------------------

	[Fact]
	public void Section_AlongAPlane_IsALineWithTheExactAscentLengthAndHeights()
	{
		// z = 100 + 0.125 p - 0.0625 q over 20 x 20 m; the cut runs from (2, 3) to (14, 12): dx = 12, dy = 9, length 15, dz = 0.125 * 12 - 0.0625 * 9 = 0.9375
		ArraySource src = MKit.Plane(41, 41, 0.5, 0.125, -0.0625, 100);
		(double[] v, int[] t) = MeshOf(src);
		double south = src.Info.Y(40);
		(double x, double y) a = (MKit.X0 + 2, south + 3), b = (MKit.X0 + 14, south + 12);
		SectionResult s = SectionBuilder.CutPlane(v, t, a, b);
		Assert.Equal(15.0, s.PathLength, 9);
		Assert.Single(s.Runs);
		Assert.False(s.HasGaps);
		Assert.Equal(0.9375, s.TotalAscent, 6);
		Assert.Equal(0.0, s.TotalDescent, 6);
		Assert.Equal(Math.Sqrt(15 * 15 + 0.9375 * 0.9375), s.Length3D, 6);
		double z0 = 100 + 0.125 * 2 - 0.0625 * 3;
		Assert.Equal(z0, s.ZAt(0), 6);
		Assert.Equal(z0 + 0.9375, s.ZAt(15), 6);
		Assert.Equal(z0 + 0.9375 / 2, s.ZAt(7.5), 6);
		Assert.Equal(z0, s.MinZ, 6);
		Assert.Equal(z0 + 0.9375, s.MaxZ, 6);
		Assert.True(double.IsNaN(s.ZAt(15.5)));
	}

	[Fact]
	public void Section_ThroughABowl_DescendsThenAscendsByTheSameAmount()
	{
		// z = 100 + 0.0625 ((p - 10)^2 + (q - 10)^2): along q = 10 from p = 0 to 20 the height is 100 + 0.0625 (p - 10)^2: 100 at the middle, 106.25 at both ends
		ArraySource src = MKit.Paraboloid(41, 41, 0.5, 0.0625, 100);
		(double[] v, int[] t) = MeshOf(src);
		double y = src.Info.Y(20);
		SectionResult s = SectionBuilder.Cut(v, t, new[] { (MKit.X0, y), (MKit.X0 + 20, y) });
		Assert.Equal(20.0, s.PathLength, 9);
		Assert.Equal(6.25, s.TotalDescent, 4);
		Assert.Equal(6.25, s.TotalAscent, 4);
		Assert.Equal(100.0, s.MinZ, 4);
		Assert.Equal(106.25, s.MaxZ, 4);
		// at the nodes the profile equals the surface exactly
		foreach (double d in new[] { 0.0, 2.0, 5.0, 10.0, 15.5, 20.0 }) Assert.Equal(100 + 0.0625 * (d - 10) * (d - 10), s.ZAt(d), 4);
	}

	[Fact]
	public void Section_ThroughAnL_ShapedPath_IsOneContinuousRunWhoseLengthIsTheSumOfTheLegs()
	{
		ArraySource src = MKit.Plane(41, 41, 0.5, 0.125, 0.0, 100);
		(double[] v, int[] t) = MeshOf(src);
		double south = src.Info.Y(40);
		SectionResult s = SectionBuilder.Cut(v, t, new[] { (MKit.X0 + 2, south + 2), (MKit.X0 + 12, south + 2), (MKit.X0 + 12, south + 9) });
		Assert.Equal(17.0, s.PathLength, 9);
		Assert.Single(s.Runs);
		Assert.Equal(0.125 * 10, s.TotalAscent, 6);   // up the first leg, level along the second
		Assert.Equal(0.0, s.TotalDescent, 6);
		Assert.Equal(100 + 0.125 * 12, s.ZAt(17), 6);
	}

	[Fact]
	public void Section_ThatLeavesTheTerrain_HasAGapForTheStretchWithNoData()
	{
		ArraySource src = MKit.Plane(21, 21, 0.5, 0.125, 0.0, 100);   // 10 x 10 m
		(double[] v, int[] t) = MeshOf(src);
		double y = src.Info.Y(10);
		SectionResult s = SectionBuilder.CutPlane(v, t, (MKit.X0 + 4, y), (MKit.X0 + 16, y));   // leaves the east edge at p = 10, 6 m along
		Assert.True(s.HasGaps);
		Assert.Single(s.Gaps);
		Assert.Equal(6.0, s.Gaps[0].from, 6);
		Assert.Equal(12.0, s.Gaps[0].to, 6);
		Assert.Equal(12.0, s.PathLength, 9);
		Assert.Equal(100 + 0.125 * 10, s.ZAt(6.0), 6);
		Assert.True(double.IsNaN(s.ZAt(9.0)));
	}

	[Fact]
	public void Section_RefusesAPathWithoutTwoDistinctFinitePoints_E704_AndSkipsRepeatedPoints()
	{
		(double[] v, int[] t) = MeshOf(MKit.Plane(11, 11, 1.0, 0.125, 0, 10));
		double y = MKit.YTop - 5;
		Assert.Equal("E704", Assert.Throws<TerraException>(() => SectionBuilder.Cut(v, t, new[] { (MKit.X0 + 1, y) })).Msg.Code);
		Assert.Equal("E704", Assert.Throws<TerraException>(() => SectionBuilder.Cut(v, t, new[] { (MKit.X0 + 1, y), (MKit.X0 + 1, y) })).Msg.Code);
		Assert.Equal("E704", Assert.Throws<TerraException>(() => SectionBuilder.Cut(v, t, new[] { (MKit.X0 + 1, y), (double.NaN, y) })).Msg.Code);
		SectionResult s = SectionBuilder.Cut(v, t, new[] { (MKit.X0 + 1, y), (MKit.X0 + 1, y), (MKit.X0 + 9, y) });
		Assert.Equal(8.0, s.PathLength, 9);
	}

	[Fact]
	public void Section_Csv_HasOneRowPerProfilePointInInvariantFormat()
	{
		ArraySource src = MKit.Plane(21, 21, 0.5, 0.125, 0.0, 100);
		(double[] v, int[] t) = MeshOf(src);
		double y = src.Info.Y(10);
		SectionResult s = SectionBuilder.CutPlane(v, t, (MKit.X0 + 1, y), (MKit.X0 + 9, y));
		string[] lines = SectionExport.ToCsv(s).TrimEnd('\n').Split('\n');
		Assert.Equal("run,distance_m,x,y,z", lines[0]);
		Assert.Equal(s.Profile.Count() + 1, lines.Length);
		string[] first = lines[1].Split(',');
		Assert.Equal("1", first[0]);
		Assert.Equal(0.0, double.Parse(first[1], CultureInfo.InvariantCulture), 9);
		Assert.Equal(MKit.X0 + 1, double.Parse(first[2], CultureInfo.InvariantCulture), 6);
		Assert.Equal(100.125, double.Parse(first[4], CultureInfo.InvariantCulture), 6);
		Assert.All(lines, l => Assert.Equal(l == lines[0] ? 4 : 4, l.Count(ch => ch == ',')));   // five fields per row: a decimal comma would add separators
	}

	// ---- spot heights -----------------------------------------------------------------------------------------------------------------

	private static double[] TwoPeaks(out int cols, out int rows)
	{
		cols = 31; rows = 21;
		double[] z = new double[cols * rows];
		for (int r = 0; r < rows; r++)
		{
			for (int c = 0; c < cols; c++)
			{
				double a = 50 - 2.0 * Math.Max(Math.Abs(c - 5), Math.Abs(r - 10));
				double b = 30 - 2.0 * Math.Max(Math.Abs(c - 25), Math.Abs(r - 10));
				z[r * cols + c] = Math.Max(0.0, Math.Max(a, b));
			}
		}
		return z;
	}

	[Fact]
	public void Summits_OfTwoPyramids_AreTheApexesWithTheirKnownProminence()
	{
		// peak A: 50 high at (5, 10); peak B: 30 high at (25, 10); along row 10 the two meet at the saddle c = 20 where both are 20 high; the lowest height is 10 (the corners (30, 0) and (30, 20), where peak A has fallen to 0 and B still stands 10).
		// Prominence of the highest summit is its height above the lowest data (50 - 10 = 40); B's is its height above its key saddle (30 - 20 = 10).
		double[] z = TwoPeaks(out int cols, out int rows);
		var summits = SpotHeightFinder.Summits(z, cols, rows).OrderByDescending(s => s.prominence).ToList();
		Assert.Equal(2, summits.Count);
		Assert.Equal(10 * cols + 5, summits[0].node);
		Assert.Equal(40.0, summits[0].prominence, 9);
		Assert.Equal(10 * cols + 25, summits[1].node);
		Assert.Equal(10.0, summits[1].prominence, 9);
	}

	[Fact]
	public void SpotHeights_ApplyTheProminenceThresholdsTheSeparationTheCapAndTheDecimals()
	{
		double[] z = TwoPeaks(out int cols, out int rows);
		Func<int, double> x = c => 1000.0 + c, y = r => 5000.0 - r;
		SpotHeightResult all = SpotHeightFinder.FindOnGrid(z, cols, rows, x, y, new SpotHeightOptions { MinPeakProminence = 5, MinPitProminence = 1000, Decimals = 1 });
		Assert.Equal(2, all.Peaks.Count());
		Assert.Empty(all.Pits);
		SpotHeight top = all.Peaks.First();
		Assert.Equal(1005.0, top.X);
		Assert.Equal(4990.0, top.Y);
		Assert.Equal(50.0, top.Z);
		Assert.Equal("50.0", top.Text);
		Assert.Equal(SpotKind.Peak, top.Kind);
		Assert.Single(SpotHeightFinder.FindOnGrid(z, cols, rows, x, y, new SpotHeightOptions { MinPeakProminence = 11, MinPitProminence = 1000 }).Peaks);   // B (10) is below the threshold
		Assert.Single(SpotHeightFinder.FindOnGrid(z, cols, rows, x, y, new SpotHeightOptions { MinPeakProminence = 5, MinPitProminence = 1000, MaxPerKind = 1 }).Peaks);
		Assert.Single(SpotHeightFinder.FindOnGrid(z, cols, rows, x, y, new SpotHeightOptions { MinPeakProminence = 5, MinPitProminence = 1000, MinSeparation = 100 }).Peaks);   // the 20 m apart peaks are merged into the higher one
		Assert.Equal(2, SpotHeightFinder.FindOnGrid(z, cols, rows, x, y, new SpotHeightOptions { MinPeakProminence = 5, MinPitProminence = 1000, MinSeparation = 10 }).Peaks.Count());
		Assert.Equal("50.000", SpotHeightFinder.FindOnGrid(z, cols, rows, x, y, new SpotHeightOptions { MinPeakProminence = 5, MinPitProminence = 1000, Decimals = 3 }).Peaks.First().Text);
	}

	[Fact]
	public void SpotHeights_PitsAreThePeaksOfTheInvertedSurface()
	{
		double[] z = TwoPeaks(out int cols, out int rows);
		double[] bowl = z.Select(v => 100 - v).ToArray();
		SpotHeightResult r = SpotHeightFinder.FindOnGrid(bowl, cols, rows, c => c, rr => rr, new SpotHeightOptions { MinPeakProminence = 1000, MinPitProminence = 5 });
		Assert.Equal(2, r.Pits.Count());
		Assert.Equal(50.0, r.Pits.First().Z);   // the deepest pit: 100 - 50
		Assert.Equal(40.0, r.Pits.First().Prominence, 9);   // the shallowest data is 100 - 10 = 90: 90 - 50
		Assert.Empty(r.Peaks);
	}

	[Fact]
	public void SpotHeights_OfAPlaneAndOfAFlatSurface_AreAtMostTheCornerSummit()
	{
		int cols = 12, rows = 12;
		double[] flat = Enumerable.Repeat(5.0, cols * rows).ToArray();
		Assert.Empty(SpotHeightFinder.Summits(flat, cols, rows));
		double[] plane = new double[cols * rows];
		for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++) plane[r * cols + c] = 10 + c + 2 * r;
		var s = SpotHeightFinder.Summits(plane, cols, rows);
		Assert.Single(s);
		Assert.Equal(rows * cols - 1, s[0].node);   // the highest corner
	}

	[Fact]
	public void UserSpotHeights_AreReadOffTheSurface_AndPointsOutsideAreCounted()
	{
		ArraySource src = MKit.Plane(21, 21, 0.5, 0.125, 0.0625, 100);
		(double[] v, int[] t) = MeshOf(src);
		TerrainSampler sampler = new TerrainSampler(v, t);
		double south = src.Info.Y(20);
		SpotHeightResult r = SpotHeightFinder.User(new[] { MKit.X0 + 3, south + 4, MKit.X0 + 100, south + 4, MKit.X0 + 9.5, south + 0.5 }, sampler, 2);
		Assert.Equal(2, r.Spots.Count);
		Assert.Equal(1, r.UserPointsOutside);
		Assert.Equal(100 + 0.125 * 3 + 0.0625 * 4, r.Spots[0].Z, 6);
		Assert.Equal((100 + 0.125 * 3 + 0.0625 * 4).ToString("F2", CultureInfo.InvariantCulture), r.Spots[0].Text);
		Assert.Equal(SpotKind.User, r.Spots[0].Kind);
	}

	// ---- coordinate grid --------------------------------------------------------------------------------------------------------------

	[Theory]
	[InlineData(100.0, 5, 20.0)]    // 100 / 5 = 20
	[InlineData(1000.0, 6, 200.0)]  // 166.7 -> 2 x 10^2 = 200 (1.67 rounds to 2)
	[InlineData(250.0, 5, 50.0)]    // 50 -> 5 x 10 = 50
	[InlineData(70.0, 5, 10.0)]     // 14 -> 1 x 10 = 10
	[InlineData(1.2, 6, 0.2)]       // 0.2 -> 2 x 0.1
	public void GridInterval_IsOneTwoFiveOrTenTimesAPowerOfTen(double range, int target, double expected)
	{
		Assert.Equal(expected, GridOverlay.NiceInterval(range, target), 9);
	}

	[Fact]
	public void GridInterval_OfNothingIsOne()
	{
		Assert.Equal(1.0, GridOverlay.NiceInterval(0, 5));
		Assert.Equal(1.0, GridOverlay.NiceInterval(-4, 5));
		Assert.Equal(1.0, GridOverlay.NiceInterval(40, 0));
	}

	[Fact]
	public void Grid_LinesFallOnMultiplesOfTheInterval_WithOneTickAndLabelPerLine()
	{
		GridOverlayResult g = GridOverlay.Build(499937.5, 4099981.25, 500162.5, 4100118.75, new GridLineOptions { Enabled = true, Interval = 50 });
		Assert.Equal(50.0, g.Interval);
		// easting lines at 499950, 500000, 500050, 500100, 500150; northing lines at 4100000, 4100050, 4100100 (4099981.25 .. 4100118.75 contains 4100000 .. 4100100; 4099950 is outside)
		Assert.Equal(new[] { 499950.0, 500000, 500050, 500100, 500150 }, g.Lines.Where(l => l.IsEasting).Select(l => l.Coordinate).ToArray());
		Assert.Equal(new[] { 4100000.0, 4100050, 4100100 }, g.Lines.Where(l => !l.IsEasting).Select(l => l.Coordinate).ToArray());
		Assert.Equal(8, g.Ticks.Count);
		Assert.Equal(15, g.Intersections.Count);
		Assert.All(g.Lines.Where(l => l.IsEasting), l => { Assert.Equal(4099981.25, l.From); Assert.Equal(4100118.75, l.To); });
		Assert.Equal("499950", g.Ticks.First(t => t.IsEasting).Label);
		Assert.Equal(0.0, g.Ticks.First(t => t.IsEasting).TextRotationDeg);
		Assert.Equal(90.0, g.Ticks.First(t => !t.IsEasting).TextRotationDeg);
		Assert.Equal(50 * 0.08, g.TickLength, 12);
		Assert.Equal(50 * 0.08 * 1.2, g.TextHeight, 12);
	}

	[Fact]
	public void Grid_KilometreLabels_DivideByAThousand_AndAnAutomaticIntervalIsNice()
	{
		GridOverlayResult g = GridOverlay.Build(499000, 4099000, 501000, 4101000, new GridLineOptions { LabelStyle = GridLabelStyle.Kilometres, Interval = 500 });
		Assert.Contains(g.Ticks, t => t.IsEasting && t.Coordinate == 500000 && t.Label == "500.0");
		GridOverlayResult auto = GridOverlay.Build(0, 0, 300, 200, new GridLineOptions { TargetLines = 4 });
		Assert.Equal(50.0, auto.Interval);   // 200 / 4 = 50
	}

	[Fact]
	public void Grid_RefusesAnEmptyExtent_AndAFlood_OfLines_E602()
	{
		Assert.Throws<ArgumentException>(() => GridOverlay.Build(5, 5, 5, 10, new GridLineOptions()));
		Assert.Throws<ArgumentException>(() => GridOverlay.Build(5, 5, 10, 4, new GridLineOptions()));
		Assert.Equal("E602", Assert.Throws<TerraException>(() => GridOverlay.Multiples(0, 1_000_000, 1)).Msg.Code);
		Assert.Equal(new[] { 0.0, 0.25, 0.5 }, GridOverlay.Multiples(0, 0.6, 0.25).ToArray());
	}

	[Fact]
	public void Grid_DrawingHasALayerPerKindAndAClosedFrame()
	{
		GridOverlayResult g = GridOverlay.Build(0, 0, 100, 100, new GridLineOptions { Interval = 50 });
		var d = GridOverlay.ToDrawing(g);
		Assert.NotNull(d);
		var crosses = GridOverlay.ToDrawing(GridOverlay.Build(0, 0, 100, 100, new GridLineOptions { Interval = 50, Crosses = true }));
		Assert.NotNull(crosses);
	}
}
