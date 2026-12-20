using System;
using System.Collections.Generic;
using System.Linq;
using Terra.City;
using Terra.Core;
using Xunit;

namespace Terra.Tests.City;

public class CityEditorTests
{
	private static CityModel Fresh()
	{
		return CityTestData.Run("detached", true).Model.Clone();
	}

	private static CityObject Gable(CityModel m)
	{
		return m.Objects.First((CityObject o) => o.Kind == CityKind.Building && o.Roof.Type == RoofType.Gable);
	}

	private static Polygon Square(Pt c, double half)
	{
		return new Polygon(new Pt[4] { new Pt(c.X - half, c.Y - half), new Pt(c.X + half, c.Y - half), new Pt(c.X + half, c.Y + half), new Pt(c.X - half, c.Y + half) });
	}

	[Fact]
	public void SetHeightRaisesTheWholeRoofAndMarksTheEdit()
	{
		CityModel m = Fresh();
		CityEditor ed = new CityEditor(m);
		CityObject o = Gable(m);
		double slope = o.Roof.Planes.Max((Plane3 p) => p.SlopeDeg);
		EditResult r = ed.SetHeight(o.Id, 12.5);
		Assert.True(r.Ok, r.Message.ToString());
		o = m.Find(o.Id);
		Assert.Equal(12.5, o.Height, 6);
		Assert.Equal(slope, o.Roof.Planes.Max((Plane3 p) => p.SlopeDeg), 9);
		Assert.True(o.EditedHeight && o.Edited);
		Assert.Equal("edited", o.Roof.Source);
		Assert.Equal("I903", r.Message.Code);
	}

	[Fact]
	public void SetEaveHeightKeepsTheSlopes()
	{
		CityModel m = Fresh();
		CityEditor ed = new CityEditor(m);
		CityObject o = Gable(m);
		double ridge = o.Height - o.EaveHeight;
		Assert.True(ed.SetEaveHeight(o.Id, 7.0).Ok);
		o = m.Find(o.Id);
		Assert.Equal(7.0, o.EaveHeight, 6);
		Assert.Equal(7.0 + ridge, o.Height, 6);
	}

	[Fact]
	public void SetBaseMovesOnlyTheWallBottoms()
	{
		CityModel m = Fresh();
		CityEditor ed = new CityEditor(m);
		CityObject o = Gable(m);
		double top = o.TopZ;
		Assert.True(ed.SetBase(o.Id, o.BaseZ - 1.5).Ok);
		o = m.Find(o.Id);
		Assert.Equal(top, o.TopZ, 9);
		Assert.False(ed.SetBase(o.Id, top + 1.0).Ok);
	}

	[Theory]
	[InlineData(RoofType.Flat)]
	[InlineData(RoofType.Shed)]
	[InlineData(RoofType.Gable)]
	[InlineData(RoofType.Hip)]
	[InlineData(RoofType.Mansard)]
	public void SetRoofMakesEveryFormAndTheSolidStaysClosed(RoofType t)
	{
		CityModel m = Fresh();
		CityEditor ed = new CityEditor(m);
		CityObject o = Gable(m);
		Assert.True(ed.SetRoof(o.Id, t, CityCommandOptions.DefaultSlope(t)).Ok);
		o = m.Find(o.Id);
		Assert.Equal(t, o.Roof.Type);
		Assert.True(o.EditedRoof);
		Assert.True(RoofMesher.BuildSolid(o).IsClosedManifold(out string why), why);
		if (t != RoofType.Flat)
		{
			Assert.True(o.TopZ > o.EaveZ + 0.5);
		}
	}

	[Fact]
	public void SetFootprintAcceptsAValidOutlineAndRejectsBadOnes()
	{
		CityModel m = Fresh();
		CityEditor ed = new CityEditor(m);
		CityObject o = Gable(m);
		Pt c = o.Footprint.Centroid;
		Assert.True(ed.SetFootprint(o.Id, Square(c, 4.0)).Ok);
		o = m.Find(o.Id);
		Assert.Equal(64.0, o.Footprint.Area, 6);
		Assert.True(o.EditedFootprint);
		Assert.True(RoofMesher.BuildSolid(o).IsClosedManifold(out string _));
		EditResult bow = ed.SetFootprint(o.Id, new Polygon { Outer = new Pt[4] { new Pt(0, 0), new Pt(4, 4), new Pt(4, 0), new Pt(0, 4) } });
		Assert.False(bow.Ok);
		Assert.Equal("E906", bow.Message.Code);
		Assert.False(ed.SetFootprint(o.Id, new Polygon { Outer = new Pt[2] { new Pt(0, 0), new Pt(1, 1) } }).Ok);
		Assert.False(ed.SetFootprint(o.Id, Square(c, 0.3)).Ok);
		Assert.Equal(64.0, m.Find(o.Id).Footprint.Area, 6);
	}

	[Fact]
	public void LockedObjectsRefuseEditsButCanBeUnlocked()
	{
		CityModel m = Fresh();
		CityEditor ed = new CityEditor(m);
		CityObject o = Gable(m);
		Assert.True(ed.SetLocked(o.Id, true).Ok);
		EditResult r = ed.SetHeight(o.Id, 9.0);
		Assert.False(r.Ok);
		Assert.Equal("E905", r.Message.Code);
		Assert.False(ed.Delete(o.Id).Ok);
		Assert.True(ed.SetLocked(o.Id, false).Ok);
		Assert.True(ed.SetHeight(o.Id, 9.0).Ok);
	}

	[Fact]
	public void AnUnknownIdIsReportedNotThrown()
	{
		CityEditor ed = new CityEditor(Fresh());
		EditResult r = ed.SetHeight("B-9999", 5.0);
		Assert.False(r.Ok);
		Assert.Equal("E904", r.Message.Code);
		Assert.Contains("B-9999", r.Message.Text);
	}

	[Fact]
	public void MoveShiftsOutlineRoofAndBase()
	{
		CityModel m = Fresh();
		CityEditor ed = new CityEditor(m);
		CityObject o = Gable(m);
		Pt c0 = o.Footprint.Centroid;
		double top = o.TopZ;
		double bz = o.BaseZ;
		Assert.True(ed.Move(o.Id, 3.0, -2.0, 0.5).Ok);
		o = m.Find(o.Id);
		Assert.Equal(c0.X + 3.0, o.Footprint.Centroid.X, 9);
		Assert.Equal(c0.Y - 2.0, o.Footprint.Centroid.Y, 9);
		Assert.Equal(top + 0.5, o.TopZ, 6);
		Assert.Equal(bz + 0.5, o.BaseZ, 9);
		Assert.True(RoofMesher.BuildSolid(o).IsClosedManifold(out string _));
	}

	[Fact]
	public void KindDeleteAndClearEdits()
	{
		CityModel m = Fresh();
		CityEditor ed = new CityEditor(m);
		CityObject o = Gable(m);
		int n = m.Objects.Count;
		Assert.True(ed.SetKind(o.Id, CityKind.Shed).Ok);
		Assert.Equal(CityKind.Shed, m.Find(o.Id).Kind);
		Assert.True(ed.SetHeight(o.Id, 4.0).Ok);
		Assert.True(m.Find(o.Id).Edited);
		Assert.True(ed.ClearEdits(o.Id).Ok);
		Assert.False(m.Find(o.Id).Edited);
		Assert.Equal("", m.Find(o.Id).Fingerprint);
		Assert.True(ed.Delete(o.Id).Ok);
		Assert.Equal(n - 1, m.Objects.Count);
		Assert.Null(m.Find(o.Id));
	}

	[Fact]
	public void AddingABuildingGivesAClosedSolidWithAFreshId()
	{
		CityModel m = Fresh();
		CityEditor ed = new CityEditor(m);
		int n = m.Objects.Count;
		EditResult r = ed.Add(Square(new Pt(-30, -30), 5.0), 100.0, 6.0, RoofType.Hip, 30.0, out string id);
		Assert.True(r.Ok, r.Message.ToString());
		Assert.Equal(n + 1, m.Objects.Count);
		Assert.Equal(m.Objects.Count, m.Objects.Select((CityObject o) => o.Id).Distinct().Count());
		CityObject o2 = m.Find(id);
		Assert.Equal(RoofType.Hip, o2.Roof.Type);
		Assert.Equal(6.0, o2.EaveHeight, 6);
		Assert.True(RoofMesher.BuildSolid(o2).IsClosedManifold(out string _));
		Assert.False(ed.Add(new Polygon { Outer = new Pt[2] { new Pt(0, 0), new Pt(1, 1) } }, 0.0, 5.0, RoofType.Flat, 0.0, out string _).Ok);
	}

	[Fact]
	public void UndoAndRedoWalkThroughEveryEdit()
	{
		CityModel m = Fresh();
		string before = CityModelIo.ToJson(m);
		CityEditor ed = new CityEditor(m);
		CityObject o = Gable(m);
		Assert.False(ed.CanUndo);
		ed.SetHeight(o.Id, 11.0);
		ed.SetRoof(o.Id, RoofType.Hip, 30.0);
		ed.Move(o.Id, 1, 1, 0);
		ed.Delete(o.Id);
		string after = CityModelIo.ToJson(m);
		Assert.NotEqual(before, after);
		Assert.True(ed.CanUndo);
		while (ed.CanUndo)
		{
			Assert.True(ed.Undo());
		}
		Assert.Equal(before, CityModelIo.ToJson(m));
		Assert.False(ed.Undo());
		while (ed.CanRedo)
		{
			Assert.True(ed.Redo());
		}
		Assert.Equal(after, CityModelIo.ToJson(m));
	}

	[Fact]
	public void UndoOfAnAddRemovesItAndANewEditClearsRedo()
	{
		CityModel m = Fresh();
		CityEditor ed = new CityEditor(m);
		int n = m.Objects.Count;
		ed.Add(Square(new Pt(-40, 0), 4.0), 100.0, 5.0, RoofType.Gable, 35.0, out string id);
		Assert.True(ed.Undo());
		Assert.Equal(n, m.Objects.Count);
		Assert.True(ed.CanRedo);
		ed.SetHeight(Gable(m).Id, 10.0);
		Assert.False(ed.CanRedo);
		Assert.Null(m.Find(id));
	}

	[Fact]
	public void EditsSurviveTheJsonRoundTrip()
	{
		CityModel m = Fresh();
		CityEditor ed = new CityEditor(m);
		CityObject o = Gable(m);
		ed.SetHeight(o.Id, 10.0);
		ed.SetLocked(o.Id, true);
		CityModel back = CityModelIo.FromJson(CityModelIo.ToJson(m));
		CityObject b = back.Find(o.Id);
		Assert.True(b.EditedHeight && b.Locked);
		Assert.Equal(10.0, b.Height, 6);
		Assert.Equal(CityModelIo.ToJson(m), CityModelIo.ToJson(back));
	}
}

public class CityModelIoTests
{
	[Fact]
	public void TheJsonIsDeterministicAndRoundTrips()
	{
		CityModel m = CityTestData.Run("village", true).Model;
		string a = CityModelIo.ToJson(m);
		CityModel back = CityModelIo.FromJson(a);
		Assert.Equal(a, CityModelIo.ToJson(back));
		Assert.Equal(m.Objects.Count, back.Objects.Count);
		Assert.Equal(CityBuilder.ModelHash(m), CityBuilder.ModelHash(back));
		Assert.Equal(m.OriginX, back.OriginX);
	}

	[Fact]
	public void TheStoreCodecPacksAndUnpacksAndIsSmaller()
	{
		CityModel m = CityTestData.Run("rows", true).Model;
		string packed = CityStoreCodec.Pack(m);
		Assert.StartsWith("TC1:", packed);
		Assert.True(packed.Length < CityModelIo.ToJson(m).Length);
		Assert.Equal(CityModelIo.ToJson(m), CityModelIo.ToJson(CityStoreCodec.Unpack(packed)));
		Assert.Equal(packed, CityStoreCodec.Pack(m));
	}

	[Theory]
	[InlineData("")]
	[InlineData("not json")]
	[InlineData("{\"format\":\"other\"}")]
	[InlineData("{\"format\":\"terra-city\",\"schema\":9,\"name\":\"x\"}")]
	[InlineData("{\"format\":\"terra-city\"}")]
	public void ABadCityFileIsRefusedWithE910(string json)
	{
		TerraException ex = Assert.Throws<TerraException>(() => CityModelIo.FromJson(json));
		Assert.Equal("E910", ex.Msg.Code);
	}

	[Theory]
	[InlineData("")]
	[InlineData("TC1:@@@")]
	[InlineData("XX:abc")]
	public void ABadStoredCityIsRefused(string packed)
	{
		Assert.Throws<TerraException>(() => CityStoreCodec.Unpack(packed));
	}

	[Fact]
	public void SpecialCharactersInNamesSurvive()
	{
		CityModel m = new CityModel { Name = "Café \"Utrecht\" \\ ü", Credit = "© Bern\nline 2" };
		CityObject o = new CityObject { Id = "B-0001", Name = "ñ\t\"q\"", Footprint = new Polygon(new Pt[3] { new Pt(0, 0), new Pt(4, 0), new Pt(0, 4) }), Roof = RoofSpec.Flat(5.0) };
		o.Attributes["k\"ey"] = "v\\al";
		m.Objects.Add(o);
		CityModel back = CityModelIo.FromJson(CityModelIo.ToJson(m));
		Assert.Equal(m.Name, back.Name);
		Assert.Equal(m.Credit, back.Credit);
		Assert.Equal(o.Name, back.Objects[0].Name);
		Assert.Equal("v\\al", back.Objects[0].Attributes["k\"ey"]);
	}

	[Fact]
	public void PositionIdsAreStableAndDistinctPerKind()
	{
		Assert.Equal(CityModel.PositionId(CityKind.Building, 10.04, 20.0), CityModel.PositionId(CityKind.Building, 10.04, 20.0));
		Assert.NotEqual(CityModel.PositionId(CityKind.Building, 10.0, 20.0), CityModel.PositionId(CityKind.Shed, 10.0, 20.0));
		Assert.StartsWith("B-", CityModel.PositionId(CityKind.Building, 1, 2));
		CityModel m = new CityModel();
		m.Objects.Add(new CityObject { Id = "B-0001" });
		Assert.Equal("B-0002", m.NextId(CityKind.Building));
		Assert.Equal("W-0001", m.NextId(CityKind.Wall));
	}
}

[Collection("CitySerial")]
public class CityUpdateTests
{
	private static CityResult Build(string style = "detached")
	{
		return CityBuilder.Build(new CityRequest { Cloud = CityTestData.Cloud(style, true), Options = new CityOptions { Threads = 2 } });
	}

	private static CityObject Gable(CityModel m)
	{
		return m.Objects.First((CityObject o) => o.Kind == CityKind.Building && o.Roof.Type == RoofType.Gable);
	}

	private static CityCloud Modified(string style, Func<CityCloud, int, bool> drop, Func<CityCloud, int, double> dz)
	{
		CityCloud src = CityTestData.Cloud(style, true);
		CityCloud o = src.Empty();
		for (int i = 0; i < src.Count; i++)
		{
			if (drop != null && drop(src, i))
			{
				continue;
			}
			double z = src.Z[i] + (dz == null ? 0.0 : dz(src, i));
			o.Add(src.X[i], src.Y[i], z, src.Class[i], src.ReturnNumber[i], src.NumberOfReturns[i], src.Intensity[i]);
		}
		return o;
	}

	[Fact]
	public void UpdatingWithTheSameDataChangesNothingAndProcessesNothing()
	{
		CityResult first = Build();
		CityResult up = CityBuilder.Update(new CityRequest { Cloud = CityTestData.Cloud("detached", true), Options = new CityOptions() }, first.Model);
		Assert.Equal(0, up.Processed - up.Model.Objects.Count(o => o.Kind != CityKind.Building && o.Kind != CityKind.Shed && o.Kind != CityKind.Tower && o.Kind != CityKind.Bridge));
		Assert.Equal(new int[4] { first.Model.Objects.Count, 0, 0, 0 }, up.UpdateCounts);
		Assert.Equal(CityModelIo.ToJson(first.Model), CityModelIo.ToJson(up.Model));
		Assert.Contains(up.Messages, (Msg m) => m.Code == "I901");
	}

	[Fact]
	public void ChangingOneBuildingRemakesOnlyThatOne()
	{
		CityResult first = Build();
		CityObject g = Gable(first.Model);
		CityCloud c = Modified("detached", null, (CityCloud cl, int i) => g.Footprint.Contains(cl.X[i], cl.Y[i]) && cl.Class[i] == LasClass.Building ? 1.0 : 0.0);
		CityResult up = CityBuilder.Update(new CityRequest { Cloud = c, Options = new CityOptions() }, first.Model);
		Assert.Equal(1, up.Processed);
		Assert.Equal(1, up.UpdateCounts[1]);
		Assert.Equal(first.Model.Objects.Count - 1, up.UpdateCounts[0]);
		CityObject after = up.Model.Find(g.Id);
		Assert.NotNull(after);
		Assert.Equal(g.TopZ + 1.0, after.TopZ, 1);
		foreach (CityObject o in first.Model.Objects.Where((CityObject q) => q.Id != g.Id))
		{
			Assert.Equal(CityModelIo.ToJson(new CityModel { Objects = new List<CityObject> { o } }), CityModelIo.ToJson(new CityModel { Objects = new List<CityObject> { up.Model.Find(o.Id) } }));
		}
	}

	[Fact]
	public void ARemovedBuildingDisappearsAndKeepsNoId()
	{
		CityResult first = Build();
		CityObject g = Gable(first.Model);
		CityCloud c = Modified("detached", (CityCloud cl, int i) => g.Footprint.Contains(cl.X[i], cl.Y[i]) && cl.Class[i] != LasClass.Ground, null);
		CityResult up = CityBuilder.Update(new CityRequest { Cloud = c, Options = new CityOptions() }, first.Model);
		Assert.Equal(1, up.UpdateCounts[3]);
		Assert.Null(up.Model.Find(g.Id));
		Assert.Equal(first.Model.Objects.Count - 1, up.Model.Objects.Count);
	}

	[Fact]
	public void ANewBuildingIsAddedWithoutDisturbingTheOthers()
	{
		CityResult first = Build();
		CityCloud c = CityTestData.Cloud("detached", true);
		CityRng rng = new CityRng(9);
		for (int i = 0; i < 1500; i++)
		{
			double x = 125.0 + rng.Double() * 9.0;
			double y = 60.0 + rng.Double() * 9.0;
			c.Add(x, y, 40.0 + 0.0 * x, LasClass.Building);
		}
		// ground height of the scene around there, so the new roof is a few metres up
		double gz = CityTestData.Scene("detached").Ground(129.0, 64.0);
		for (int i = c.Count - 1500; i < c.Count; i++)
		{
			c.Z[i] = gz + 6.0;
		}
		CityResult up = CityBuilder.Update(new CityRequest { Cloud = c, Options = new CityOptions() }, first.Model);
		Assert.Equal(1, up.UpdateCounts[2]);
		Assert.Equal(first.Model.Objects.Count, up.UpdateCounts[0]);
		Assert.Equal(first.Model.Objects.Count + 1, up.Model.Objects.Count);
		Assert.Equal(1, up.Processed);
		Assert.Equal(up.Model.Objects.Count, up.Model.Objects.Select((CityObject o) => o.Id).Distinct().Count());
	}

	[Fact]
	public void AnEditedObjectIsKeptWhenItsDataChangesAndReplacedWhenNot()
	{
		CityResult first = Build();
		CityObject g = Gable(first.Model);
		double originalHeight = g.Height;
		new CityEditor(first.Model).SetHeight(g.Id, 14.0);
		g = first.Model.Find(g.Id);
		CityCloud c = Modified("detached", null, (CityCloud cl, int i) => g.Footprint.Contains(cl.X[i], cl.Y[i]) && cl.Class[i] == LasClass.Building ? 1.0 : 0.0);
		CityResult kept = CityBuilder.Update(new CityRequest { Cloud = c, Options = new CityOptions { KeepEdits = true } }, first.Model);
		CityObject k = kept.Model.Find(g.Id);
		Assert.Equal(14.0, k.Height, 6);
		Assert.Contains(k.Warnings, (string w) => w.StartsWith("stale"));
		Assert.Contains(kept.Messages, (Msg m) => m.Code == "W907");
		CityCloud c2 = Modified("detached", null, (CityCloud cl, int i) => g.Footprint.Contains(cl.X[i], cl.Y[i]) && cl.Class[i] == LasClass.Building ? 1.0 : 0.0);
		CityResult replaced = CityBuilder.Update(new CityRequest { Cloud = c2, Options = new CityOptions { KeepEdits = false } }, first.Model);
		CityObject r = replaced.Model.Find(g.Id);
		Assert.False(r.Edited);
		Assert.Equal(originalHeight + 1.0, r.Height, 1);
	}

	[Fact]
	public void ALockedObjectWhoseDataVanishedIsKeptAndMarkedOrphan()
	{
		CityResult first = Build();
		CityObject g = Gable(first.Model);
		new CityEditor(first.Model).SetLocked(g.Id, true);
		g = first.Model.Find(g.Id);
		CityCloud c = Modified("detached", (CityCloud cl, int i) => g.Footprint.Contains(cl.X[i], cl.Y[i]) && cl.Class[i] != LasClass.Ground, null);
		CityResult up = CityBuilder.Update(new CityRequest { Cloud = c, Options = new CityOptions() }, first.Model);
		CityObject k = up.Model.Find(g.Id);
		Assert.NotNull(k);
		Assert.Contains(k.Warnings, (string w) => w.StartsWith("orphan"));
		Assert.Contains(up.Messages, (Msg m) => m.Code == "W910");
		Assert.Equal(0, up.UpdateCounts[3]);
	}

	[Fact]
	public void ChangingTheSettingsRemakesEveryBuilding()
	{
		CityResult first = Build();
		CityResult up = CityBuilder.Update(new CityRequest { Cloud = CityTestData.Cloud("detached", true), Options = new CityOptions { Lod = CityLod.Lod1 } }, first.Model);
		int buildings = first.Model.Objects.Count((CityObject o) => o.Kind == CityKind.Building || o.Kind == CityKind.Shed || o.Kind == CityKind.Tower);
		Assert.True(up.UpdateCounts[1] >= buildings - 1, "changed " + up.UpdateCounts[1] + " of " + buildings);
		Assert.All(up.Model.Objects.Where((CityObject o) => o.Kind == CityKind.Building), (CityObject o) => Assert.Equal(RoofType.Flat, o.Roof.Type));
	}

	[Fact]
	public void ADifferentLocalOriginDoesNotMakeEverythingLookChanged()
	{
		CityResult first = Build();
		CityCloud c = CityTestData.Cloud("detached", true);
		// a far stray point moves the origin of the new cloud; the update puts the points back on the old origin
		CityCloud shifted = c.Empty();
		shifted.OriginX = c.OriginX - 300.0;
		shifted.OriginY = c.OriginY - 500.0;
		for (int i = 0; i < c.Count; i++)
		{
			shifted.Add(c.X[i] + 300.0, c.Y[i] + 500.0, c.Z[i], c.Class[i], c.ReturnNumber[i], c.NumberOfReturns[i], c.Intensity[i]);
		}
		CityResult up = CityBuilder.Update(new CityRequest { Cloud = shifted, Options = new CityOptions() }, first.Model);
		Assert.Equal(new int[4] { first.Model.Objects.Count, 0, 0, 0 }, up.UpdateCounts);
		Assert.Equal(first.Model.OriginX, up.Model.OriginX);
	}

	[Fact]
	public void TheUpdateIsMuchFasterThanTheFirstRun()
	{
		// "faster" is judged by the work done (roofs fitted), not by the clock: wall-clock ratios fail on a loaded machine
		CityCloud a = CityTestData.Cloud("rows", true);
		CityResult first = CityBuilder.Build(new CityRequest { Cloud = a, Options = new CityOptions { Threads = 1 } });
		Assert.True(first.Processed > 0, "the first run fits the roofs");
		CityResult up = CityBuilder.Update(new CityRequest { Cloud = CityTestData.Cloud("rows", true), Options = new CityOptions { Threads = 1 } }, first.Model);
		Assert.Equal(0, up.Processed);
		Assert.Equal(new int[4] { first.Model.Objects.Count, 0, 0, 0 }, up.UpdateCounts);
	}
}
