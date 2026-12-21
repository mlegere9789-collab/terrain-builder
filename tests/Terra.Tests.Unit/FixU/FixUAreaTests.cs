using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Mosaic;
using Terra.Pipeline;
using Terra.Style;
using Terra.Surface;
using Terra.Tests.FixM;
using Xunit;

namespace Terra.Tests.FixU;

/// <summary>QC-7 M-2, part 5: the area tools of the plan (B-04 whole tiles, B-05 buffer, B-07 detail zones, B-09 preview statistics, B-10 saved areas): the expected numbers are derived by hand from analytic surfaces.</summary>
public sealed class FixUAreaTests
{
	// ---- B-04 whole tiles ----------------------------------------------------------------------------------------------------------------

	private static MosaicSource TwoTiles()
	{
		ArraySource west = MKit.Tile(11, 11, 1.0, MKit.X0, MKit.YTop, (x, y) => 10.0 + 0.1 * (x - MKit.X0));
		ArraySource east = MKit.Tile(11, 11, 1.0, MKit.X0 + 11.0, MKit.YTop, (x, y) => 10.0 + 0.1 * (x - MKit.X0));
		return new MosaicSource(new List<(IElevationSource, string)> { (west, "site_west_1"), (east, "site_east_1") }, OverlapRule.First);
	}

	[Fact]
	public void TheWholeMosaicArea_IsTheRectangleOfEveryNode_AndATileAreaIsThatTileExactly()
	{
		MosaicSource m = TwoTiles();
		GridInfo g = m.Info;
		Assert.Equal(22, g.Cols);
		Aoi whole = AoiTools.WholeMosaic(g);
		Assert.Equal(MKit.X0, whole.XMin);
		Assert.Equal(MKit.X0 + 21.0, whole.XMax);
		Assert.Equal(MKit.YTop - 10.0, whole.YMin);
		Assert.Equal(MKit.YTop, whole.YMax);
		IReadOnlyList<(string Name, GridWindow Rect)> tiles = AoiTools.Tiles(m);
		Assert.Equal(new[] { "site_east_1", "site_west_1" }, tiles.Select(t => t.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
		Assert.Equal(new GridWindow(0, 0, 11, 11), tiles.Single(t => t.Name == "site_west_1").Rect);
		Assert.Equal(new GridWindow(11, 0, 11, 11), tiles.Single(t => t.Name == "site_east_1").Rect);
		Aoi east = AoiTools.FromTiles(m, new[] { "site_east_1" }).Single();
		Assert.Equal(MKit.X0 + 11.0, east.XMin);
		Assert.Equal(MKit.X0 + 21.0, east.XMax);
		// two tiles named together are one area that spans both; a name that matches nothing is refused with the list of tiles
		Aoi both = AoiTools.FromTiles(m, new[] { "east", "west" }).Single();
		Assert.Equal(MKit.X0, both.XMin);
		Assert.Equal(MKit.X0 + 21.0, both.XMax);
		TerraException ex = Assert.Throws<TerraException>(() => AoiTools.FromTiles(m, new[] { "south" }));
		Assert.Equal("E130", ex.Msg.Code);
		Assert.Contains("site_west_1", ex.Msg.Evidence);
	}

	// ---- B-05 buffer ---------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void ABuffer_GrowsARectangleOnEverySide_ACircleByItsRadius_AndZeroChangesNothing()
	{
		Aoi r = Aoi.Rect(100, 200, 160, 260, "plot");
		Aoi grown = Buffering.Grow(r, 5.0);
		Assert.Equal((95.0, 195.0, 165.0, 265.0), (grown.XMin, grown.YMin, grown.XMax, grown.YMax));
		Assert.Equal("plot+buffer", grown.Name);
		Assert.Same(r, Buffering.Grow(r, 0.0));
		Assert.Same(r, Buffering.Grow(r, -3.0));
		Aoi c = Aoi.Circle(10, 20, 30, "round");
		Aoi gc = Buffering.Grow(c, 7.5);
		Assert.Equal(37.5, gc.Radius);
		Assert.Equal((10.0, 20.0), (gc.CenterX, gc.CenterY));
	}

	[Fact]
	public void TheColoursAtTheEdgeOfTheArea_ComeFromTheBufferedSurface_SoTheyDoNotShowAnEdgeEffect()
	{
		// a bowl: its normals at the border of the area differ when only the area's own triangles are used (a border vertex has half its faces); the buffered build gives the colours of the whole ground
		SurfaceOptions so = new SurfaceOptions { Mode = SurfaceMode.ExactGrid, Diagonal = DiagonalRule.FixedNW, FaceBudget = long.MaxValue };
		ArraySource bowl = MKit.Paraboloid(31, 31, 1.0, 0.03, 5.0);
		Aoi area = Aoi.Rect(MKit.X0 + 8, MKit.YTop - 22, MKit.X0 + 22, MKit.YTop - 8, "inner");
		SurfaceResult top = ExactGrid.Build(bowl, area, so);
		SurfaceResult whole = ExactGrid.Build(bowl, MKit.Whole(bowl), so);
		StyleOptions style = new StyleOptions { SunAzimuth = 315.0, SunAltitude = 40.0 };
		Func<SurfaceResult, int[]> shade = s => VertexColors.Compute(s.Vertices, s.Triangles, style, ColorMode.Hillshade, 0, 20);
		int[] plain = shade(top);
		int[] buffered = Buffering.BufferedColors(bowl, area, so, top, shade, 3.0, out SurfaceResult bufTop);
		Assert.Equal(top.VertexCount, buffered.Length);
		int[] full = shade(whole);
		int differ = 0;
		for (int i = 0; i < top.VertexCount; i++)
		{
			int col = (int)Math.Round((top.Vertices[3 * i] - bowl.Info.X0) / bowl.Info.Dx);
			int row = (int)Math.Round((top.Vertices[3 * i + 1] - bowl.Info.Y0) / bowl.Info.Dy);
			int w = whole.NodeToVertex.Get(col, row);
			Assert.Equal(full[w], buffered[i]);            // every vertex of the area has the colour of the same node of the whole ground
			if (plain[i] != full[w])
			{
				differ++;
			}
		}
		Assert.True(differ > 0, "without the buffer the border vertices are shaded from half their faces");
		Assert.True(bufTop.VertexCount > top.VertexCount);
	}

	// ---- B-07 detail zones -----------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void ADetailZone_KeepsItsOwnTighterBound_AndTheRestOfTheModelTheLooserOne()
	{
		ArraySource wave = MKit.Sinusoid(65, 65, 1.0, 3.0, 2.0, 50.0);
		SurfaceOptions so = new SurfaceOptions { Mode = SurfaceMode.AdaptiveTin, MaxError = 0.4, FaceBudget = long.MaxValue };
		TinJobOptions tin = new TinJobOptions();
		double zx0 = MKit.X0 + 20, zx1 = MKit.X0 + 40, zy0 = MKit.YTop - 40, zy1 = MKit.YTop - 20;
		tin.Zones.Add(DetailZone.Rect("house", zx0, zy0, zx1, zy1, 0.02));
		SurfaceResult withZone = TinBuilder.Build(wave, MKit.Whole(wave), so, tin);
		SurfaceResult plain = TinBuilder.Build(wave, MKit.Whole(wave), so, new TinJobOptions());
		ZoneResult zone = withZone.Tin.Zones.Single(z => z.Name == "house");
		Assert.Equal(0.02, zone.Limit);
		Assert.True(zone.Passed, "zone error " + zone.MaxError);
		Assert.True(zone.Nodes > 300);
		// our own measurement: inside the zone every node is within 0.02, everywhere else within 0.4
		float[] z = MKit.ReadAll(wave);
		double worstIn = 0.0, worstOut = 0.0;
		for (int r = 0; r < 65; r++)
		{
			for (int c = 0; c < 65; c++)
			{
				double x = wave.Info.X(c), y = wave.Info.Y(r);
				double h = MKit.HeightAt(withZone.Vertices, withZone.Triangles, x, y);
				if (double.IsNaN(h))
				{
					continue;
				}
				double d = Math.Abs(h - z[r * 65 + c]);
				bool inside = x >= zx0 && x <= zx1 && y >= zy0 && y <= zy1;
				if (inside)
				{
					worstIn = Math.Max(worstIn, d);
				}
				else
				{
					worstOut = Math.Max(worstOut, d);
				}
			}
		}
		Assert.True(worstIn <= 0.02 + 1e-9, "inside: " + worstIn);
		Assert.True(worstOut <= 0.4 + 1e-9, "outside: " + worstOut);
		Assert.True(withZone.TriangleCount > plain.TriangleCount, "the fine zone costs faces");
		// the faces inside the zone are denser than the faces of the same area outside it
		int Faces(SurfaceResult s, double x0, double y0, double x1, double y1) => Enumerable.Range(0, s.TriangleCount).Count(t =>
		{
			double cx = (s.Vertices[3 * s.Triangles[3 * t]] + s.Vertices[3 * s.Triangles[3 * t + 1]] + s.Vertices[3 * s.Triangles[3 * t + 2]]) / 3.0;
			double cy = (s.Vertices[3 * s.Triangles[3 * t] + 1] + s.Vertices[3 * s.Triangles[3 * t + 1] + 1] + s.Vertices[3 * s.Triangles[3 * t + 2] + 1]) / 3.0;
			return cx >= x0 && cx <= x1 && cy >= y0 && cy <= y1;
		});
		Assert.True(Faces(withZone, zx0, zy0, zx1, zy1) > 2 * Faces(plain, zx0, zy0, zx1, zy1));
	}

	// ---- B-09 preview and statistics --------------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheAreaStatistics_AreTheNodeCountsTheHeightsTheAreaAndTheFacesOfTheExactSurface()
	{
		// z = 100 + p (p metres east of the west edge) on 11 x 7 nodes of 1 m; the area takes the nodes of columns 2 to 8 and rows 1 to 5
		ArraySource src = MKit.Plane(11, 7, 1.0, 1.0, 0.0, 100.0);
		Aoi area = Aoi.Rect(MKit.X0 + 2, MKit.YTop - 6 + 1, MKit.X0 + 8, MKit.YTop - 6 + 5, "mid");
		AoiStats s = AoiStatistics.Compute(src, area);
		Assert.Equal("mid", s.Name);
		Assert.Equal(7 * 5, s.NodeCount);
		Assert.Equal(35, s.ValidNodes);
		Assert.Equal(0, s.NodataNodes);
		Assert.Equal(102.0, s.Min, 9);
		Assert.Equal(108.0, s.Max, 9);
		Assert.Equal(105.0, s.Mean, 9);
		Assert.Equal(6.0 * 4.0, s.AreaM2, 9);
		Assert.Equal(24.0, s.NodeAreaM2, 9);           // the cells between the nodes of the area (here the same as its area)
		Assert.Equal(2L * 6 * 4, s.ExactFaces);
		SurfaceResult real = ExactGrid.Build(src, area, new SurfaceOptions { FaceBudget = long.MaxValue });
		Assert.Equal(real.TriangleCount, (int)s.ExactFaces);
		// a node without data is counted apart and takes its four cells away
		ArraySource holed = MKit.Grid(11, 7, 1.0, (p, q) => 100.0 + p, (c, r) => c == 5 && r == 3);
		AoiStats h = AoiStatistics.Compute(holed, area);
		Assert.Equal(35, h.NodeCount);
		Assert.Equal(34, h.ValidNodes);
		Assert.Equal(1, h.NodataNodes);
		Assert.Equal(real.TriangleCount - 8, (int)h.ExactFaces);
		Assert.Equal(real.TriangleCount - 8, ExactGrid.Build(holed, area, new SurfaceOptions { FaceBudget = long.MaxValue }).TriangleCount);
		// an area outside the data is refused
		Assert.Equal("E130", Assert.Throws<TerraException>(() => AoiStatistics.Compute(src, Aoi.Rect(MKit.X0 + 100, MKit.YTop + 100, MKit.X0 + 110, MKit.YTop + 110))).Msg.Code);
		// the area of a circle and of a polygon
		Assert.Equal(Math.PI * 25.0, AoiStatistics.Area(Aoi.Circle(0, 0, 5)), 9);
		Assert.Equal(12.0, AoiStatistics.Area(Aoi.Polygon(new double[] { 0, 0, 4, 0, 4, 3, 0, 3 })), 9);
		Assert.Equal(6.0, AoiStatistics.Area(Aoi.Polygon(new double[] { 0, 0, 4, 0, 0, 3 })), 9);
	}

	// ---- B-10 saved areas -------------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void SavedAreas_AreStoredInTheJobByName_RecalledExactly_AndSurviveTheJobFile()
	{
		Job job = new Job();
		AoiLibrary.Add(job, "plot", Aoi.Rect(10, 20, 30, 50), "the building plot");
		AoiLibrary.Add(job, "pond", Aoi.Circle(5, 6, 7));
		AoiLibrary.Add(job, "lot", Aoi.Polygon(new double[] { 0, 0, 10, 0, 10, 10, 0, 10 }));
		Assert.Equal(new[] { "lot", "plot", "pond" }, AoiLibrary.List(job).Select(n => n.Name).ToArray());      // listed by name
		Assert.Equal("the building plot", AoiLibrary.Find(job, "PLOT").Note);        // names are found whatever the case
		// a name is taken once, unless the new area replaces the old
		Assert.Throws<InvalidOperationException>(() => AoiLibrary.Add(job, "plot", Aoi.Rect(0, 0, 1, 1)));
		Assert.Throws<ArgumentException>(() => AoiLibrary.Add(job, "  ", Aoi.Rect(0, 0, 1, 1)));
		AoiLibrary.Add(job, "plot", Aoi.Rect(11, 21, 31, 51), replace: true);
		Assert.Equal(3, AoiLibrary.List(job).Count);
		// the job file keeps them
		Job back = Job.FromJson(job.ToJson());
		Assert.Equal(3, AoiLibrary.List(back).Count);
		Aoi recalled = AoiLibrary.Recall(back, "plot");
		Assert.Same(recalled, back.Aoi);
		Assert.Equal((11.0, 21.0, 31.0, 51.0), (recalled.XMin, recalled.YMin, recalled.XMax, recalled.YMax));
		Aoi pond = AoiLibrary.Recall(back, "pond");
		Assert.Equal(AoiShape.Circle, pond.Shape);
		Assert.Equal((5.0, 6.0, 7.0), (pond.CenterX, pond.CenterY, pond.Radius));
		Aoi lot = AoiLibrary.Recall(back, "lot");
		Assert.Equal(new double[] { 0, 0, 10, 0, 10, 10, 0, 10 }, lot.PolygonXY);
		Assert.Throws<KeyNotFoundException>(() => AoiLibrary.Recall(back, "moat"));
		// changing the recalled area does not change the saved one
		Assert.True(AoiLibrary.Remove(back, "pond"));
		Assert.False(AoiLibrary.Remove(back, "pond"));
		Assert.Equal(2, AoiLibrary.List(back).Count);
		NamedAoi current = AoiLibrary.SaveCurrent(back, "current");
		Assert.Equal("current", current.Name);
		Assert.Equal(lot.PolygonXY, current.Aoi.PolygonXY);
		Assert.Throws<InvalidOperationException>(() => AoiLibrary.SaveCurrent(new Job(), "none"));
	}
}
