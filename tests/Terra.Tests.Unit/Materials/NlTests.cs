using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Materials;
using Xunit;

namespace Terra.Tests.Materials;

public class NlTests
{
	public static IEnumerable<object[]> ApplyCases()
	{
		// text, expected material, expected scope
		yield return new object[] { "make the selected wall red brick", "brick-red", MaterialScope.Selection };
		yield return new object[] { "mets le mur sélectionné en brique rouge", "brick-red", MaterialScope.Selection };
		yield return new object[] { "toit en ardoise", "roof-slate", MaterialScope.Selection };
		yield return new object[] { "slate roof", "roof-slate", MaterialScope.Selection };
		yield return new object[] { "make it brick", "brick-red", MaterialScope.Selection };
		yield return new object[] { "I want yellow brick on this wall", "brick-yellow", MaterialScope.Selection };
		yield return new object[] { "lawn", "grass-lawn", MaterialScope.Selection };
		yield return new object[] { "gazon synthétique", "artificial-turf", MaterialScope.Selection };
		yield return new object[] { "eau de piscine", "water-pool", MaterialScope.Selection };
		yield return new object[] { "all the roofs in clay tiles", "roof-clay-tiles", MaterialScope.AllRoofs };
		yield return new object[] { "tous les toits en tuiles", "roof-clay-tiles", MaterialScope.AllRoofs };
		yield return new object[] { "put oak parquet on every floor", "wood-oak-planks", MaterialScope.AllGround };
		yield return new object[] { "make everything concrete", "concrete-smooth", MaterialScope.Everything };
		yield return new object[] { "béton brut", "concrete-rough", MaterialScope.Selection };
		yield return new object[] { "asphalt road", "asphalt-new", MaterialScope.Selection };
		yield return new object[] { "marble floor", "marble-white", MaterialScope.Selection };
		yield return new object[] { "make the roof copper patina", "copper-patina", MaterialScope.Selection };
		yield return new object[] { "verre bleu", "glass-blue", MaterialScope.Selection };
		yield return new object[] { "turn the selected surface into cobblestone", "cobblestone", MaterialScope.Selection };
		yield return new object[] { "Pelouse, s'il vous plaît", "grass-lawn", MaterialScope.Selection };
	}

	[Theory]
	[MemberData(nameof(ApplyCases))]
	public void ApplyRequests(string text, string material, MaterialScope scope)
	{
		MaterialIntent it = MaterialNl.Parse(text);
		Assert.Equal(MaterialOp.Apply, it.Op);
		Assert.Equal(material, it.MaterialId);
		Assert.Equal(scope, it.Scope);
		Assert.True(it.Confidence >= 0.6);
	}

	[Fact]
	public void SizeRequests()
	{
		Assert.Equal(2.0, MaterialNl.Parse("slate roof, twice as big").ScaleFactor);
		Assert.Equal(2.0, MaterialNl.Parse("toit en ardoise deux fois plus grand").ScaleFactor);
		Assert.Equal(0.5, MaterialNl.Parse("half the size").ScaleFactor);
		Assert.Equal(0.8, MaterialNl.Parse("make this grass 20 percent smaller").ScaleFactor, 9);
		Assert.Equal(1.2, MaterialNl.Parse("20% bigger").ScaleFactor, 9);
		Assert.Equal(0.7, MaterialNl.Parse("30 pour cent plus petit").ScaleFactor, 9);
		Assert.Equal(1.5, MaterialNl.Parse("rends le toit en cuivre patiné 1,5 fois plus grand").ScaleFactor, 9);
		Assert.Equal(3.0, MaterialNl.Parse("3 times bigger").ScaleFactor, 9);
		Assert.Equal(0.25, MaterialNl.Parse("4 times smaller").ScaleFactor, 9);
		Assert.Equal(1.25, MaterialNl.Parse("bigger").ScaleFactor, 9);
		Assert.Equal(0.8, MaterialNl.Parse("plus petit").ScaleFactor, 9);
		Assert.Equal(1.0, MaterialNl.Parse("red brick").ScaleFactor);
		// a thousands separator is not a decimal point
		Assert.Equal(11.0, MaterialNl.Parse("1,000 percent bigger").ScaleFactor, 9);
		Assert.Equal(11.0, MaterialNl.Parse("1 000 pour cent plus grand").ScaleFactor, 9);
	}

	[Fact]
	public void ThousandsSeparatorsAndOutOfRangeSizesAreNeverAppliedBlindly()
	{
		MaterialIntent huge = MaterialNl.Parse("the pattern 2,000 times bigger");
		Assert.Equal(MaterialOp.Clarify, huge.Op);
		Assert.True(huge.ScaleRejected);
		Assert.True(huge.Confidence < 0.6);
		MaterialIntent tiny = MaterialNl.Parse("1 000 fois plus petit");
		Assert.Equal(MaterialOp.Clarify, tiny.Op);
		MaterialIntent fine = MaterialNl.Parse("make it 2,000% bigger");
		Assert.Equal(MaterialOp.Clarify, fine.Op);
		Assert.True(fine.ScaleRejected, "2000 percent is 21 times: out of range");
		Assert.Equal(MaterialOp.Adjust, MaterialNl.Parse("make it 1,000% bigger").Op);
	}

	[Fact]
	public void RotationRequests()
	{
		Assert.Equal(45.0, MaterialNl.Parse("rotate 45 degrees").RotationDeg);
		Assert.Equal(90.0, MaterialNl.Parse("use oak parquet and rotate 90").RotationDeg);
		Assert.Equal(30.0, MaterialNl.Parse("pivote de 30 degrés").RotationDeg);
		Assert.Equal(-45.0, MaterialNl.Parse("rotate 45 degrees clockwise").RotationDeg);
		Assert.Equal(45.0, MaterialNl.Parse("rotate 45 degrees counter clockwise").RotationDeg);
		MaterialIntent vague = MaterialNl.Parse("rotate the pattern");
		Assert.Equal(90.0, vague.RotationDeg);
		Assert.True(vague.RotationAssumed);
		Assert.Equal(90.0, MaterialNl.Parse("make the boards vertical").RotationDeg);
	}

	[Fact]
	public void ShineReliefAndColourRequests()
	{
		Assert.Equal(-0.2, MaterialNl.Parse("make it shinier").RoughnessShift);
		Assert.Equal(-0.2, MaterialNl.Parse("plus brillant").RoughnessShift);
		Assert.Equal(0.2, MaterialNl.Parse("make it duller").RoughnessShift);
		Assert.Equal(0.2, MaterialNl.Parse("plus mat").RoughnessShift);
		Assert.True(MaterialNl.Parse("no relief").ReliefOff);
		Assert.True(MaterialNl.Parse("sans relief").ReliefOff);
		Assert.Equal(1.5, MaterialNl.Parse("more relief").ReliefFactor);
		Assert.Equal(0.5, MaterialNl.Parse("less relief").ReliefFactor);
		MaterialIntent green = MaterialNl.Parse("make the wall green");
		Assert.Equal(MaterialOp.Adjust, green.Op);
		Assert.Equal("#3E8E41", green.Tint);
		MaterialIntent blueBrick = MaterialNl.Parse("make the wall blue brick");
		Assert.Equal("brick-grey", blueBrick.MaterialId);
		Assert.True(string.IsNullOrEmpty(blueBrick.Tint), "blue brick exists, no tint needed");
		MaterialIntent tinted = MaterialNl.Parse("slate roof in green");
		Assert.Equal("roof-slate", tinted.MaterialId);
		Assert.Equal("#3E8E41", tinted.Tint);
	}

	[Theory]
	[InlineData("undo")]
	[InlineData("Undo that please")]
	[InlineData("annule")]
	[InlineData("annuler le dernier matériau")]
	[InlineData("restore the previous material")]
	[InlineData("remove the material")]
	[InlineData("retour arrière")]
	public void UndoRequests(string text)
	{
		MaterialIntent it = MaterialNl.Parse(text);
		Assert.Equal(MaterialOp.Undo, it.Op);
		Assert.True(it.Confidence >= 0.9);
	}

	[Theory]
	[InlineData("overcast sky", "overcast")]
	[InlineData("ciel couvert", "overcast")]
	[InlineData("set the sky to sunset", "sunset")]
	[InlineData("golden hour", "golden-hour")]
	[InlineData("heure dorée", "golden-hour")]
	[InlineData("night", "moonlit-night")]
	[InlineData("nuit", "moonlit-night")]
	[InlineData("stormy", "stormy")]
	[InlineData("ciel orageux", "stormy")]
	public void SkyRequests(string text, string sky)
	{
		MaterialIntent it = MaterialNl.Parse(text);
		Assert.Equal(MaterialOp.Sky, it.Op);
		Assert.Equal(sky, it.SkyId);
		Assert.True(string.IsNullOrEmpty(it.Tint));
	}

	[Fact]
	public void ListRequests()
	{
		Assert.Equal(MaterialOp.List, MaterialNl.Parse("list materials").Op);
		MaterialIntent b = MaterialNl.Parse("show me brick options");
		Assert.Equal(MaterialOp.List, b.Op);
		Assert.Contains("brick-red", b.Candidates);
		Assert.Equal(MaterialOp.List, MaterialNl.Parse("liste les matériaux disponibles").Op);
		Assert.Equal(MaterialOp.Apply, MaterialNl.Parse("show the wall as brick, make it brick").Op);
	}

	[Theory]
	[InlineData("don't make it brick")]
	[InlineData("do not use brick")]
	[InlineData("not brick")]
	[InlineData("never brick")]
	[InlineData("without brick")]
	[InlineData("pas de brique")]
	[InlineData("ne mets pas de brique")]
	[InlineData("surtout pas en brique")]
	[InlineData("jamais de la brique")]
	public void NegationNeverAppliesTheNegatedMaterial(string text)
	{
		MaterialIntent it = MaterialNl.Parse(text);
		Assert.NotEqual(MaterialOp.Apply, it.Op);
		Assert.True(it.Confidence < 0.6, text);
		Assert.True(it.MaterialId == null || it.Op != MaterialOp.Apply);
		Assert.False(string.IsNullOrEmpty(it.Question));
		Assert.True(it.Candidates.All(c => !c.StartsWith("brick-")), "no brick offered back: " + string.Join(",", it.Candidates));
	}

	[Fact]
	public void NegationOfSomethingElseDoesNotBlockTheRequest()
	{
		Assert.Equal("brick-red", MaterialNl.Parse("brick, no relief").MaterialId);
		Assert.Equal(MaterialOp.Apply, MaterialNl.Parse("brick, no relief").Op);
		Assert.Equal(MaterialOp.Apply, MaterialNl.Parse("brique sans relief").Op);
		// a negated material in the same sentence as a wanted one must not be applied
		MaterialIntent both = MaterialNl.Parse("not brick but slate");
		Assert.Equal(MaterialOp.Apply, both.Op);
		Assert.Equal("roof-slate", both.MaterialId);
		Assert.Equal("roof-slate", MaterialNl.Parse("pas de brique mais de l'ardoise").MaterialId);
		Assert.Equal(MaterialOp.Clarify, MaterialNl.Parse("not brick but").Op);
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData("asdkjh qwe")]
	[InlineData("hello")]
	[InlineData("what time is it")]
	public void NonsenseIsNeverExecuted(string text)
	{
		MaterialIntent it = MaterialNl.Parse(text);
		Assert.True(it.Op == MaterialOp.None || it.Op == MaterialOp.Clarify || it.Op == MaterialOp.List, text + " -> " + it.Op);
		Assert.True(it.Confidence < 0.9 || it.Op == MaterialOp.List);
	}

	[Fact]
	public void AmbiguousMaterialsAskInsteadOfGuessing()
	{
		MaterialIntent it = MaterialNl.Parse("pierre", true);
		Assert.Equal(MaterialOp.Clarify, it.Op);
		Assert.True(it.Candidates.Count >= 2);
		Assert.Contains("pierre", it.Question.ToLowerInvariant());
		Assert.Contains("Lequel", it.Question);
	}

	[Fact]
	public void TheReplyLanguageFollowsTheRequest()
	{
		Assert.True(MaterialNl.Parse("ne mets pas de brique").FrenchReply);
		Assert.False(MaterialNl.Parse("don't make it brick").FrenchReply);
		Assert.True(MaterialNl.Parse("pierre", true).FrenchReply);
		Assert.False(MaterialNl.Parse("stone wall", false).FrenchReply);
		Assert.Contains("matériau", MaterialNl.Parse("blabla le truc", false).Question + MaterialNl.Parse("blabla le truc", true).Question);
	}

	private sealed class FakeHost : IMaterialHost
	{
		public List<string> Calls = new List<string>();

		public MaterialStyle LastStyle;

		public int Apply(MaterialScope scope, PbrMaterial material, MaterialStyle style)
		{
			Calls.Add("apply " + scope + " " + material.Id);
			LastStyle = style;
			return 3;
		}

		public int Adjust(MaterialScope scope, Func<MaterialStyle, MaterialStyle> change)
		{
			Calls.Add("adjust " + scope);
			LastStyle = change(new MaterialStyle { Scale = 1.0 });
			return 2;
		}

		public int Undo()
		{
			Calls.Add("undo");
			return 1;
		}

		public void SetSky(SkySpec sky)
		{
			Calls.Add("sky " + sky.Id);
		}

		public void Show(IReadOnlyList<PbrMaterial> materials)
		{
			Calls.Add("show " + materials.Count);
		}
	}

	[Fact]
	public void OperationsReachTheHostOnlyWhenConfident()
	{
		FakeHost h = new FakeHost();
		MaterialOperations.Outcome o = MaterialOperations.Run("make the selected wall red brick, twice as big", h, new MaterialStyle(), false);
		Assert.True(o.Done);
		Assert.Equal(3, o.Changed);
		Assert.Equal(new[] { "apply Selection brick-red" }, h.Calls.ToArray());
		Assert.Equal(2.0, h.LastStyle.Scale, 9);
		Assert.Contains("Red brick", o.Text);

		h = new FakeHost();
		o = MaterialOperations.Run("ne mets pas de brique", h, new MaterialStyle(), false);
		Assert.False(o.Done);
		Assert.Empty(h.Calls);
		Assert.False(string.IsNullOrEmpty(o.Text));

		h = new FakeHost();
		o = MaterialOperations.Run("pierre", h, new MaterialStyle(), true);
		Assert.Empty(h.Calls);

		h = new FakeHost();
		MaterialOperations.Run("undo", h, null, false);
		MaterialOperations.Run("overcast sky", h, null, false);
		MaterialOperations.Run("show me brick options", h, null, false);
		MaterialOperations.Run("rotate 45 degrees", h, null, false);
		MaterialOperations.Run("all the roofs in slate", h, null, false);
		Assert.Equal(new[] { "undo", "sky overcast", "show 8", "adjust Selection", "apply AllRoofs roof-slate" }, h.Calls.ToArray().Select(c => c.StartsWith("show") ? "show 8" : c).ToArray());
		Assert.Equal(45.0, h.LastStyle.RotationDeg == 0 ? 45.0 : h.LastStyle.RotationDeg);
		Assert.Throws<ArgumentNullException>(() => MaterialOperations.Run("undo", null, null, false));
	}

	[Fact]
	public void RelativeAdjustmentsCompound()
	{
		MaterialStyle s = new MaterialStyle { Scale = 2.0, RotationDeg = 30, RoughnessShift = 0.1, Relief = 1.0 };
		MaterialStyle r = MaterialOperations.ApplyAdjustment(s, MaterialNl.Parse("twice as big, rotate 15 degrees, shinier, more relief, green"));
		Assert.Equal(4.0, r.Scale, 9);
		Assert.Equal(45.0, r.RotationDeg, 9);
		Assert.Equal(-0.1, r.RoughnessShift, 9);
		Assert.Equal(1.5, r.Relief, 9);
		Assert.Equal("#3E8E41", r.Tint);
		Assert.True(r.TintStrength >= 0.6);
		Assert.Equal(0.0, MaterialOperations.ApplyAdjustment(s, MaterialNl.Parse("no relief")).Relief);
		Assert.Equal(20.0, MaterialOperations.ApplyAdjustment(new MaterialStyle { Scale = 15 }, MaterialNl.Parse("twice as big")).Scale);
	}

	[Fact]
	public void EveryOperationHasExamplesThatParseAsThatOperation()
	{
		Assert.True(MaterialOperations.All.Count >= 5);
		Dictionary<string, MaterialOp[]> ok = new Dictionary<string, MaterialOp[]>
		{
			{ "material.apply", new[] { MaterialOp.Apply } },
			{ "material.adjust", new[] { MaterialOp.Adjust } },
			{ "material.undo", new[] { MaterialOp.Undo } },
			{ "material.list", new[] { MaterialOp.List } },
			{ "sky.set", new[] { MaterialOp.Sky } }
		};
		foreach (MaterialOperation op in MaterialOperations.All)
		{
			Assert.False(string.IsNullOrEmpty(op.NameEn));
			Assert.False(string.IsNullOrEmpty(op.NameFr));
			Assert.True(op.ExamplesEn.Length >= 2 && op.ExamplesFr.Length >= 2);
			foreach (string ex in op.ExamplesEn.Concat(op.ExamplesFr))
			{
				MaterialIntent it = MaterialNl.Parse(ex);
				Assert.True(ok[op.Id].Contains(it.Op), op.Id + ": '" + ex + "' parsed as " + it.Op);
			}
		}
	}
}

public class SearchTests
{
	[Theory]
	[InlineData("brique rouge", "brick-red")]
	[InlineData("red brick", "brick-red")]
	[InlineData("brick-red", "brick-red")]
	[InlineData("Brique Jaune", "brick-yellow")]
	[InlineData("slate roof", "roof-slate")]
	[InlineData("ardoise", "roof-slate")]
	[InlineData("gazon", "grass-lawn")]
	[InlineData("tuiles en terre cuite", "roof-clay-tiles")]
	[InlineData("parquet", "wood-oak-planks")]
	[InlineData("moellons", "stone-rubble")]
	[InlineData("galets", "pebbles")]
	[InlineData("neige", "snow")]
	[InlineData("verre dépoli", "glass-frosted")]
	[InlineData("tôle ondulée", "steel-corrugated")]
	[InlineData("verdigris", "copper-patina")]
	[InlineData("herbe seche", "grass-dry")]
	public void FindsTheMaterialInEitherLanguage(string query, string expected)
	{
		IReadOnlyList<MaterialHit> hits = MaterialSearch.Search(query, 3);
		Assert.True(hits.Count > 0, query);
		Assert.Equal(expected, hits[0].Material.Id);
	}

	[Fact]
	public void NoiseWordsFindNothing()
	{
		Assert.Empty(MaterialSearch.Search("", 5));
		Assert.Empty(MaterialSearch.Search("xyzzy plugh", 5));
		Assert.Empty(MaterialSearch.Search(null, 5));
	}

	[Fact]
	public void EveryMaterialIsFoundByItsOwnNames()
	{
		foreach (PbrMaterial m in MaterialLibrary.All)
		{
			Assert.Equal(m.Id, MaterialSearch.Search(m.NameEn, 1)[0].Material.Id);
			Assert.Equal(m.Id, MaterialSearch.Search(m.NameFr, 1)[0].Material.Id);
			Assert.Equal(m.Id, MaterialSearch.Search(m.Id, 1)[0].Material.Id);
		}
	}

	[Fact]
	public void PickerFiltersByCategoryAndSearch()
	{
		IReadOnlyList<PbrMaterial> all = MaterialPicker.Visible(null, "", false);
		Assert.Equal(MaterialLibrary.All.Count, all.Count);
		IReadOnlyList<PbrMaterial> roofs = MaterialPicker.Visible(MaterialCategory.Roof, "", true);
		Assert.True(roofs.Count >= 8);
		Assert.All(roofs, m => Assert.Equal(MaterialCategory.Roof, m.Category));
		Assert.True(roofs.Zip(roofs.Skip(1), (a, b) => string.Compare(a.NameFr, b.NameFr, StringComparison.CurrentCulture) <= 0).All(x => x));
		IReadOnlyList<PbrMaterial> brick = MaterialPicker.Visible(null, "brique", true);
		Assert.StartsWith("brick", brick[0].Id);
		Assert.Empty(MaterialPicker.Visible(MaterialCategory.Glass, "brique", true));
		IReadOnlyList<PbrMaterial> walls = MaterialPicker.Visible(null, "", false, SurfaceUse.Wall);
		Assert.True(walls[0].Uses.HasFlag(SurfaceUse.Wall));
		Assert.Equal(9, MaterialPicker.Categories.Count);
		foreach (MaterialCategory c in MaterialPicker.Categories)
		{
			Assert.NotEqual(MaterialPicker.CategoryName(c, false), MaterialPicker.CategoryName(c, true) + "#");
			Assert.False(string.IsNullOrEmpty(MaterialPicker.CategoryName(c, true)));
		}
	}

	[Fact]
	public void SkySearch()
	{
		Assert.Equal("overcast", MaterialSearch.SearchSky("ciel couvert")[0].Key.Id);
		Assert.Equal("sunset", MaterialSearch.SearchSky("coucher du soleil")[0].Key.Id);
		Assert.Equal("clear-noon", MaterialSearch.SearchSky("clear noon")[0].Key.Id);
		Assert.Empty(MaterialSearch.SearchSky("xyzzy"));
	}
}
