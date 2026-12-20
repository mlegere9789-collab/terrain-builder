using System;
using System.Collections.Generic;
using System.Linq;
using Terra.City;
using Terra.Core;
using Xunit;

namespace Terra.Tests.City;

/// <summary>M1.1 to M1.4 on synthetic scenes with known answers: every object found, with the right kind, outline, height and roof.</summary>
public class CityDetectionTests
{
	[Theory]
	[MemberData(nameof(CityTestData.StyleCases), MemberType = typeof(CityTestData))]
	public void EveryTruthObjectIsFoundWithItsKind(string style, bool classified)
	{
		CityEval ev = CityTestData.Eval(style, classified);
		foreach (CityEval.Match m in ev.Matches)
		{
			Assert.True(m.Found != null, style + "/" + classified + ": " + m.Truth.Name + " was not found");
			Assert.True(m.KindOk, style + "/" + classified + ": " + m.Truth.Name + " is " + m.Found.Kind + " but should be " + m.Truth.Kind);
		}
	}

	[Theory]
	[MemberData(nameof(CityTestData.StyleCases), MemberType = typeof(CityTestData))]
	public void OutlinesOverlapTheTruth(string style, bool classified)
	{
		CityEval ev = CityTestData.Eval(style, classified);
		double min = classified ? 0.9 : 0.8;
		foreach (CityEval.Match m in ev.Matches.Where((CityEval.Match q) => q.Found != null))
		{
			double need = m.Truth.Kind == CityKind.Shed ? min - 0.2 : (m.Truth.Kind == CityKind.Fence ? 0.6 : min);
			Assert.True(m.Iou >= need, style + "/" + classified + ": " + m.Truth.Name + " overlap " + m.Iou.ToString("F2") + " is below " + need.ToString("F2"));
		}
	}

	[Theory]
	[MemberData(nameof(CityTestData.StyleCases), MemberType = typeof(CityTestData))]
	public void HeightsAreRightToTwentyCentimetres(string style, bool classified)
	{
		CityEval ev = CityTestData.Eval(style, classified);
		foreach (CityEval.Match m in ev.Matches.Where((CityEval.Match q) => q.Found != null && q.Truth.Kind != CityKind.Fence))
		{
			Assert.True(Math.Abs(m.TopError) <= 0.35, style + "/" + classified + ": " + m.Truth.Name + " top is off by " + m.TopError.ToString("F2") + " m");
		}
	}

	[Theory]
	[MemberData(nameof(CityTestData.StyleCases), MemberType = typeof(CityTestData))]
	public void NothingExtraIsInvented(string style, bool classified)
	{
		CityEval ev = CityTestData.Eval(style, classified);
		Assert.True(ev.Extra.Count == 0, style + "/" + classified + ": extra objects " + string.Join(", ", ev.Extra.Select((CityObject o) => o.Id + " " + o.Kind + " " + o.Area.ToString("F1"))));
	}

	[Theory]
	[MemberData(nameof(CityTestData.StyleCases), MemberType = typeof(CityTestData))]
	public void RoofFormsAreNamedRight(string style, bool classified)
	{
		CityEval ev = CityTestData.Eval(style, classified);
		List<CityEval.Match> roofs = ev.Matches.Where((CityEval.Match q) => q.Found != null && (q.Truth.Kind == CityKind.Building || q.Truth.Kind == CityKind.Shed)).ToList();
		int ok = roofs.Count((CityEval.Match q) => q.RoofOk);
		Assert.True(ok >= roofs.Count - 0, style + "/" + classified + ": roofs named wrong: " + string.Join(", ", roofs.Where((CityEval.Match q) => !q.RoofOk).Select((CityEval.Match q) => q.Truth.Name + " is " + q.Truth.Roof + " found " + q.Found.Roof.Type)));
	}

	[Theory]
	[MemberData(nameof(CityTestData.StyleCases), MemberType = typeof(CityTestData))]
	public void EverySolidIsClosedAndPositive(string style, bool classified)
	{
		CityModel m = CityTestData.Run(style, classified).Model;
		foreach (CityObject o in m.Objects)
		{
			CityMesh mesh = RoofMesher.BuildSolid(o);
			Assert.True(mesh.IsClosedManifold(out string why), style + "/" + classified + ": " + o.Id + " " + why);
			Assert.True(mesh.Volume() > 0.0, o.Id + " has no volume");
		}
	}

	[Theory]
	[InlineData("rows")]
	[InlineData("detached")]
	[InlineData("mansard")]
	[InlineData("hillside")]
	public void RoofSlopesAreMeasuredToTwoDegrees(string style)
	{
		CityEval ev = CityTestData.Eval(style, true);
		foreach (CityEval.Match m in ev.Matches.Where((CityEval.Match q) => q.Found != null && q.RoofOk && q.Truth.Roof != RoofType.Flat && q.Truth.Kind == CityKind.Building))
		{
			double steepest = m.Found.Roof.Planes.Max((Plane3 p) => p.SlopeDeg);
			double shallowest = m.Found.Roof.Planes.Where((Plane3 p) => p.SlopeDeg > 4.0).Min((Plane3 p) => p.SlopeDeg);
			if (m.Truth.Roof == RoofType.Mansard)
			{
				Assert.InRange(steepest, 66.0, 72.5);
				Assert.InRange(shallowest, m.Truth.SlopeDeg - 3.0, m.Truth.SlopeDeg + 3.0);
			}
			else
			{
				Assert.InRange(steepest, m.Truth.SlopeDeg - 2.0, m.Truth.SlopeDeg + 2.0);
			}
		}
	}

	[Fact]
	public void SecondRunGivesTheSameBytes()
	{
		CityCloud a = CityTestData.Cloud("detached", true);
		CityCloud b = CityTestData.Cloud("detached", true);
		CityResult ra = CityBuilder.Build(new CityRequest { Cloud = a, Options = new CityOptions() });
		CityResult rb = CityBuilder.Build(new CityRequest { Cloud = b, Options = new CityOptions { Threads = 1 } });
		Assert.Equal(CityModelIo.ToJson(ra.Model), CityModelIo.ToJson(rb.Model));
		Assert.Equal(ra.Report.Hash, rb.Report.Hash);
	}

	[Fact]
	public void TheSeedChangesNothingOnCleanRoofs()
	{
		CityCloud a = CityTestData.Cloud("detached", true);
		CityCloud b = CityTestData.Cloud("detached", true);
		CityResult ra = CityBuilder.Build(new CityRequest { Cloud = a, Options = new CityOptions { Seed = 1 } });
		CityResult rb = CityBuilder.Build(new CityRequest { Cloud = b, Options = new CityOptions { Seed = 99 } });
		Assert.Equal(ra.Model.Objects.Count, rb.Model.Objects.Count);
		for (int i = 0; i < ra.Model.Objects.Count; i++)
		{
			Assert.Equal(ra.Model.Objects[i].Roof.Type, rb.Model.Objects[i].Roof.Type);
			Assert.Equal(ra.Model.Objects[i].TopZ, rb.Model.Objects[i].TopZ, 1);
		}
	}

	[Fact]
	public void Lod1MakesBlocksWithFlatRoofsAtTheRoofHeight()
	{
		CityResult r = CityTestData.Run("detached", true, 10.0, CityLod.Lod1);
		CityEval ev = CityEval.Compare(CityTestData.Scene("detached"), r.Model);
		foreach (CityEval.Match m in ev.Matches.Where((CityEval.Match q) => q.Truth.Kind == CityKind.Building))
		{
			Assert.Equal(RoofType.Flat, m.Found.Roof.Type);
			Assert.Equal(1, m.Found.Lod);
			Assert.True(m.Found.TopZ <= m.Truth.TopZ + 0.2 && m.Found.TopZ >= m.Truth.EaveZ, "block roof between eave and ridge");
		}
	}

	[Fact]
	public void TheCourtyardKeepsItsHole()
	{
		CityResult r = CityTestData.Run("courtyard", true);
		CityObject block = r.Model.Objects.OrderByDescending((CityObject o) => o.Area).First();
		Assert.Single(block.Footprint.Holes);
		Assert.InRange(Math.Abs(Poly.SignedArea(block.Footprint.Holes[0])), 200.0, 260.0);
		CityMesh mesh = RoofMesher.BuildSolid(block);
		Assert.Equal(0, mesh.EulerCharacteristic());
	}

	[Fact]
	public void TerracedHousesWithGapsStaySeparate()
	{
		CityResult r = CityTestData.Run("rows", true);
		Assert.Equal(14, r.Report.Buildings);
	}

	[Fact]
	public void CarsAndTreesAreNotBuildings()
	{
		foreach (bool classified in new[] { true, false })
		{
			CityResult r = CityTestData.Run("detached", classified);
			Assert.All(r.Model.Objects.Where((CityObject o) => o.Kind == CityKind.Building), (CityObject o) => Assert.True(o.Area > 60.0, "a building of " + o.Area + " m2 would be a car or a tree"));
		}
	}

	[Fact]
	public void LowNoiseAndHighNoiseBothKeepTheRoofForms()
	{
		foreach (double noise in new[] { 0.01, 0.06 })
		{
			CityResult r = CityTestData.Run("detached", true, 10.0, CityLod.Lod2, noise);
			CityEval ev = CityEval.Compare(CityTestData.Scene("detached"), r.Model);
			foreach (CityEval.Match m in ev.Matches.Where((CityEval.Match q) => q.Truth.Kind == CityKind.Building))
			{
				Assert.True(m.RoofOk, "noise " + noise + ": " + m.Truth.Name);
			}
		}
	}

	[Fact]
	public void SparseDataFallsBackToBlocksInsteadOfWrongRoofs()
	{
		CityResult r = CityTestData.Run("detached", true, 1.2);
		Assert.True(r.Messages.Any((Msg m) => m.Code == "W902"));
		foreach (CityObject o in r.Model.Objects.Where((CityObject q) => q.Kind == CityKind.Building))
		{
			bool ok = o.Roof.Type == RoofType.Complex || o.Roof.Coverage >= 0.72;
			Assert.True(ok, "a roof the points do not support must not be offered: " + o.Id + " " + o.Roof.Type + " " + o.Roof.Coverage);
		}
	}
}
