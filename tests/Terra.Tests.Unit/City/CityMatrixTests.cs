using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.City;
using Terra.Core;
using Xunit;

namespace Terra.Tests.City;

/// <summary>
/// The test matrix: 21 places in 13 countries, each a labelled synthetic fixture with its own CRS, units (metres, feet, US survey feet),
/// classification state and roof style. Nothing in the module knows the place; the matrix only proves that nothing depends on it.
/// </summary>
public class CityMatrixTests
{
	internal sealed class PlaceRun
	{
		public PlaceFixture Place;
		public SynthScene Scene;
		public CityResult Result;
		public CityModel SceneFrame;
		public List<Msg> Preflight = new List<Msg>();
		public CityEval Eval;
	}

	private static readonly ConcurrentDictionary<string, Lazy<PlaceRun>> Runs = new ConcurrentDictionary<string, Lazy<PlaceRun>>();

	internal static PlaceRun Get(string id)
	{
		return Runs.GetOrAdd(id, (string _) => new Lazy<PlaceRun>(() => Make(id))).Value;
	}

	private static PlaceRun Make(string id)
	{
		PlaceFixture p = CityFixtures.Places.First((PlaceFixture q) => q.Id == id);
		PlaceRun run = new PlaceRun { Place = p };
		CityCloud local = CityFixtures.PlaceCloud(p, out SynthScene scene);
		run.Scene = scene;
		Terra.Core.PointSet ps = CityFixtures.ToFilePoints(local, p);
		CityCloud c = CityPreflight.ToCloud(ps, p.Crs, "", run.Preflight);
		run.Result = CityBuilder.Build(new CityRequest { Cloud = c, Options = new CityOptions(), Name = p.Name });
		// bring the result back to the scene's own frame for the comparison with the truth
		CityModel m = run.Result.Model.Clone();
		double dx = m.OriginX - p.OriginE * p.UnitToMetre;
		double dy = m.OriginY - p.OriginN * p.UnitToMetre;
		double dz = m.OriginZ;
		foreach (CityObject o in m.Objects)
		{
			o.Footprint = o.Footprint.Translated(dx, dy);
			o.Line = o.Line.Select((Pt q) => new Pt(q.X + dx, q.Y + dy)).ToArray();
			o.Roof.Move(dx, dy);
			o.Roof.Raise(dz);
			o.BaseZ += dz;
		}
		run.SceneFrame = m;
		run.Eval = CityEval.Compare(scene, m);
		return run;
	}

	public static IEnumerable<object[]> PlaceIds()
	{
		foreach (PlaceFixture p in CityFixtures.Places)
		{
			yield return new object[] { p.Id };
		}
	}

	[Fact]
	public void TheMatrixHasTwentyOnePlacesInThirteenCountries()
	{
		Assert.Equal(21, CityFixtures.Places.Count);
		Assert.Equal(13, CityFixtures.Places.Select((PlaceFixture p) => p.Country).Distinct().Count());
		Assert.Equal(21, CityFixtures.Places.Select((PlaceFixture p) => p.Id).Distinct().Count());
	}

	[Fact]
	public void TheMatrixCoversMetresFeetAndUsSurveyFeet()
	{
		HashSet<double> units = new HashSet<double>(CityFixtures.Places.Select((PlaceFixture p) => p.UnitToMetre));
		Assert.Contains(1.0, units);
		Assert.Contains(0.3048, units);
		Assert.Contains(0.30480060960121924, units);
		Assert.Contains(true, CityFixtures.Places.Select((PlaceFixture p) => p.Classified));
		Assert.Contains(false, CityFixtures.Places.Select((PlaceFixture p) => p.Classified));
	}

	[Theory]
	[MemberData(nameof(PlaceIds))]
	public void EveryObjectOfThePlaceIsFound(string id)
	{
		PlaceRun r = Get(id);
		foreach (CityEval.Match m in r.Eval.Matches)
		{
			Assert.True(m.Found != null, id + ": " + m.Truth.Name + " was not found");
			Assert.True(m.KindOk, id + ": " + m.Truth.Name + " is " + m.Found.Kind + ", expected " + m.Truth.Kind);
		}
		Assert.Empty(r.Eval.Extra);
	}

	[Theory]
	[MemberData(nameof(PlaceIds))]
	public void OutlinesAndHeightsMatchTheTruth(string id)
	{
		PlaceRun r = Get(id);
		double need = r.Place.Classified ? 0.9 : 0.8;
		foreach (CityEval.Match m in r.Eval.Matches.Where((CityEval.Match q) => q.Found != null))
		{
			double iou = m.Truth.Kind == CityKind.Shed ? need - 0.25 : (m.Truth.Kind == CityKind.Fence ? 0.5 : (m.Truth.Kind == CityKind.Tower ? 0.7 : need));
			Assert.True(m.Iou >= iou, id + ": " + m.Truth.Name + " outline " + m.Iou.ToString("F2", CultureInfo.InvariantCulture));
			if (m.Truth.Kind != CityKind.Fence)
			{
				Assert.True(Math.Abs(m.TopError) <= 0.4, id + ": " + m.Truth.Name + " top " + m.TopError.ToString("F2", CultureInfo.InvariantCulture));
			}
		}
	}

	[Theory]
	[MemberData(nameof(PlaceIds))]
	public void RoofsAreRightWhereTheDataAllowsIt(string id)
	{
		PlaceRun r = Get(id);
		List<CityEval.Match> roofs = r.Eval.Matches.Where((CityEval.Match q) => q.Found != null && (q.Truth.Kind == CityKind.Building || q.Truth.Kind == CityKind.Shed)).ToList();
		int ok = roofs.Count((CityEval.Match q) => q.RoofOk);
		Assert.True(ok == roofs.Count, id + ": " + string.Join(", ", roofs.Where((CityEval.Match q) => !q.RoofOk).Select((CityEval.Match q) => q.Truth.Name + " " + q.Truth.Roof + "->" + q.Found.Roof.Type)));
	}

	[Theory]
	[MemberData(nameof(PlaceIds))]
	public void UnitsAreConvertedToMetresAndRecorded(string id)
	{
		PlaceRun r = Get(id);
		Assert.Equal(r.Place.Crs, r.Result.Model.Crs);
		Assert.Equal(r.Place.UnitToMetre, r.Result.Model.HorizontalToMetre, 12);
		bool feet = Math.Abs(r.Place.UnitToMetre - 1.0) > 1E-9;
		Assert.Equal(feet, r.Preflight.Any((Msg m) => m.Code == "W904"));
		// a 10 m house is 10 m in the model whatever the file's unit
		foreach (CityObject o in r.Result.Model.Objects.Where((CityObject q) => q.Kind == CityKind.Building))
		{
			Assert.InRange(o.Height, 2.5, 60.0);
		}
	}

	[Theory]
	[MemberData(nameof(PlaceIds))]
	public void CityJsonIsWrittenInTheUnitsOfTheCrs(string id)
	{
		PlaceRun r = Get(id);
		string json = CityJsonWriter.ToCityJson(r.Result.Model);
		Assert.Equal("", ExportChecks.CityJson(json));
		using (System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(json))
		{
			System.Text.Json.JsonElement ext = doc.RootElement.GetProperty("metadata").GetProperty("geographicalExtent");
			// the easting of the scene origin is in the unit of the CRS
			Assert.InRange(ext[0].GetDouble(), r.Place.OriginE - 1.0, r.Place.OriginE + 160.0 / r.Place.UnitToMetre + 1.0);
			Assert.InRange(ext[1].GetDouble(), r.Place.OriginN - 1.0, r.Place.OriginN + 140.0 / r.Place.UnitToMetre + 1.0);
			string epsg = CityJsonWriter.EpsgNumber(r.Place.Crs);
			Assert.Contains("/EPSG/0/" + epsg, doc.RootElement.GetProperty("metadata").GetProperty("referenceSystem").GetString());
		}
	}

	[Theory]
	[MemberData(nameof(PlaceIds))]
	public void EverySolidOfThePlaceIsClosed(string id)
	{
		foreach (CityObject o in Get(id).Result.Model.Objects)
		{
			Assert.True(RoofMesher.BuildSolid(o).IsClosedManifold(out string why), id + " " + o.Id + ": " + why);
		}
	}

	[Theory]
	[MemberData(nameof(PlaceIds))]
	public void ThePlaceNameNeverReachesTheResult(string id)
	{
		PlaceRun r = Get(id);
		string json = CityModelIo.ToJson(r.Result.Model);
		// the model carries the CRS it was given and nothing about the city: the name is only the title the caller chose
		Assert.DoesNotContain(r.Place.Country, json.Replace(r.Place.Name, ""));
	}
}
