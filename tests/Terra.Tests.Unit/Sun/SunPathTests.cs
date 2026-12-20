using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Sun;

public class SunPathTests
{
	private static SunPathModel Model(double lat, double lon, string zone, int year = 2026)
	{
		return SunPath.Build(new Observer(lat, lon), TimeZoneDb.Find(zone), year);
	}

	[Theory]
	[InlineData(SkyProjection.Stereographic)]
	[InlineData(SkyProjection.Equidistant)]
	[InlineData(SkyProjection.Orthographic)]
	public void ProjectionPutsTheHorizonOnTheUnitCircleAndTheZenithAtTheCentre(SkyProjection p)
	{
		SunPath.Project(p, 0, 90, out double x, out double y);
		Assert.Equal(0.0, Math.Sqrt(x * x + y * y), 9);
		foreach (double az in new[] { 0.0, 37.0, 90.0, 180.0, 291.0 })
		{
			SunPath.Project(p, az, 0, out x, out y);
			Assert.Equal(1.0, Math.Sqrt(x * x + y * y), 9);
		}
		// north is up (+y), east is right (+x)
		SunPath.Project(p, 0, 30, out x, out y);
		Assert.True(y > 0 && Math.Abs(x) < 1e-12);
		SunPath.Project(p, 90, 30, out x, out y);
		Assert.True(x > 0 && Math.Abs(y) < 1e-12);
		// radius grows as the sun gets lower
		double Radius(double el)
		{
			SunPath.Project(p, 45, el, out double a, out double b);
			return Math.Sqrt(a * a + b * b);
		}
		Assert.True(Radius(60) < Radius(30) && Radius(30) < Radius(5));
	}

	[Fact]
	public void StereographicIsConformalSoRingsAreAtTanHalfTheZenithAngle()
	{
		SunPath.Project(SkyProjection.Stereographic, 0, 45, out _, out double y);
		Assert.Equal(Math.Tan(22.5 * Math.PI / 180.0), y, 9);
		SunPath.Project(SkyProjection.Equidistant, 0, 45, out _, out y);
		Assert.Equal(0.5, y, 9);
		SunPath.Project(SkyProjection.Orthographic, 0, 45, out _, out y);
		Assert.Equal(Math.Cos(45 * Math.PI / 180.0), y, 9);
	}

	[Fact]
	public void ModelHasCurvesForEveryMonthAndTheFourSolarTerms()
	{
		SunPathModel m = Model(46.95, 7.45, "Europe/Zurich");
		Assert.True(m.Days.Count >= 12 && m.Days.Count <= 16);
		Assert.Equal(4, m.Days.Count(d => d.IsSpecial));
		Assert.Contains(m.Days, d => d.Date == new DateTime(2026, 6, 21) || d.Date == new DateTime(2026, 6, 20));
		Assert.True(m.Hours.Count >= 14 && m.Hours.Count <= 20);
		foreach (SunPathCurve c in m.Days)
		{
			Assert.NotEmpty(c.Pieces);
			foreach (double[] piece in c.Pieces)
			{
				for (int i = 0; i + 1 < piece.Length; i += 2)
				{
					Assert.InRange(piece[i], 0.0, 360.0);
					Assert.InRange(piece[i + 1], 0.0, 90.0);
				}
			}
		}
		// the summer solstice path is the highest, the winter solstice path the lowest
		double Max(SunPathCurve c) => c.Pieces.SelectMany(p => Enumerable.Range(0, p.Length / 2).Select(i => p[2 * i + 1])).Max();
		var specials = m.Days.Where(d => d.IsSpecial).OrderBy(d => d.Date).ToList();
		Assert.InRange(Max(specials[1]), 66.0, 66.6); // June solstice: 90 - 46.95 + 23.44
		Assert.InRange(Max(specials[3]), 19.0, 19.7); // December solstice: 90 - 46.95 - 23.44
	}

	[Fact]
	public void SouthernHemisphereCurvesCulminateInTheNorth()
	{
		SunPathModel m = Model(-33.05, -71.6, "America/Santiago");
		SunPathCurve june = m.Days.First(d => d.Date.Month == 6 && d.IsSpecial);
		double[] piece = june.Pieces.First();
		int best = 0;
		for (int i = 1; 2 * i + 1 < piece.Length; i++)
		{
			if (piece[2 * i + 1] > piece[2 * best + 1]) best = i;
		}
		double az = piece[2 * best];
		Assert.True(az < 15 || az > 345, "az " + az);
	}

	[Fact]
	public void PolarSitesDrawWholeDaySpiralsOrNothing()
	{
		SunPathModel m = Model(69.65, 18.96, "Europe/Oslo");
		SunPathCurve jun = m.Days.First(d => d.Date.Month == 6 && d.IsSpecial);
		Assert.Single(jun.Pieces); // never sets: one piece covering the 24 hours
		SunPathCurve dec = m.Days.First(d => d.Date.Month == 12 && d.IsSpecial);
		Assert.Empty(dec.Pieces);
		Assert.Empty(m.Marks.Where(x => x.Date == dec.Date));
	}

	[Fact]
	public void SvgIsDeterministicWellFormedAndLocalised()
	{
		SunPathModel m = Model(-33.05, -71.6, "America/Santiago");
		string en = SunPathSvg.Render(m, new SunPathSvg.Options());
		string en2 = SunPathSvg.Render(Model(-33.05, -71.6, "America/Santiago"), new SunPathSvg.Options());
		Assert.Equal(Hash(en), Hash(en2));
		XDocument doc = XDocument.Parse(en);
		Assert.Equal("svg", doc.Root.Name.LocalName);
		Assert.Contains("Sun path diagram for", en);
		Assert.Contains(">N<", en);
		Assert.Contains(">W<", en);
		string fr = SunPathSvg.Render(m, new SunPathSvg.Options { French = true });
		XDocument.Parse(fr);
		Assert.Contains("Diagramme solaire pour", fr);
		Assert.Contains(">O<", fr); // ouest
		Assert.Contains("décembre", fr);
		Assert.Contains("December", en);
		Assert.NotEqual(en, fr);
		Assert.Contains("America/Santiago", en);
	}

	[Fact]
	public void SvgOptionsChangeTheDrawing()
	{
		SunPathModel m = Model(52.09, 5.12, "Europe/Amsterdam");
		string plain = SunPathSvg.Render(m, new SunPathSvg.Options { ShowHourLines = false, ShowMarks = false });
		string full = SunPathSvg.Render(m, new SunPathSvg.Options());
		Assert.True(full.Length > plain.Length);
		string stereo = SunPathSvg.Render(m, new SunPathSvg.Options { Projection = SkyProjection.Stereographic });
		string equi = SunPathSvg.Render(m, new SunPathSvg.Options { Projection = SkyProjection.Equidistant });
		Assert.NotEqual(stereo, equi);
		string rotated = SunPathSvg.Render(m, new SunPathSvg.Options { ModelFrame = new SunFrame(30) });
		Assert.NotEqual(stereo, rotated);
		Assert.Contains("plan view", rotated);
		var scene = new ShadowScene(new[] { TriMesh.Box(-5, 20, 0, 5, 22, 15) });
		HorizonProfile h = HorizonProfile.Compute(scene, new SunFrame(0), new Vec3(0, 0, 0), 5.0, 1.0);
		string withHorizon = SunPathSvg.Render(m, new SunPathSvg.Options { Horizon = h });
		Assert.Contains("<polygon", withHorizon);
		Assert.DoesNotContain("<polygon", plain);
		SunPosition now = Solar.At(m.Observer, new DateTime(2026, 6, 21, 10, 0, 0, DateTimeKind.Utc));
		Assert.Contains("fill=\"#ffcc33\"", SunPathSvg.Render(m, new SunPathSvg.Options { Now = now }));
		Assert.Contains("A &amp; B &lt;c&gt;", SunPathSvg.Render(m, new SunPathSvg.Options { Title = "A & B <c>" }));
	}

	private static string Hash(string s)
	{
		using (var sha = SHA256.Create())
		{
			return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));
		}
	}

	[Fact]
	public void ResultLinesFlatChartLiesInThePlaneAndPointsNorthAlongTheNorthVector()
	{
		SunPathModel m = Model(47.0, 7.4, "Europe/Zurich");
		var frame = new SunFrame(25.0);
		var center = new Vec3(100, 200, 5);
		SunResultGeometry.SunPathLines(m, frame, center, 50.0, false, SkyProjection.Equidistant, true, false, out List<ResultLine> lines, out List<ResultLabel> labels);
		Assert.All(lines, l => { for (int i = 2; i < l.Points.Length; i += 3) Assert.Equal(5.0, l.Points[i], 9); });
		// the horizon is a circle of radius 50 around the centre
		ResultLine horizon = lines.First(l => l.Kind == "horizon");
		for (int i = 0; i + 2 < horizon.Points.Length; i += 3)
		{
			Assert.Equal(50.0, Math.Sqrt(Math.Pow(horizon.Points[i] - 100, 2) + Math.Pow(horizon.Points[i + 1] - 200, 2)), 6);
		}
		ResultLabel n = labels.First(l => l.Text == "N");
		Vec3 north = frame.North;
		Assert.Equal(100 + north.X * 50 * 1.08, n.X, 6);
		Assert.Equal(200 + north.Y * 50 * 1.08, n.Y, 6);
		Assert.Contains(lines, l => l.Kind == "day" && l.Special);
		Assert.Contains(lines, l => l.Kind == "hour");
		Assert.Contains(labels, l => l.Text.EndsWith("h"));
	}

	[Fact]
	public void ResultLinesDomeLiesOnTheSphereAndAboveTheGround()
	{
		SunPathModel m = Model(47.0, 7.4, "Europe/Zurich");
		var frame = new SunFrame(0);
		var center = new Vec3(0, 0, 10);
		SunResultGeometry.SunPathLines(m, frame, center, 80.0, true, SkyProjection.Stereographic, false, true, out List<ResultLine> lines, out List<ResultLabel> labels);
		foreach (ResultLine l in lines.Where(x => x.Kind == "day"))
		{
			for (int i = 0; i + 2 < l.Points.Length; i += 3)
			{
				double r = Math.Sqrt(l.Points[i] * l.Points[i] + l.Points[i + 1] * l.Points[i + 1] + Math.Pow(l.Points[i + 2] - 10, 2));
				Assert.Equal(80.0, r, 6);
				Assert.True(l.Points[i + 2] >= 10 - 1e-9);
			}
		}
		Assert.DoesNotContain(lines, l => l.Kind == "hour");
		Assert.Contains(labels, l => l.Text == "O" || l.Text == "N");
		Assert.Contains(labels, l => l.Text.Contains("juin"));
	}
}
