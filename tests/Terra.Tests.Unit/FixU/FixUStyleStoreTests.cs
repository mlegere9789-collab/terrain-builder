using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO;
using Terra.Style;
using Terra.Surface;
using Terra.Tests.FixM;
using Xunit;

namespace Terra.Tests.FixU;

/// <summary>
/// QC-7 M-2, part 3: texture draping (C-08), style presets (C-14), contour labels (DG-02), footprints (DG-06), break lines (S-04), the tile-name parser (I-04) and the checksum (I-10).
/// Each expected number is derived by hand from the geometry, the standard, or the plan's own convention.
/// </summary>
public sealed class FixUStyleStoreTests
{
	private static void Near(double expected, double actual, double tolerance) => Assert.True(Math.Abs(expected - actual) <= tolerance, "expected " + expected.ToString("R") + " but was " + actual.ToString("R"));

	// ---- C-08 texture draping --------------------------------------------------------------------------------------------------------

	[Fact]
	public void ThePlanarUv_OfATile_IsTheDistanceFromItsWestEdgeOverItsWidth_AndFromItsNorthEdgeOverItsHeight()
	{
		// a tile of 100 x 80 pixels of 0.5 m: 50 m wide, 40 m high, its north-west corner at (1000, 2000)
		TextureTile tile = new TextureTile { Width = 100, Height = 80, X0 = 1000.0, Y1 = 2000.0, PixelSize = 0.5, Rgba = new byte[100 * 80 * 4] };
		Assert.Equal((0.5, 0.75), tile.Uv(1025.0, 1990.0));                       // a quarter of the height down: v = 1 - 0.25 with the origin at the bottom
		Assert.Equal((0.5, 0.25), tile.Uv(1025.0, 1990.0, VOrigin.Top));
		Assert.Equal((0.0, 1.0), tile.Uv(1000.0, 2000.0));                        // the north-west corner is the top-left of the image
		Assert.Equal((1.0, 0.0), tile.Uv(1050.0, 1960.0));                        // the south-east corner
		Assert.Equal((0.0, 0.0), tile.Uv(1000.0, 1960.0));
		Assert.Equal((-0.1, 1.0), tile.Uv(995.0, 2000.0));                        // outside the tile the coordinate leaves 0..1
	}

	[Fact]
	public void SamplingATexture_IsBilinearBetweenTexelCentres_AndClampsAtTheEdges()
	{
		// 2 x 2 texels: top row (red, green), bottom row (blue, white); the texel centres are at u, v = 0.25 and 0.75
		byte[] rgba =
		{
			255, 0, 0, 255,    0, 255, 0, 255,
			0, 0, 255, 255,    255, 255, 255, 255,
		};
		TextureTile tile = new TextureTile { Width = 2, Height = 2, X0 = 0, Y1 = 2, PixelSize = 1.0, Rgba = rgba };
		Assert.Equal(((byte)255, (byte)0, (byte)0, (byte)255), tile.SampleUv(0.25, 0.75));          // the centre of the top-left texel (bottom origin: v = 0.75 is the top row)
		Assert.Equal(((byte)255, (byte)255, (byte)255, (byte)255), tile.SampleUv(0.75, 0.25));
		// the middle of the picture is the mean of the four: (255 + 0 + 0 + 255) / 4 = 127.5 -> 128 (rounded half to even gives 128), likewise for green and blue
		Assert.Equal(((byte)128, (byte)128, (byte)128, (byte)255), tile.SampleUv(0.5, 0.5));
		// half-way along the top row, between red and green
		Assert.Equal(((byte)128, (byte)128, (byte)0, (byte)255), tile.SampleUv(0.5, 0.75));
		// outside the picture the nearest texel is used
		Assert.Equal(((byte)255, (byte)0, (byte)0, (byte)255), tile.SampleUv(-3.0, 4.0));
		Assert.Equal(((byte)255, (byte)255, (byte)255, (byte)255), tile.SampleUv(9.0, -9.0));
		// with the origin at the top the same texel is read with v mirrored
		Assert.Equal(((byte)255, (byte)0, (byte)0, (byte)255), tile.SampleUv(0.25, 0.25, VOrigin.Top));
	}

	private sealed class LinearPainter : IPixelPainter
	{
		public bool TryColor(double x, double y, double z, int topTriangle, out byte r, out byte g, out byte b)
		{
			r = (byte)Math.Round(10.0 + 40.0 * (x - MKit.X0));
			g = (byte)Math.Round(10.0 + 40.0 * (y - (MKit.YTop - 4.0)));
			b = 77;
			return true;
		}
	}

	[Fact]
	public void DrapingATexture_GivesEveryTriangleCornerTheColourThePainterHasAtItsPlace()
	{
		// a 4 x 4 m terrain; a picture whose red grows with x and green with y (40 levels per metre), draped on it with texels of 5 cm
		SurfaceResult s = MKit.Exact(MKit.Plane(5, 5, 1.0, 0.25, 0.125, 3.0));
		AtlasResult atlas = AtlasBuilder.Build(new AtlasRequest
		{
			Verts = s.Vertices,
			TopVertexCount = s.VertexCount,
			Triangles = s.Triangles,
			TopTriangleCount = s.TriangleCount,
			BaseColors = new int[s.VertexCount],
			Painter = new LinearPainter(),
			Options = new TextureOptions { TexturePixelSize = 0.05, MaxTextureSize = 4096 },
			AutoPixelSize = 0.5,
			Crs = "EPSG:32631",
		});
		TextureSet set = atlas.Set;
		Assert.Single(set.Tiles);
		Assert.Equal(0.05, set.PixelSize);
		Assert.Equal(1.0, atlas.Coverage, 9);
		Assert.All(set.TriangleTile, t => Assert.Equal(0, t));
		Assert.Equal(1, set.Tiles.Count);
		for (int tri = 0; tri < s.TriangleCount; tri++)
		{
			for (int k = 0; k < 3; k++)
			{
				int v = s.Triangles[3 * tri + k];
				double x = s.Vertices[3 * v], y = s.Vertices[3 * v + 1];
				(double u, double vv) = set.CornerUv(tri, x, y);
				Assert.InRange(u, -1e-9, 1.0 + 1e-9);
				Assert.InRange(vv, -1e-9, 1.0 + 1e-9);
				var (r, g, b, a) = set.Tiles[0].SampleUv(u, vv);
				Near(10.0 + 40.0 * (x - MKit.X0), r, 2.5);                      // half a texel of gradient: 40 * 0.05 / 2 = 1, plus rounding
				Near(10.0 + 40.0 * (y - (MKit.YTop - 4.0)), g, 2.5);
				Assert.Equal(77, b);
				Assert.Equal(255, a);
			}
		}
		// the texture is stored losslessly: the payload decodes to the same picture
		TextureSet back = TextureSet.Decode(set.Encode());
		Assert.Equal(set.Tiles[0].Width, back.Tiles[0].Width);
		Assert.Equal(set.Tiles[0].Height, back.Tiles[0].Height);
		Assert.Equal(set.Tiles[0].X0, back.Tiles[0].X0);
		Assert.Equal(set.Tiles[0].Y1, back.Tiles[0].Y1);
		Assert.Equal(set.Tiles[0].Rgba.Length, back.Tiles[0].Rgba.Length);
		Assert.Equal(set.Tiles[0].Rgba, back.Tiles[0].Rgba);
		Assert.Equal(set.TriangleTile, back.TriangleTile);
		Assert.Equal("EPSG:32631", back.Crs);
		// the same input gives the same bytes
		Assert.Equal(set.Encode(), AtlasBuilder.Build(new AtlasRequest { Verts = s.Vertices, TopVertexCount = s.VertexCount, Triangles = s.Triangles, TopTriangleCount = s.TriangleCount, BaseColors = new int[s.VertexCount], Painter = new LinearPainter(), Options = new TextureOptions { TexturePixelSize = 0.05 }, AutoPixelSize = 0.5, Crs = "EPSG:32631" }).Set.Encode());
	}

	[Fact]
	public void AGreatTerrain_RaisesTheTexelSizeToRespectTheTextureLimits_AndSaysSo()
	{
		SurfaceResult s = MKit.Exact(MKit.Plane(21, 21, 1.0, 0.0, 0.0, 3.0));       // 20 x 20 m
		AtlasResult atlas = AtlasBuilder.Build(new AtlasRequest
		{
			Verts = s.Vertices, TopVertexCount = s.VertexCount, Triangles = s.Triangles, TopTriangleCount = s.TriangleCount, BaseColors = new int[s.VertexCount], Painter = new LinearPainter(),
			Options = new TextureOptions { TexturePixelSize = 0.01, MaxTotalPixels = 250_000 }, AutoPixelSize = 0.5,
		});
		// 20 m at 0.01 m is 2,001 x 2,001 = 4 million texels: over the limit of 250,000, so the texel grows by 25 % steps until 500 x 500 fit
		Assert.True(atlas.Set.PixelSize > 0.01);
		long texels = atlas.Set.Tiles.Sum(t => (long)t.Width * t.Height);
		Assert.True(texels <= 250_000 + 4 * 600, "texels: " + texels);
		Assert.Contains(atlas.Notes, n => n.Contains("the texel size was raised from 0.01 m"));
		Assert.Equal(0.01, atlas.RequestedPixelSize, 12);
		Assert.Equal("E130", Assert.Throws<TerraException>(() => AtlasBuilder.Build(new AtlasRequest { Verts = s.Vertices, Triangles = s.Triangles, TopTriangleCount = 0, Painter = new LinearPainter() })).Msg.Code);
	}

	// ---- C-14 style presets ----------------------------------------------------------------------------------------------------------

	[Fact]
	public void AStylePreset_SavedFromAJob_AppliesBackExactly_AndKeepsOnlyStyleAndDerivedSettings()
	{
		Job job = new Job();
		job.ColorMode = "Slope";
		job.Style.Ramp = "classic";
		job.Style.SunAzimuth = 100.0;
		job.Style.SunAltitude = 20.0;
		job.Style.HillshadeStrength = 0.6;
		job.Style.BandInterval = 5.0;
		job.Style.SlopeThresholds = new[] { 5.0, 15.0 };
		job.Style.ContourInterval = 2.5;
		job.Style.IndexInterval = 4;
		job.Style.Water.Level = 12.5;
		job.Surface.MaxError = 0.123;       // not a style setting
		StylePreset preset = StylePreset.FromJob(job, "Nairobi relief", "for the highland sheet", "Wanjiru");
		Assert.Equal(new List<string>(), preset.Validate());
		string json = preset.ToJson();
		Assert.DoesNotContain("0.123", json);
		StylePreset.ImportResult back = StylePreset.Import(json);
		Assert.Empty(back.UnknownMembers);
		Assert.Equal("Nairobi relief", back.Preset.Name);
		Assert.Equal("Wanjiru", back.Preset.Author);
		Job other = new Job();
		other.Surface.MaxError = 0.5;
		back.Preset.ApplyTo(other);
		Assert.Equal("Slope", other.ColorMode);
		Assert.Equal("classic", other.Style.Ramp);
		Assert.Equal(100.0, other.Style.SunAzimuth);
		Assert.Equal(20.0, other.Style.SunAltitude);
		Assert.Equal(0.6, other.Style.HillshadeStrength);
		Assert.Equal(5.0, other.Style.BandInterval);
		Assert.Equal(new[] { 5.0, 15.0 }, other.Style.SlopeThresholds);
		Assert.Equal(2.5, other.Style.ContourInterval);
		Assert.Equal(4, other.Style.IndexInterval);
		Assert.Equal(12.5, other.Style.Water.Level);
		Assert.Equal(0.5, other.Surface.MaxError);                // untouched
		// the file round-trips byte for byte
		Assert.Equal(json, back.Preset.ToJson());
	}

	[Fact]
	public void AStylePreset_File_IsSmallAndPlain_AndASettingOutOfItsRangeIsRefused_E702()
	{
		string dir = FixUKit.NewDir("preset");
		try
		{
			StylePreset p = StylePreset.FromJob(new Job(), "Kyoto", "temples");
			string path = Path.Combine(dir, "kyoto" + StylePreset.Extension);
			p.Save(path);
			Assert.True(new FileInfo(path).Length < StylePreset.MaxBytes);
			StylePreset.ImportResult loaded = StylePreset.Load(path);
			Assert.Equal("Kyoto", loaded.Preset.Name);
			Assert.Equal(p.ToJson(), loaded.Preset.ToJson());
			// a sun lower than 5 degrees, a strength above 1, a name that is empty, a colour mode that does not exist
			foreach (Action<StylePreset> bad in new Action<StylePreset>[] { x => x.Style.SunAltitude = 3.0, x => x.Style.HillshadeStrength = 1.5, x => x.Name = "", x => x.ColorMode = "Sepia", x => x.Style.SunAzimuth = 400.0, x => x.Schema = 2 })
			{
				StylePreset q = StylePreset.Import(p.ToJson()).Preset;
				bad(q);
				Assert.NotEmpty(q.Validate());
				Assert.Equal("E702", Assert.Throws<TerraException>(() => q.ApplyTo(new Job())).Msg.Code);
			}
			// a document that is not JSON, or empty, or too large
			Assert.Equal("E702", Assert.Throws<TerraException>(() => StylePreset.Import("")).Msg.Code);
			Assert.Equal("E702", Assert.Throws<TerraException>(() => StylePreset.Import(new string(' ', StylePreset.MaxBytes + 10))).Msg.Code);
			// members that this version does not know are listed and ignored (W701), never fatal
			string withExtra = p.ToJson().Replace("\"format\":", "\"future\": 1, \"format\":");
			Assert.Contains("future", StylePreset.Import(withExtra).UnknownMembers);
			Assert.Equal("W701", StylePreset.Import(withExtra).Warning.Code);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void EveryBundledPreset_IsValid_NamedOnce_AndAppliesToAJob()
	{
		Assert.NotEmpty(StylePresetLibrary.Bundled);
		Assert.Equal(StylePresetLibrary.Bundled.Count, StylePresetLibrary.Bundled.Select(p => p.Name.ToLowerInvariant()).Distinct().Count());
		foreach (StylePreset p in StylePresetLibrary.Bundled)
		{
			Assert.Empty(p.Validate());
			Job j = new Job();
			p.ApplyTo(j);
			Assert.Equal(p.ColorMode, j.ColorMode);
			Assert.Same(p, StylePresetLibrary.Find(p.Name));
		}
		Assert.Null(StylePresetLibrary.Find("no such preset"));
	}

	// ---- DG-02 contour labelling ------------------------------------------------------------------------------------------------------

	private static List<Polyline> VerticalContours(params double[] levels) => levels.Select((l, i) => new Polyline(l, i % 2 == 0, new List<(double x, double y, double z)> { (10.0 * l, 0.0, l), (10.0 * l, 100.0, l) }, false)).ToList();

	[Fact]
	public void ContourLabels_SitOnTheirLine_ReadTheLevel_AndAreAtLeastTheSpacingApart()
	{
		List<Polyline> lines = VerticalContours(10, 15, 20);                          // lines at x = 100, 150, 200, 100 m long; 10 and 20 are index lines
		List<ContourLabel> labels = ContourLabeler.Place(lines, 5.0, new LabelOptions { Enabled = true, Spacing = 30.0, TextHeight = 2.0, IndexOnly = false });
		Assert.NotEmpty(labels);
		foreach (ContourLabel l in labels)
		{
			Near(10.0 * l.Level, l.X, 1e-9);                                          // on its own line
			Assert.Equal(l.Level, l.Z);
			Assert.Equal(((int)l.Level).ToString(), l.Text);                          // an interval of 5 needs no decimals
			Assert.InRange(l.Y, 0.0, 100.0);
			Assert.Equal(2.0, l.TextHeight);
			Assert.Equal(l.Text.Length * 0.6 * 2.0, l.Width, 9);
			Assert.Equal(4, l.Box.Length);
		}
		foreach (var g in labels.GroupBy(l => l.LineIndex))
		{
			double[] ys = g.Select(l => l.Y).OrderBy(y => y).ToArray();
			for (int i = 1; i < ys.Length; i++)
			{
				Assert.True(ys[i] - ys[i - 1] >= 30.0 - 1e-6, "labels of one line are at least the spacing apart");
			}
			Assert.InRange(ys.Length, 2, 4);                                          // 100 m at a spacing of 30 m
		}
		// no two label boxes overlap
		for (int i = 0; i < labels.Count; i++)
		{
			for (int j = i + 1; j < labels.Count; j++)
			{
				Assert.False(ContourLabeler.Overlap(labels[i].Box, labels[j].Box), i + " and " + j);
			}
		}
		// the index lines only
		List<ContourLabel> indexOnly = ContourLabeler.Place(lines, 5.0, new LabelOptions { Spacing = 30.0, TextHeight = 2.0, IndexOnly = true });
		Assert.All(indexOnly, l => Assert.True(l.Level == 10 || l.Level == 20));
		Assert.Contains(indexOnly, l => l.Level == 10);
		Assert.DoesNotContain(indexOnly, l => l.Level == 15);
	}

	[Fact]
	public void ContourLabelText_NeedsAsManyDecimalsAsTheInterval_AndNegativeZeroIsWrittenAsZero()
	{
		Assert.Equal(0, ContourLabeler.DecimalsFor(5.0));
		Assert.Equal(1, ContourLabeler.DecimalsFor(0.5));
		Assert.Equal(2, ContourLabeler.DecimalsFor(0.25));
		Assert.Equal(1, ContourLabeler.DecimalsFor(2.5));
		Assert.Equal(3, ContourLabeler.DecimalsFor(0.125));
		Assert.Equal(3, ContourLabeler.DecimalsFor(Math.PI));        // no short decimal form: three
		Assert.Equal("12.50", ContourLabeler.Format(12.5, 2));
		Assert.Equal("0.0", ContourLabeler.Format(-0.0001, 1));
		Assert.Equal("-2", ContourLabeler.Format(-2.0, 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => ContourLabeler.Place(VerticalContours(10), 5.0, new LabelOptions { Spacing = 0.0 }));
		Assert.Throws<ArgumentOutOfRangeException>(() => ContourLabeler.Place(VerticalContours(10), 5.0, new LabelOptions { TextHeight = 0.0 }));
	}

	[Fact]
	public void ContourLabels_OfTheTwoOrientations_ReadInOppositeDirections()
	{
		List<Polyline> lines = VerticalContours(20);
		var up = ContourLabeler.Place(lines, 5.0, new LabelOptions { Spacing = 40.0, TextHeight = 2.0, IndexOnly = false, Orientation = LabelOrientation.TopUphill });
		var down = ContourLabeler.Place(lines, 5.0, new LabelOptions { Spacing = 40.0, TextHeight = 2.0, IndexOnly = false, Orientation = LabelOrientation.TopDownhill });
		Assert.Equal(up.Count, down.Count);
		Assert.NotEmpty(up);
		for (int i = 0; i < up.Count; i++)
		{
			double d = Math.Abs(((up[i].AngleDeg - down[i].AngleDeg) % 360.0 + 540.0) % 360.0 - 180.0);
			Near(180.0, d, 1e-6);                        // turned half a turn
		}
	}

	// ---- DG-06 footprints ---------------------------------------------------------------------------------------------------------------

	[Fact]
	public void AFootprintOnATiltedPlane_ReportsItsCornerHeightsItsRangeItsAreaAndItsSlope()
	{
		double a = 0.25, b = 0.125;                                  // z = 100 + 0.25 p + 0.125 q over a 20 x 20 m terrain
		SurfaceResult s = MKit.Exact(MKit.Plane(21, 21, 1.0, a, b, 100.0));
		double x0 = MKit.X0 + 5.0, y0 = MKit.YTop - 20.0 + 4.0;
		FootprintPolygon fp = new FootprintPolygon { Name = "shed", Outer = new[] { (x0, y0), (x0 + 6.0, y0), (x0 + 6.0, y0 + 4.0), (x0, y0 + 4.0) } };
		Assert.Equal(24.0, fp.Area, 12);
		FootprintReport r = FootprintAnalyzer.Analyze(fp, s.Vertices, s.Triangles);
		Assert.Equal("shed", r.Name);
		Assert.Equal(24.0, r.AreaM2, 9);
		Assert.True(r.FullyOnTerrain);
		Assert.Equal(4, r.Corners.Count);
		double Z(double x, double y) => 100.0 + a * (x - MKit.X0) + b * (y - (MKit.YTop - 20.0));
		for (int i = 0; i < 4; i++)
		{
			Assert.True(r.Corners[i].OnTerrain);
			Near(Z(fp.Outer[i].x, fp.Outer[i].y), r.Corners[i].Z, 1e-9);
		}
		Near(Z(x0, y0), r.MinZ, 1e-9);                                // the south-west corner is the lowest
		Near(Z(x0 + 6, y0 + 4), r.MaxZ, 1e-9);                        // the north-east one the highest
		Near(Z(x0 + 3, y0 + 2), r.MeanZ, 1e-6);                       // the mean of the ground points, which lie symmetric about the centre
		double slope = Math.Atan(Math.Sqrt(a * a + b * b)) * 180.0 / Math.PI;
		Near(slope, r.MeanSlopeDeg, 1e-6);                            // the fitted plane
		Near(slope, r.MeanSurfaceSlopeDeg, 1e-6);                     // the mean slope of the triangles under it
		Assert.NotNull(r.Plane);
		Near(Z(x0 + 3, y0 + 2), r.Plane.ZAt(x0 + 3, y0 + 2), 1e-6);
		Assert.Contains("shed", r.ToText());
	}

	[Fact]
	public void AFootprintPartlyOffTheTerrain_SaysWhichCornersAreOff_AndIsNotFullyOnTheTerrain()
	{
		SurfaceResult s = MKit.Exact(MKit.Plane(11, 11, 1.0, 0.0, 0.0, 10.0));       // 10 x 10 m
		double x0 = MKit.X0 + 7.0, y0 = MKit.YTop - 10.0 + 2.0;
		FootprintPolygon fp = new FootprintPolygon { Name = "half", Outer = new[] { (x0, y0), (x0 + 6.0, y0), (x0 + 6.0, y0 + 4.0), (x0, y0 + 4.0) } };
		FootprintReport r = FootprintAnalyzer.Analyze(fp, s.Vertices, s.Triangles);
		Assert.False(r.FullyOnTerrain);
		Assert.Equal(new[] { true, false, false, true }, r.Corners.Select(c => c.OnTerrain).ToArray());
		Assert.True(double.IsNaN(r.Corners[1].Z));
		Near(10.0, r.MinZ, 1e-9);
		Near(10.0, r.MaxZ, 1e-9);
		Near(0.0, r.MeanSlopeDeg, 1e-6);
		Assert.NotEmpty(r.Messages);
	}

	// ---- S-04 break lines ---------------------------------------------------------------------------------------------------------------

	[Fact]
	public void ABreakLine_AlongARidge_KeepsItsEdgesInTheAdaptiveSurface_WhereTheErrorBoundWouldDropThem()
	{
		// a roof: z = 10 - 0.5 |p - 20| over 40 x 40 m. With a loose bound of 0.6 m a TIN does not need the ridge at all; the break line forces its edges in
		ArraySource roof = MKit.Grid(41, 41, 1.0, (p, q) => 10.0 - 0.5 * Math.Abs(p - 20.0));
		SurfaceOptions so = new SurfaceOptions { Mode = SurfaceMode.AdaptiveTin, MaxError = 0.6, FaceBudget = long.MaxValue };
		Aoi aoi = MKit.Whole(roof);
		TinJobOptions plain = new TinJobOptions();
		SurfaceResult without = TinBuilder.Build(roof, aoi, so, plain);
		TinJobOptions tin = new TinJobOptions();
		double ridgeX = MKit.X0 + 20.0;
		tin.BreakLines.Add(BreakLine.Of("ridge", ridgeX, MKit.YTop - 40.0, ridgeX, MKit.YTop));
		SurfaceResult with = TinBuilder.Build(roof, aoi, so, tin);
		BreakLineResult br = Assert.Single(with.Tin.BreakLines);
		Assert.Equal("ridge", br.Name);
		Assert.Equal(41, br.Nodes);                         // one node per row along the ridge
		Assert.Equal(40, br.Edges);
		Assert.Equal(40, br.EdgesPresent);                  // every edge of the line is an edge of the surface
		Assert.True(MKit.MaxNodeError(roof, with.Vertices, with.Triangles) <= 0.6 + 1e-9);
		// the ridge nodes are vertices at their exact height
		int onRidge = 0;
		for (int i = 0; i < with.VertexCount; i++)
		{
			if (with.Vertices[3 * i] == ridgeX)
			{
				onRidge++;
				Assert.Equal(10.0, with.Vertices[3 * i + 2], 6);
			}
		}
		Assert.Equal(41, onRidge);
		Assert.True(with.TriangleCount >= without.TriangleCount, "forced edges never reduce the number of faces");
		// a break line of one point is refused
		Assert.Equal("E181", Assert.Throws<TerraException>(() => BreakLine.Of("bad", 1.0, 2.0).Validate()).Msg.Code);
	}

	// ---- I-04 tile-name parser, I-10 checksum ----------------------------------------------------------------------------------------------

	[Theory]
	[InlineData("LHD_FXX_1059_6307_MNT_O_0M50_LAMB93_IGN69.tif", "FXX", 1059, 6307, "MNT", "LAMB93", "IGN69", "O,0M50")]
	[InlineData("LHD_COR_0540_6140_MNS_O_0M50_LAMB93_IGN78C.tif", "COR", 540, 6140, "MNS", "LAMB93", "IGN78C", "O,0M50")]
	[InlineData("lhd_fxx_0001_0002_mnh_utm32n_ngf.TIF", "fxx", 1, 2, "MNH", "UTM32N", "NGF", "")]
	[InlineData("/data/tiles/LHD_FXX_0870_6573_MNT_LAMB93_IGN69.asc", "FXX", 870, 6573, "MNT", "LAMB93", "IGN69", "")]
	[InlineData("LHD_FXX_1059_6307_MNT_O_0M50_LAMB93.tif", "FXX", 1059, 6307, "MNT", "LAMB93", "", "O,0M50")]
	public void TheTileNameParser_ReadsTheZoneTheKilometreSquareTheProductTheSystemsAndTheExtraTokens(string name, string zone, int x, int y, string product, string srs, string vertical, string extra)
	{
		Assert.True(IgnNameParser.TryParse(name, out IgnName n));
		Assert.Equal(zone, n.Zone);
		Assert.Equal(x, n.XKm);
		Assert.Equal(y, n.YKm);
		Assert.Equal(product, n.Product);
		Assert.Equal(srs, n.Srs);
		Assert.Equal(vertical, n.Vertical);
		Assert.Equal(extra, string.Join(",", n.Extra));
	}

	[Theory]
	[InlineData("tile.tif")]
	[InlineData("LHD_FXX_1059_6307.tif")]
	[InlineData("LHD_FXX_ab_6307_MNT.tif")]
	[InlineData("LHD_FXX_1059_6307_DSM_LAMB93.tif")]
	[InlineData("LHD_FXX_-5_6307_MNT.tif")]
	[InlineData("")]
	public void TheTileNameParser_RefusesWhatIsNotATileName(string name)
	{
		Assert.False(IgnNameParser.TryParse(name, out IgnName n));
		Assert.Null(n);
	}

	[Fact]
	public void TheChecksum_IsTheStandardSha256_OfTheBytesOfTheFile()
	{
		string dir = FixUKit.NewDir("sha");
		try
		{
			string abc = Path.Combine(dir, "abc.bin");
			File.WriteAllBytes(abc, System.Text.Encoding.ASCII.GetBytes("abc"));
			Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", Hashing.Sha256File(abc).ToLowerInvariant());          // FIPS 180-2 test vector
			string empty = Path.Combine(dir, "empty.bin");
			File.WriteAllBytes(empty, new byte[0]);
			Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", Hashing.Sha256File(empty).ToLowerInvariant());
			string million = Path.Combine(dir, "million.bin");
			File.WriteAllBytes(million, Enumerable.Repeat((byte)'a', 1_000_000).ToArray());
			Assert.Equal("cdc76e5c9914fb9281a1c7e284d73e67f1809a48a497200e046d39ccc7112cd0", Hashing.Sha256File(million).ToLowerInvariant());     // FIPS 180-2: one million 'a'
			double last = -1.0;
			Hashing.Sha256File(million, p => { Assert.InRange(p, 0.0, 1.0); Assert.True(p >= last); last = p; });
			Assert.Equal(1.0, last, 6);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}
}
