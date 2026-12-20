using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Figures;
using Xunit;

namespace Terra.Tests.Figures;

public class FigureSpecTests
{
	[Fact]
	public void OutOfRangeValuesAreClampedWithANoteForEach()
	{
		List<Msg> msgs = new List<Msg>();
		FigurePersonOptions s = new FigurePersonOptions { Age = 250, HeightPercentile = 120, Posture = -3, Phase = 4, Intensity = 2 };
		FigurePersonOptions n = PersonSpecs.Normalize(s, msgs);
		Assert.Equal(100, n.Age);
		Assert.Equal(99.9, n.HeightPercentile);
		Assert.Equal(0, n.Posture);
		Assert.Equal(1, n.Phase);
		Assert.Equal(1, n.Intensity);
		Assert.Equal(5, msgs.Count(m => m.Code == "W1310"));
		Assert.All(msgs, m => Assert.Equal(Severity.Warn, m.Severity));
	}

	[Fact]
	public void NotANumberIsAnErrorNotASilentFix()
	{
		TerraException ex = Assert.Throws<TerraException>(() => PersonSpecs.Normalize(new FigurePersonOptions { Age = double.NaN }, new List<Msg>()));
		Assert.Equal("E1300", ex.Msg.Code);
		Assert.Throws<TerraException>(() => PersonSpecs.Normalize(new FigurePersonOptions { Posture = double.PositiveInfinity }, new List<Msg>()));
	}

	[Fact]
	public void UnknownColourNamesAreRejected()
	{
		TerraException ex = Assert.Throws<TerraException>(() => PersonSpecs.Normalize(new FigurePersonOptions { TopColour = "Plaid" }, new List<Msg>()));
		Assert.Equal("E1300", ex.Msg.Code);
		FigurePersonOptions ok = PersonSpecs.Normalize(new FigurePersonOptions { TopColour = "#12AB34", HairColour = "silvergrey" }, new List<Msg>());
		Assert.Equal("#12AB34", ok.TopColour);
	}

	[Fact]
	public void ActivitiesAFigureCannotDoAreReplacedWithANote()
	{
		List<Msg> msgs = new List<Msg>();
		FigurePersonOptions baby = PersonSpecs.Normalize(new FigurePersonOptions { Age = 0.5, Activity = FigureActivity.Run }, msgs);
		Assert.Equal(FigureActivity.LieBack, baby.Activity);
		Assert.Contains(msgs, m => m.Code == "W1311");
		msgs.Clear();
		Assert.Equal(FigureActivity.SitGround, PersonSpecs.Normalize(new FigurePersonOptions { Age = 1.5, Activity = FigureActivity.TypeLaptop }, msgs).Activity);
		msgs.Clear();
		Assert.Equal(FigureActivity.Run, PersonSpecs.Normalize(new FigurePersonOptions { Age = 8, Activity = FigureActivity.Run }, msgs).Activity);
		Assert.Empty(msgs);
		Assert.Equal(FigureActivity.Stand, ActivityRules.Allowed(3, FigureActivity.YogaTree));
	}

	[Fact]
	public void ExtremeHeightGetsAWarningButIsDrawnAsAsked()
	{
		List<Msg> msgs = new List<Msg>();
		FigurePersonOptions n = PersonSpecs.Normalize(new FigurePersonOptions { Age = 8, HeightCm = 200 }, msgs);
		Assert.Equal(200, n.HeightCm);
		Assert.Contains(msgs, m => m.Code == "W1313");
	}

	[Fact]
	public void JsonRoundTripKeepsEverySetting()
	{
		FigurePersonOptions s = new FigurePersonOptions
		{
			Age = 61.5, Sex = FigureSex.Female, HeightCm = 171.25, HeightPercentile = 77, BuildPercentile = 12.5, PopulationScale = 0.97, SkinShade = 0.62, HairColour = "#112233", AutoGrey = false, HairGrey = 0.4,
			HairStyle = FigureHairStyle.Bun, EyeColour = "Green", Top = FigureTop.Jacket, TopColour = "Burgundy", Bottom = FigureBottom.Skirt, BottomColour = "Black", Shoes = FigureShoes.Boots, ShoeColour = "Tan",
			Hat = FigureHat.WideHat, HatColour = "Cream", Backpack = true, Glasses = true, Posture = 0.35, Activity = FigureActivity.KickBall, Phase = 0.625, Intensity = 0.8, FacingDeg = -135
		};
		FigurePersonOptions r = PersonSpecs.FromJson(PersonSpecs.ToJson(s));
		Assert.Equal(PersonSpecs.ToJson(s), PersonSpecs.ToJson(r));
		Assert.Equal(FigureActivity.KickBall, r.Activity);
		Assert.Equal("#112233", r.HairColour);
		Assert.Throws<TerraException>(() => PersonSpecs.FromJson("{ not json"));
	}

	[Fact]
	public void CloneIsDeepAndComplete()
	{
		FigurePersonOptions s = Kit.Person();
		s.Hat = FigureHat.Cap;
		FigurePersonOptions c = PersonSpecs.Clone(s);
		c.Age = 99;
		Assert.Equal(35, s.Age);
		Assert.Equal(FigureHat.Cap, c.Hat);
		foreach (System.Reflection.PropertyInfo p in typeof(FigurePersonOptions).GetProperties())
		{
			Assert.Equal(p.GetValue(s), p.Name == "Age" ? p.GetValue(s) : p.GetValue(c));
		}
	}

	[Fact]
	public void TheKeyIgnoresFacingButNotAnythingThatChangesTheMesh()
	{
		FigurePersonOptions a = Kit.Person();
		FigurePersonOptions b = PersonSpecs.Clone(a);
		b.FacingDeg = 123;
		Assert.Equal(PersonSpecs.Key(a, FigureDetail.Medium), PersonSpecs.Key(b, FigureDetail.Medium));
		Assert.Equal(FigureStamp.BlockName(PersonSpecs.Key(a, FigureDetail.Medium)), FigureStamp.BlockName(PersonSpecs.Key(b, FigureDetail.Medium)));
		foreach (Action<FigurePersonOptions> change in new Action<FigurePersonOptions>[]
		{
			x => x.Age += 0.01, x => x.Sex = FigureSex.Female, x => x.HeightCm = 160, x => x.SkinShade = 0.9, x => x.HairStyle = FigureHairStyle.Long, x => x.TopColour = "Red", x => x.Shoes = FigureShoes.Boots,
			x => x.Hat = FigureHat.Cap, x => x.Backpack = true, x => x.Glasses = true, x => x.Activity = FigureActivity.Run, x => x.Phase = 0.9, x => x.Posture = 0.7, x => x.BuildPercentile = 80
		})
		{
			FigurePersonOptions c = PersonSpecs.Clone(a);
			change(c);
			Assert.NotEqual(PersonSpecs.Key(a, FigureDetail.Medium), PersonSpecs.Key(c, FigureDetail.Medium));
		}
		Assert.NotEqual(PersonSpecs.Key(a, FigureDetail.Low), PersonSpecs.Key(a, FigureDetail.High));
		Assert.Equal("#2F62B5", PersonSpecs.Key(a, FigureDetail.Medium).Contains("#2F62B5") ? "#2F62B5" : "missing");
	}

	[Fact]
	public void StampsRoundTripPersonAndAnimal()
	{
		FigurePersonOptions p = Kit.Person(52, FigureSex.Female, FigureActivity.ReadSitting);
		Dictionary<string, string> st = FigureStamp.ForPerson(p, FigureDetail.High, 1.62);
		FigureKind k = FigureStamp.Read(key => st.TryGetValue(key, out string v) ? v : null, out FigurePersonOptions pp, out FigureAnimalOptions aa, out FigureDetail d);
		Assert.Equal(FigureKind.Person, k);
		Assert.Equal(FigureDetail.High, d);
		Assert.Null(aa);
		Assert.Equal(PersonSpecs.ToJson(p), PersonSpecs.ToJson(pp));
		FigureAnimalOptions an = new FigureAnimalOptions { Species = AnimalSpecies.Horse, Pose = AnimalPose.Trot, SizeScale = 1.1, CoatColour = "Chestnut" };
		Dictionary<string, string> st2 = FigureStamp.ForAnimal(an, FigureDetail.Medium, 1.7);
		Assert.Equal(FigureKind.Animal, FigureStamp.Read(key => st2.TryGetValue(key, out string v) ? v : null, out pp, out aa, out d));
		Assert.Equal(AnimalSpecies.Horse, aa.Species);
		Assert.Equal(AnimalPose.Trot, aa.Pose);
	}

	[Fact]
	public void StampsOfOtherObjectsAreRefusedWithTheRightCode()
	{
		TerraException none = Assert.Throws<TerraException>(() => FigureStamp.Read(k => null, out _, out _, out _));
		Assert.Equal("E1303", none.Msg.Code);
		TerraException bad = Assert.Throws<TerraException>(() => FigureStamp.Read(k => k == FigureStamp.KeyKind ? "Person" : (k == FigureStamp.KeySpec ? "{broken" : null), out _, out _, out _));
		Assert.Equal("E1304", bad.Msg.Code);
		TerraException nospec = Assert.Throws<TerraException>(() => FigureStamp.Read(k => k == FigureStamp.KeyKind ? "Person" : null, out _, out _, out _));
		Assert.Equal("E1304", nospec.Msg.Code);
	}

	[Fact]
	public void PresetsBuildAndDifferInAgeAndLook()
	{
		HashSet<string> keys = new HashSet<string>();
		foreach (string n in FigurePresets.Names)
		{
			FigurePersonOptions p = FigurePresets.Get(n);
			Assert.True(keys.Add(PersonSpecs.Key(p, FigureDetail.Low)));
			PersonFigure f = PersonBuilder.Build(p, FigureDetail.Low);
			Assert.True(f.Mesh.TriangleCount > 1000);
		}
		Assert.Equal(3, FigurePresets.Get("Toddler").Age);
		Assert.Equal(75, FigurePresets.Get("Elder").Age);
		Assert.Throws<TerraException>(() => FigurePresets.Get("Wizard"));
	}

	[Fact]
	public void RandomPeopleAreReproduciblePerSeed()
	{
		Assert.Equal(PersonSpecs.ToJson(FigurePresets.Random(5)), PersonSpecs.ToJson(FigurePresets.Random(5)));
		Assert.NotEqual(PersonSpecs.ToJson(FigurePresets.Random(5)), PersonSpecs.ToJson(FigurePresets.Random(6)));
		FigurePersonOptions r = FigurePresets.Random(9, FigureActivity.Run);
		Assert.True(r.Activity == FigureActivity.Run || r.Age < 2);
	}

	[Fact]
	public void EditorAppliesAbsoluteAndRelativeChanges()
	{
		FigurePersonOptions s = Kit.Person(30);
		Assert.Equal(32, FigureEditor.Apply(s, new FigureEdit { Property = "Age", Mode = EditMode.Add, Number = 2 }).Age);
		Assert.Equal(50, FigureEditor.Apply(s, new FigureEdit { Property = "Age", Mode = EditMode.Set, Number = 50 }).Age);
		double cm = Anthropometry.Measure(30, FigureSex.Male, 0, 50, 50).Stature * 100;
		Assert.Equal(cm * 1.2, FigureEditor.Apply(s, new FigureEdit { Property = "HeightCm", Mode = EditMode.Scale, Number = 1.2 }).HeightCm, 6);
		Assert.Equal(FigureHat.Cap, FigureEditor.Apply(s, new FigureEdit { Property = "Hat", Text = "cap" }).Hat);
		Assert.Equal("Red", FigureEditor.Apply(s, new FigureEdit { Property = "TopColour", Text = "Red" }).TopColour);
		Assert.True(FigureEditor.Apply(s, new FigureEdit { Property = "Glasses", Mode = EditMode.Set, Number = 1 }).Glasses);
		Assert.Equal(30, s.Age);
		Assert.Equal("E1301", Assert.Throws<TerraException>(() => FigureEditor.Apply(s, new FigureEdit { Property = "Wings", Mode = EditMode.Set })).Msg.Code);
		Assert.Equal("E1301", Assert.Throws<TerraException>(() => FigureEditor.Apply(s, new FigureEdit { Property = "Top", Text = "tuxedo" })).Msg.Code);
		Assert.Equal("E1301", Assert.Throws<TerraException>(() => FigureEditor.Apply(s, new FigureEdit { Property = "TopColour", Text = "Plaid" })).Msg.Code);
		Assert.Equal("E1300", Assert.Throws<TerraException>(() => FigureEditor.Apply(s, new FigureEdit { Property = "Age", Mode = EditMode.Scale, Number = double.NaN })).Msg.Code);
	}

	[Fact]
	public void ColoursParseNamesAndHexAndLabelsExistInBothLanguages()
	{
		Assert.True(FigureColours.TryParse("SkyBlue", out int sky));
		Assert.Equal(0x8DB7E3, sky);
		Assert.True(FigureColours.TryParse(" #00ff7f ", out int g));
		Assert.Equal(0x00FF7F, g);
		Assert.False(FigureColours.TryParse("#12345", out _));
		Assert.False(FigureColours.TryParse("", out _));
		Assert.False(FigureColours.TryParse("Magenta-ish", out _));
		Assert.Equal("#0A0B0C", FigureColours.Hex(0x0A0B0C));
		foreach (string n in FigureColours.Names)
		{
			Assert.True(Localization.Table("en").ContainsKey("fig.colour." + n), n);
			Assert.True(Localization.Table("fr").ContainsKey("fig.colour." + n), n);
		}
		foreach (string n in FigureColours.Hair.Concat(FigureColours.Eyes).Concat(FigureColours.Clothes).Concat(FigureColours.Coats))
		{
			Assert.True(FigureColours.TryParse(n, out _), n);
		}
	}

	[Fact]
	public void LookResolvesSkinHairAndGreying()
	{
		Assert.Equal(0xF6DCC8, PersonLook.SkinColour(0));
		Assert.Equal(0x5A3A28, PersonLook.SkinColour(1));
		int last = int.MaxValue;
		for (double t = 0; t <= 1.0001; t += 0.05)
		{
			int c = PersonLook.SkinColour(t);
			int lum = ((c >> 16) & 255) * 3 + ((c >> 8) & 255) * 6 + (c & 255);
			Assert.True(lum <= last);
			last = lum;
		}
		Assert.Equal(0, PersonLook.AutoGrey(20));
		Assert.True(PersonLook.AutoGrey(80) > 0.8);
		Assert.Equal(PersonLook.SkinColour(0.4), PersonLook.SkinColour(PersonLook.ShadeOfType(3)));
		FigurePersonOptions young = Kit.Person(25), old = Kit.Person(80);
		PersonLook ly = PersonLook.From(young), lo = PersonLook.From(old);
		Assert.True(((lo.Hair >> 16) & 255) > ((ly.Hair >> 16) & 255) + 60);
		old.AutoGrey = false;
		old.HairGrey = 0;
		Assert.Equal(PersonLook.From(young).Hair, PersonLook.From(old).Hair);
	}
}
