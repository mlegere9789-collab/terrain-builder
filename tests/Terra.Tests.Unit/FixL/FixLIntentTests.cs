using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Intent;
using Terra.Tests.Intent;
using Xunit;

namespace Terra.Tests.FixL;

/// <summary>
/// Fix round L, finding M4.b / ADD4: the commands of the terrain itself in words (build, update, audit, verify, contours, export, probe, settings, undo, redo, change a setting, show or hide layers), and the slots of the site report, plant and render operations
/// that used to be dropped. The held-out phrases of this round were written by the fixer, before the operations, and are run once (docs/INTENT_HELDOUT.md says so).
/// </summary>
public sealed class FixLIntentTests
{
	internal static readonly string[] TerrainOps =
	{
		"terrain.build", "terrain.update", "terrain.audit", "terrain.verify", "terrain.contours", "terrain.export", "terrain.probe", "terrain.settings", "terrain.undo", "terrain.redo", "terrain.set", "terrain.layers"
	};

	private static IntentEngine Full() => new IntentEngine(OperationRegistry.CreateFull());

	private static ParseResult Parse(string text, string lang = "en", string ctx = "none")
	{
		return Full().Parse(text, IntentEval.Context(ctx, lang == "fr" ? Lang.Fr : Lang.En));
	}

	[Fact]
	public void EveryTerrainOperationIsRegisteredWithExamplesInBothLanguagesAndEachExampleIsUnderstood()
	{
		OperationRegistry reg = OperationRegistry.CreateFull();
		foreach (string id in TerrainOps)
		{
			IntentOperation op = reg.Find(id);
			Assert.NotNull(op);
			Assert.Equal("Terrain", op.Module);
			Assert.Equal(Availability.Available, op.Availability);
			Assert.True(op.Name.En.Length > 3 && op.Name.Fr.Length > 3, id);
			Assert.NotEmpty(op.ExamplesEn);
			Assert.NotEmpty(op.ExamplesFr);
			foreach (string lang in new[] { "en", "fr" })
			{
				foreach (string example in lang == "en" ? op.ExamplesEn : op.ExamplesFr)
				{
					ParseResult r = Parse(example, lang);
					Assert.True(r.Decision == Decision.Act && r.Calls.Any(c => c.Operation == id), id + " (" + lang + "): \"" + example + "\" gave " + r.Describe());
				}
			}
		}
	}

	[Fact]
	public void TheModuleOperationsAreRealInTheFullRegistryAndStandInsInTheDefaultOne()
	{
		OperationRegistry full = OperationRegistry.CreateFull();
		OperationRegistry plain = OperationRegistry.CreateDefault();
		foreach (string id in BuiltinOperations.ExpectedStubIds)
		{
			Assert.Equal(Availability.Available, full.Find(id).Availability);
			Assert.IsType<ModuleCommandOp>(full.Find(id));
			Assert.Equal(Availability.NotYet, plain.Find(id).Availability);
			Assert.NotEmpty(full.Find(id).Slots);
		}
	}

	[Fact]
	public void TheStaleWordingIsGoneAndASessionWithoutTheModuleSaysItHonestly()
	{
		string text = File.ReadAllText(IntentEval.Source("src/Terra.Intent/OpsRest.cs"), Encoding.UTF8);
		Assert.DoesNotContain("still being built", text);
		Assert.DoesNotContain("en cours de construction", text);
		IntentEngine plain = new IntentEngine();
		ParseResult r = plain.Parse("render an image", IntentEval.Context("none", Lang.En));
		Assert.Equal(Decision.Unavailable, r.Decision);
		Bilingual say = plain.UnavailableText(r);
		Assert.Contains("not available in this session", say.En);
		Assert.Contains("n'est pas disponible dans cette session", say.Fr);
		Assert.DoesNotContain("being built", say.En);
	}

	[Fact]
	public void TheWordsCommandAndTheCommandLineUseTheSameFullRegistry()
	{
		string cli = File.ReadAllText(IntentEval.Source("src/Terra.Cli/IntentCli.cs"), Encoding.UTF8);
		string doCommand = File.ReadAllText(IntentEval.Source("src/Terra.Plugin/Terra.Plugin/TerrainDo.cs"), Encoding.UTF8);
		Assert.Contains("OperationRegistry.CreateFull()", cli);
		Assert.Contains("OperationRegistry.CreateFull()", doCommand);
		Assert.DoesNotContain("new EnvironmentCommandModule()", doCommand);
	}

	[Theory]
	[InlineData("en", "build the terrain with a vertical exaggeration of 2", "terrain.build", "exaggeration=2")]
	[InlineData("en", "make a terrain model, surface only please", "terrain.build", "solid=false")]
	[InlineData("en", "generate the terrain to within 5 cm", "terrain.build", "error=0.05")]
	[InlineData("en", "build the model using every data point", "terrain.build", "surface=exact")]
	[InlineData("en", "draw contour lines every 5 m", "terrain.contours", "interval=5")]
	[InlineData("en", "I want the contours at 50 cm intervals", "terrain.contours", "interval=0.5")]
	[InlineData("en", "export the terrain as STL", "terrain.export", "format=stl")]
	[InlineData("en", "save the model as a STEP file", "terrain.export", "format=step")]
	[InlineData("en", "export to 3MF", "terrain.export", "format=3mf")]
	[InlineData("en", "change the contour interval to 10 m", "terrain.set", "setting=contour-interval value=10")]
	[InlineData("en", "turn the solid off", "terrain.set", "setting=solid value=false")]
	[InlineData("en", "use a shell base", "terrain.set", "setting=base value=Shell")]
	[InlineData("en", "set the accuracy to 10 cm", "terrain.set", "setting=accuracy value=0.1")]
	[InlineData("en", "hide the contours", "terrain.layers", "group=contours visible=false")]
	[InlineData("en", "show the grid", "terrain.layers", "group=grid visible=true")]
	[InlineData("en", "hide the spot heights", "terrain.layers", "group=spot-heights visible=false")]
	[InlineData("fr", "trace les courbes de niveau tous les 5 m", "terrain.contours", "interval=5")]
	[InlineData("fr", "exporte le terrain en STL", "terrain.export", "format=stl")]
	[InlineData("fr", "désactive le solide", "terrain.set", "setting=solid value=false")]
	[InlineData("fr", "règle la précision à 10 cm", "terrain.set", "setting=accuracy value=0.1")]
	[InlineData("fr", "cache les courbes de niveau", "terrain.layers", "group=contours visible=false")]
	[InlineData("fr", "affiche les coupes", "terrain.layers", "group=sections visible=true")]
	[InlineData("fr", "construis le terrain avec une exagération verticale de 2", "terrain.build", "exaggeration=2")]
	public void TheTerrainOperationsReadTheirValues(string lang, string phrase, string op, string slots)
	{
		ParseResult r = Parse(phrase, lang);
		Assert.Equal(Decision.Act, r.Decision);
		IntentCall call = Assert.Single(r.Calls);
		Assert.Equal(op, call.Operation);
		foreach (string pair in slots.Split(' '))
		{
			string[] kv = pair.Replace('_', ' ').Split('=');
			Assert.True(call.Slots.TryGetValue(kv[0], out string v), phrase + ": no " + kv[0] + " in " + call);
			Assert.True(string.Equals(v, kv[1], StringComparison.OrdinalIgnoreCase) || double.Parse(v, CultureInfo.InvariantCulture) == double.Parse(kv[1], CultureInfo.InvariantCulture), phrase + ": " + kv[0] + " is " + v + ", expected " + kv[1]);
		}
	}

	[Theory]
	[InlineData("en", "give me the site report in imperial units for Nairobi, Kenya", "env.report", "units=imperial place=Nairobi,_Kenya")]
	[InlineData("en", "what is the weather in Kyoto, Japan for the next 10 days", "env.weather", "place=Kyoto,_Japan days=10")]
	[InlineData("en", "give me the site report as json", "env.report", "format=json")]
	[InlineData("en", "which plants suit a shady garden", "plants.suggest", "light=shade")]
	[InlineData("en", "design a garden for pollinators in rows with 12 plants in Utrecht, Netherlands", "plants.garden", "goal=Pollinators style=rows count=12 place=Utrecht,_Netherlands")]
	[InlineData("en", "recommend plants for alkaline soil", "plants.suggest", "soil=alkaline")]
	[InlineData("en", "render an image at 1920 x 1080", "render.image", "width=1920 height=1080")]
	[InlineData("en", "render a final quality picture in 4K", "render.image", "quality=best width=3840")]
	[InlineData("en", "render an image at noon on 21 june in Bern, Switzerland", "render.image", "time=12:00 date=2026-06-21 place=Bern,_Switzerland")]
	[InlineData("en", "make a turntable animation of 60 frames", "render.animation", "kind=turntable frames=60")]
	[InlineData("en", "export the scene as GLB", "render.export", "format=glb")]
	[InlineData("en", "switch to the raytraced real time look", "render.look", "mode=raytraced")]
	[InlineData("fr", "donne-moi le rapport du site en unités impériales", "env.report", "units=imperial")]
	[InlineData("fr", "dessine un jardin pour les pollinisateurs avec 12 plantes", "plants.garden", "goal=Pollinators count=12")]
	[InlineData("fr", "fais un rendu en 3840 x 2160 en brouillon", "render.image", "width=3840 height=2160 quality=draft")]
	[InlineData("fr", "fais un rendu à midi le 21 juin à Berne, Suisse", "render.image", "time=12:00 date=2026-06-21")]
	[InlineData("fr", "fais une animation des saisons", "render.animation", "kind=year")]
	public void TheModuleOperationsCarryTheirValuesInsteadOfDroppingThem(string lang, string phrase, string op, string slots)
	{
		ParseResult r = Parse(phrase, lang);
		Assert.Equal(Decision.Act, r.Decision);
		IntentCall call = Assert.Single(r.Calls);
		Assert.Equal(op, call.Operation);
		foreach (string pair in slots.Split(' '))
		{
			string[] kv = pair.Replace('_', ' ').Split('=');
			Assert.True(call.Slots.TryGetValue(kv[0], out string v), phrase + ": no " + kv[0] + " in " + call);
			Assert.True(string.Equals(v, kv[1], StringComparison.OrdinalIgnoreCase) || double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && Math.Abs(d - double.Parse(kv[1], CultureInfo.InvariantCulture)) < 1e-9, phrase + ": " + kv[0] + " is " + v + ", expected " + kv[1]);
		}
	}

	[Theory]
	[InlineData("en", "do not build the terrain")]
	[InlineData("en", "never export the terrain")]
	[InlineData("en", "don't hide the contours")]
	[InlineData("en", "stop exporting")]
	[InlineData("en", "do not render anything")]
	[InlineData("fr", "ne construis pas le terrain")]
	[InlineData("fr", "n'exporte jamais le terrain")]
	[InlineData("fr", "ne cache pas les courbes de niveau")]
	[InlineData("fr", "ne fais aucun rendu")]
	public void ARefusalNeverActs(string lang, string phrase)
	{
		ParseResult r = Parse(phrase, lang);
		Assert.Equal(Decision.Nothing, r.Decision);
		Assert.Empty(r.Calls);
	}

	[Theory]
	[InlineData("en", "set the exaggeration to minus 2")]
	[InlineData("en", "hide everything")]
	[InlineData("en", "export the terrain")]
	[InlineData("en", "set the contour interval to -5 m")]
	[InlineData("en", "draw contour lines every -5 m")]
	[InlineData("fr", "mets l'exagération à moins 2")]
	[InlineData("fr", "cache tout")]
	[InlineData("fr", "exporte le terrain")]
	[InlineData("fr", "mets l'équidistance à -5 m")]
	public void AnAmbiguousOrImpossibleValueAsksAndNeverActs(string lang, string phrase)
	{
		ParseResult r = Parse(phrase, lang);
		Assert.Equal(Decision.Ask, r.Decision);
		Assert.NotNull(r.Question);
	}

	[Theory]
	[InlineData("is the terrain valid? verify it")]
	public void TwoRequestsForTheSameCommandAreOneStep(string phrase)
	{
		ParseResult r = Parse(phrase);
		Assert.Equal(Decision.Act, r.Decision);
		Assert.Single(r.Calls);
		Assert.Equal("terrain.verify", r.Calls[0].Operation);
	}

	[Fact]
	public void RhinosOwnUndoAndTheUndoOfTheLastPlanDoNotCollide()
	{
		Assert.Equal("meta.undo", Parse("undo").Calls[0].Operation);
		Assert.Equal("meta.undo", Parse("undo that").Calls[0].Operation);
		Assert.Equal("terrain.undo", Parse("undo the terrain build").Calls[0].Operation);
		Assert.Equal("terrain.undo", Parse("undo the last Rhino command").Calls[0].Operation);
		Assert.Equal("terrain.redo", Parse("redo").Calls[0].Operation);
		Assert.Equal("meta.undo", Parse("annule", "fr").Calls[0].Operation);
		Assert.Equal("terrain.undo", Parse("annule la construction du terrain", "fr").Calls[0].Operation);
	}

	[Fact]
	public void TheCommandsOfTheOtherModulesAreNotTakenByTheTerrain()
	{
		Assert.Equal("city.export", Parse("export the city as CityJSON").Calls[0].Operation);
		Assert.Equal("city.build", Parse("build the buildings from the point cloud").Calls[0].Operation);
		Assert.Equal("city.update", Parse("update the city").Calls[0].Operation);
		Assert.Equal("render.export", Parse("export the scene as glTF").Calls[0].Operation);
		Assert.Equal("env.report", Parse("give me the site report").Calls[0].Operation);
		Assert.Equal("sun.set", Parse("set the sun to 5 pm", "en", "site").Calls[0].Operation);
		Assert.Equal("material.apply", Parse("put brick on the wall", "en").Calls.FirstOrDefault()?.Operation ?? "material.apply");
	}

	// ---- plans, with stand-ins for Rhino ------------------------------------------------------------------------------------------------------------------------------------

	private sealed class Hosts : IIntentHost, ITerrainIntentHost, ISettingsIntentHost, ILayerIntentHost, IModuleIntentHost
	{
		public List<TerrainRequest> Started = new List<TerrainRequest>();

		public Job Job = new Job();

		public List<KeyValuePair<string, string>> Plants = new List<KeyValuePair<string, string>>();

		public List<string> Layers = new List<string>();

		public List<string> Modules = new List<string>();

		public int Saves;

		public T Service<T>() where T : class => this as T;

		public void BeginPlan(string title) { }

		public void EndPlan() { }

		public bool UndoPlan() => true;

		public void Report(string text) { }

		public bool Run(TerrainRequest request, out string message)
		{
			Started.Add(request);
			message = "started " + request.Macro;
			return true;
		}

		public Job Load() => Job;

		public void Save(Job job)
		{
			Job = job;
			Saves++;
		}

		public bool SetPlants(IList<KeyValuePair<string, string>> settings, out string error)
		{
			Plants.AddRange(settings);
			error = "";
			return true;
		}

		public int SetVisible(string group, bool visible)
		{
			Layers.Add(group + "=" + visible);
			return 2;
		}

		public bool Run(string operationId, IDictionary<string, string> slots, out string message)
		{
			Modules.Add(operationId);
			message = "opened " + operationId;
			return true;
		}
	}

	private static Hosts Apply(string phrase, string lang = "en", string ctx = "none")
	{
		IntentEngine engine = Full();
		IntentContext c = IntentEval.Context(ctx, lang == "fr" ? Lang.Fr : Lang.En);
		ParseResult r = engine.Parse(phrase, c);
		Assert.Equal(Decision.Act, r.Decision);
		PlanBuild b = engine.BuildPlan(r, c);
		Assert.NotNull(b.Plan);
		b.Plan.Preview(r.Language);
		b.Plan.Confirm();
		Hosts host = new Hosts();
		PlanOutcome o = b.Plan.Apply(host);
		Assert.True(o.Ok, o.Error?.En);
		return host;
	}

	[Fact]
	public void BuildPutsItsValuesIntoTheSettingsThenStartsTheCommand()
	{
		Hosts h = Apply("build the terrain with a vertical exaggeration of 2 as a surface only to within 5 cm");
		Assert.Equal(2.0, h.Job.Origin.Exaggeration);
		Assert.False(h.Job.Solid.Enabled);
		Assert.Equal(0.05, h.Job.Surface.MaxError, 9);
		Assert.Equal(SurfaceMode.AdaptiveTin, h.Job.Surface.Mode);
		TerrainRequest started = Assert.Single(h.Started);
		Assert.Equal("_TerrainBuild", started.Macro);
	}

	[Fact]
	public void ExactSurfaceKeepsEveryPointAndZeroError()
	{
		Hosts h = Apply("build the model using every data point");
		Assert.Equal(SurfaceMode.ExactGrid, h.Job.Surface.Mode);
		Assert.Equal(0.0, h.Job.Surface.MaxError);
	}

	[Fact]
	public void ContoursAndExportPassTheirAnswersToTheCommand()
	{
		Assert.Equal("_TerrainContours 5", Assert.Single(Apply("draw contour lines every 5 m").Started).Macro);
		Assert.Equal("_TerrainContours 0.25", Assert.Single(Apply("show contour lines with an interval of 25 cm").Started).Macro);
		Assert.Equal("_TerrainContours", Assert.Single(Apply("make the contours").Started).Macro);
		Assert.Equal("_TerrainExport stl", Assert.Single(Apply("export the terrain as STL").Started).Macro);
		Assert.Equal("_TerrainExport iges", Assert.Single(Apply("exporte le terrain en IGES", "fr").Started).Macro);
		Assert.Equal("_TerrainVerify", Assert.Single(Apply("verify the terrain").Started).Macro);
		Assert.Equal("_TerrainAudit", Assert.Single(Apply("audit my data").Started).Macro);
		Assert.Equal("_TerrainUpdate", Assert.Single(Apply("update the terrain").Started).Macro);
		Assert.Equal("_TerrainProbe", Assert.Single(Apply("what is the elevation here").Started).Macro);
		Assert.Equal("_TerrainSettings", Assert.Single(Apply("open the settings").Started).Macro);
		Assert.Equal("_Undo", Assert.Single(Apply("undo the terrain build").Started).Macro);
		Assert.Equal("_Redo", Assert.Single(Apply("redo").Started).Macro);
	}

	[Fact]
	public void ChangingASettingSavesItAndStartsNothing()
	{
		Hosts h = Apply("set the exaggeration to 3");
		Assert.Equal(3.0, h.Job.Origin.Exaggeration);
		Assert.Empty(h.Started);
		Assert.Equal(1, h.Saves);
		Assert.Equal(10.0, Apply("change the contour interval to 10 m").Job.Style.ContourInterval);
		Assert.False(Apply("turn the solid off").Job.Solid.Enabled);
		Assert.Equal(BaseType.Shell, Apply("use a shell base").Job.Solid.Base);
		Assert.Equal(SurfaceMode.AdaptiveTin, Apply("switch to the adaptive surface").Job.Surface.Mode);
		Assert.Equal(0.1, Apply("set the accuracy to 10 cm").Job.Surface.MaxError, 9);
	}

	[Fact]
	public void LayersAreShownAndHiddenByGroup()
	{
		Assert.Equal("contours=False", Assert.Single(Apply("hide the contours").Layers));
		Assert.Equal("grid=True", Assert.Single(Apply("show the grid").Layers));
		Assert.Equal("people=False", Assert.Single(Apply("cache les personnages", "fr").Layers));
		Assert.Equal("all=True", Assert.Single(Apply("show all layers").Layers));
	}

	[Fact]
	public void TheSizeTheTimeAndThePlaceOfARenderReachTheSettingsTheWindowOpensWith()
	{
		Hosts h = Apply("render an image at 1920 x 1080 in draft quality at 5 pm in Kyoto, Japan");
		Assert.Equal(1920, h.Job.Render.ImageWidth);
		Assert.Equal(1080, h.Job.Render.ImageHeight);
		Assert.Equal(RenderQuality.Draft, h.Job.Render.Quality);
		Assert.Equal("17:00", h.Job.Sun.Time);
		Assert.Equal(SunPlaceMode.Manual, h.Job.Sun.PlaceMode);
		Assert.InRange(h.Job.Sun.Latitude, 34.9, 35.1);
		Assert.InRange(h.Job.Sun.Longitude, 135.6, 135.9);
		Assert.Equal("render.image", Assert.Single(h.Modules));
		Hosts anim = Apply("make a year animation of 36 frames");
		Assert.Equal(RenderAnimation.Year, anim.Job.Render.AnimationKind);
		Assert.Equal(36, anim.Job.Render.AnimationFrames);
		Assert.Equal(RenderExportFormat.Usdz, Apply("export the scene to USDZ").Job.Render.ExportFormat);
		Assert.Equal(RenderLookMode.Raytraced, Apply("switch to the raytraced real time look").Job.Render.LookMode);
		Assert.Equal(RenderView.Street, Apply("render a draft image from street level").Job.Render.View);
	}

	[Fact]
	public void TheSiteReportOpensForTheChosenPlaceAndUnits()
	{
		Hosts h = Apply("give me the site report in imperial units for Nairobi, Kenya");
		Assert.Equal(EnvUnits.Imperial, h.Job.Env.Units);
		Assert.Equal(EnvPlaceMode.Manual, h.Job.Env.PlaceMode);
		Assert.InRange(h.Job.Env.Latitude, -1.4, -1.2);
		Assert.InRange(h.Job.Env.Longitude, 36.7, 36.9);
		Assert.False(h.Job.Env.OnlineConsent, "a request in words never gives the consent for the network");
		Assert.Equal("env.report", Assert.Single(h.Modules));
		Assert.Equal(EnvReportFormat.Json, Apply("give me the site report as json").Job.Env.ReportFormat);
		Assert.Equal(10, Apply("what is the weather in Kyoto, Japan for the next 10 days").Job.Env.ForecastDays);
	}

	[Fact]
	public void ThePlantSettingsReceiveTheLightTheGoalTheStyleAndTheCount()
	{
		Hosts h = Apply("design a garden for pollinators in rows with 12 plants in a shady spot");
		Dictionary<string, string> p = h.Plants.ToDictionary(kv => kv.Key, kv => kv.Value);
		Assert.Equal("shade", p["Site.Light"]);
		Assert.Equal("rows", p["Layout.Style"]);
		Assert.Equal("12", p["Plants.Count"]);
		Assert.Equal("true", p["Goals.Pollinators"]);
		Assert.Equal("plants.garden", Assert.Single(h.Modules));
	}

	[Fact]
	public void EverySettingTheSlotsCanProduceIsAcceptedByTheSettingsRulesAndTheMappingHasNoDeadPath()
	{
		OperationRegistry reg = OperationRegistry.CreateFull();
		foreach (string id in BuiltinOperations.ExpectedStubIds)
		{
			IntentOperation op = reg.Find(id);
			foreach (SlotSpec s in op.Slots)
			{
				IEnumerable<string> values;
				switch (s.Type)
				{
				case SlotType.Choice:
					values = s.Choices;
					break;
				case SlotType.Integer:
				case SlotType.Number:
					values = new[] { TextTools.Num(s.Min), TextTools.Num(s.Max) };
					break;
				case SlotType.Time:
					values = new[] { "00:00", "23:59" };
					break;
				case SlotType.Date:
					values = new[] { "2026-06-21" };
					break;
				default:
					values = new[] { "Kyoto, Japan", "35.01, 135.77", "Valparaiso, Chile" };
					break;
				}
				foreach (string v in values)
				{
					Dictionary<string, string> slots = new Dictionary<string, string> { [s.Key] = v };
					List<SettingChange> changes = IntentSettings.ForModule(id, slots);
					Assert.True(changes.Count > 0, id + " drops the slot " + s.Key + "=" + v);
					Assert.True(IntentSettings.Validate(changes) == null, id + " " + s.Key + "=" + v + ": " + IntentSettings.Validate(changes));
				}
			}
		}
		foreach (string setting in IntentSettings.TerrainSettingIds)
		{
			string[] values = setting == "solid" ? new[] { "true", "false" } : setting == "base" ? new[] { "Flat", "Shell", "Plinth", "Stepped" } : setting == "surface" ? new[] { "ExactGrid", "AdaptiveTin" } : setting == "accuracy" ? new[] { "0.02", "2" } : new[] { "2", "10" };
			foreach (string v in values)
			{
				Assert.Null(IntentSettings.Validate(IntentSettings.ForTerrainSet(setting, v)));
			}
		}
		Assert.NotNull(IntentSettings.Validate(IntentSettings.ForTerrainSet("exaggeration", "500")));
		Assert.NotNull(IntentSettings.Validate(IntentSettings.ForTerrainSet("exaggeration", "-1")));
	}

	[Fact]
	public void ThePlantChoicesOfTheMappingAreTheOnesOfThePlantTools()
	{
		OperationRegistry reg = OperationRegistry.CreateFull();
		SlotSpec light = reg.Find("plants.garden").Slots.Single(s => s.Key == "light");
		Assert.Equal(Terra.Plants.PlantsSettings.Lights, light.Choices);
		Assert.Equal(Terra.Plants.PlantsSettings.Moistures, reg.Find("plants.garden").Slots.Single(s => s.Key == "moisture").Choices);
		Assert.Equal(Terra.Plants.PlantsSettings.Soils, reg.Find("plants.garden").Slots.Single(s => s.Key == "soil").Choices);
		Assert.Equal(Terra.Plants.PlantsSettings.Styles, reg.Find("plants.garden").Slots.Single(s => s.Key == "style").Choices);
		foreach (string goal in reg.Find("plants.garden").Slots.Single(s => s.Key == "goal").Choices)
		{
			Assert.Contains(goal, Terra.Plants.PlantsSettings.GoalNames);
		}
		Terra.Plants.PlantsSettings ps = new Terra.Plants.PlantsSettings();
		foreach (SettingChange c in IntentSettings.ForModule("plants.garden", new Dictionary<string, string> { ["light"] = "part", ["moisture"] = "wet", ["soil"] = "acid", ["style"] = "grid", ["goal"] = "Food", ["count"] = "7" }))
		{
			ps.Set(c.Path, c.Value);
		}
		Assert.Equal("part", ps.Get("Site.Light"));
	}

	[Fact]
	public void TheLayerGroupsPickTheLayersOfTheGroupAndNeverHideWhatHoldsOtherThings()
	{
		string[] paths = { "Terrain", "Terrain::EXACT::VERIFIED", "Terrain::Base", "Terrain::Contours", "Terrain::Contours::Regular", "Terrain::Contours::Index", "Terrain::Contours::Labels", "Terrain::Grid", "Terrain::Trees", "Terrain Builder::Figures", "Terra Builder::City", "Terra Builder::City::Buildings" };
		Assert.True(LayerGroups.Matches("contours", "Terrain::Contours::Index"));
		Assert.True(LayerGroups.Matches("labels", "Terrain::Contours::Labels"));
		Assert.True(LayerGroups.Matches("buildings", "Terra Builder::City::Buildings"));
		Assert.True(LayerGroups.Matches("terrain", "Terrain::EXACT::VERIFIED"));
		Assert.False(LayerGroups.Matches("terrain", "Terrain::Contours"));
		Assert.False(LayerGroups.Matches("terrain", "Terrain::Base"));
		Assert.False(LayerGroups.Matches("contours", "Terrain::Grid"));
		// hiding the terrain does not hide the parent layer, which also holds the contours
		List<LayerGroups.Change> hide = LayerGroups.Plan("terrain", false, paths);
		Assert.DoesNotContain(hide, c => c.Path == "Terrain");
		Assert.Contains(hide, c => c.Path == "Terrain::EXACT::VERIFIED" && !c.Visible);
		// showing the trees also shows the layers above them
		List<LayerGroups.Change> show = LayerGroups.Plan("trees", true, paths);
		Assert.Contains(show, c => c.Path == "Terrain::Trees" && c.Visible);
		Assert.Contains(show, c => c.Path == "Terrain" && c.Visible);
		Assert.Equal(4, LayerGroups.Plan("contours", false, paths).Count);
		Assert.Empty(LayerGroups.Plan("all", false, paths));
		Assert.NotEmpty(LayerGroups.Plan("all", true, paths));
		Assert.Empty(LayerGroups.Plan("sun", false, paths));
		// every group has a plain name in both languages
		foreach (LayerGroups.Group g in LayerGroups.Groups)
		{
			Assert.True(g.Name.En.Length > 3 && g.Name.Fr.Length > 3, g.Id);
		}
	}

	[Fact]
	public void TheMacrosAreTheCommandsOfThePlugInThatExist()
	{
		string commands = string.Concat(Directory.GetFiles(IntentEval.Source("src/Terra.Plugin/Terra.Plugin"), "*.cs").Select(File.ReadAllText));
		List<string> ids = TerrainOps.Concat(BuiltinOperations.ExpectedStubIds).ToList();
		foreach (string id in ids)
		{
			string macro = TerrainMacros.MacroFor(id, new Dictionary<string, string>());
			if (id == "terrain.set" || id == "terrain.layers")
			{
				Assert.Equal("", macro);
				continue;
			}
			Assert.True(macro.Length > 1 && macro[0] == '_', id);
			string name = macro.Substring(1).Split(' ')[0];
			if (name == "Undo" || name == "Redo")
			{
				continue; // Rhino's own commands
			}
			Assert.Contains("EnglishName => \"" + name + "\"", commands);
		}
	}

	[Fact]
	public void TheRhinoShellOfTheNewHostsIsInThePlugInAndTheOperationsAreInTheHelp()
	{
		string hosts = File.ReadAllText(IntentEval.Source("src/Terra.Plugin/Terra.Plugin/IntentHosts.cs"), Encoding.UTF8);
		foreach (string must in new[] { "ITerrainIntentHost", "ISettingsIntentHost", "ILayerIntentHost", "TerrainMacros.MacroFor", "LayerGroups.Plan", "ScriptLauncher.Defer" })
		{
			Assert.Contains(must, hosts);
		}
		OperationRegistry reg = OperationRegistry.CreateFull();
		string help = HelpText.Build(reg, "", Lang.En);
		foreach (string id in TerrainOps)
		{
			Assert.Contains(reg.Find(id).Name.En, help);
		}
		Assert.Contains("Terrain:", help);
		Assert.DoesNotContain("not available yet", help);
	}

	// ---- the held-out sets of this round and the dev sets ------------------------------------------------------------------------------------------------------------------

	public const string EnglishSha256 = "233d5edc4568fd5644c4130a91d1209ad1a57a4bb87cb5b5b7977a2789b3dc5e";

	public const string FrenchSha256 = "6eae1a2dd29dcc1e8d8554dd99cc4135a72a474e7bbdf8975da7fa02e691f11b";

	private static string Hash(string rel)
	{
		using (SHA256 sha = SHA256.Create())
		{
			return string.Concat(sha.ComputeHash(File.ReadAllBytes(IntentEval.Source(rel))).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
		}
	}

	[Fact]
	public void TheRoundThreeHeldOutSetsAreFrozenWellFormedAndNewAndTheirOneRunIsRecorded()
	{
		Assert.Equal(EnglishSha256, Hash("tests/Terra.Tests.Unit/Intent/Data/heldout3_en.txt"));
		Assert.Equal(FrenchSha256, Hash("tests/Terra.Tests.Unit/Intent/Data/heldout3_fr.txt"));
		List<EvalCase> en = IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout3_en.txt", "en");
		List<EvalCase> fr = IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout3_fr.txt", "fr");
		Assert.True(en.Count >= 60 && fr.Count >= 60, en.Count + " / " + fr.Count);
		foreach (EvalCase c in en.Concat(fr))
		{
			Assert.Matches("^(ACT|ASK|NOP|NA)\\b", c.Expected);
		}
		foreach (List<EvalCase> set in new[] { en, fr })
		{
			foreach (string op in TerrainOps.Concat(BuiltinOperations.ExpectedStubIds))
			{
				Assert.Contains(set, c => c.Expected.Contains(op));
			}
			Assert.True(set.Count(c => c.Expected.StartsWith("NOP", StringComparison.Ordinal)) >= 4);
			Assert.True(set.Count(c => c.Expected.StartsWith("ASK", StringComparison.Ordinal)) >= 3);
		}
		// no phrase of this round is in an earlier set, nor in the dev sets of this round
		HashSet<string> earlier = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string f in new[] { "dev_en", "dev_fr", "heldout_en", "heldout_fr", "heldout2_en", "heldout2_fr", "dev_fixj_en", "dev_fixj_fr", "dev_qc1_en", "dev_qc1_fr", "dev_fixl_en", "dev_fixl_fr" })
		{
			foreach (EvalCase c in IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/" + f + ".txt", f.EndsWith("fr", StringComparison.Ordinal) ? "fr" : "en"))
			{
				earlier.Add(c.Text);
			}
		}
		Assert.DoesNotContain(en.Concat(fr), c => earlier.Contains(c.Text));
		string run = File.ReadAllText(IntentEval.Source("docs/INTENT_HELDOUT_ROUND3_RUN.txt"), Encoding.UTF8);
		Assert.Contains("HELD-OUT ROUND 3 EN: ", run);
		Assert.Contains("HELD-OUT ROUND 3 FR: ", run);
		string doc = File.ReadAllText(IntentEval.Source("docs/INTENT_HELDOUT.md"), Encoding.UTF8);
		Assert.Contains(EnglishSha256, doc);
		Assert.Contains(FrenchSha256, doc);
		Assert.Contains("written by the fixer", doc);
	}

	/// <summary>On request only (INTENT_HELDOUT_RUN=1): runs the round-three sets against the full registry. The first run is in docs/INTENT_HELDOUT_ROUND3_RUN.txt; a later score measures memory, not generalisation.</summary>
	[Fact]
	public void RoundThreeRunWhenAsked()
	{
		string outPath = Environment.GetEnvironmentVariable("INTENT_HELDOUT3_OUT");
		if (string.IsNullOrEmpty(outPath))
		{
			return;
		}
		IntentEngine engine = Full();
		List<EvalResult> en = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout3_en.txt", "en"), engine);
		List<EvalResult> fr = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout3_fr.txt", "fr"), engine);
		File.WriteAllText(outPath, IntentEval.Summary("HELD-OUT ROUND 3 EN", en, true) + IntentEval.Summary("HELD-OUT ROUND 3 FR", fr, true));
	}

	[Fact]
	public void TheRoundLDevSetsAreAllRightAndNothingIsConfidentlyWrong()
	{
		IntentEngine engine = Full();
		List<EvalResult> all = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_fixl_en.txt", "en"), engine).Concat(IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_fixl_fr.txt", "fr"), engine)).ToList();
		Assert.True(all.Count >= 180, "dev phrases of round L: " + all.Count);
		string report = IntentEval.Summary("DEV L", all, true);
		Assert.True(all.All(r => r.Right), report);
		Assert.Equal(0, all.Count(r => r.Verdict == Verdict.ConfidentlyWrong));
		foreach (string op in TerrainOps.Concat(BuiltinOperations.ExpectedStubIds))
		{
			Assert.Contains(all, r => r.Case.Expected.Contains(op));
		}
	}

	[Fact]
	public void TheEarlierDevSetsStillPassWithTheNewOperationsRegistered()
	{
		IntentEngine engine = new IntentEngine();
		List<EvalResult> all = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_en.txt", "en"), engine).Concat(IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_fr.txt", "fr"), engine)).ToList();
		Assert.True(all.All(r => r.Right), IntentEval.Summary("DEV", all, true));
	}

	// ---- the command line ---------------------------------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void TheCommandLineKnowsTheEnvironmentPlantsAndRenderModulesLikeTheWordsCommand()
	{
		string dir = FixLKit.NewFolder("do");
		try
		{
			var r = FixLKit.Run(dir, "do", "render an image in 4K at noon in Kyoto, Japan");
			Assert.Equal(0, r.Code);
			Assert.Contains("render.image", r.Out);
			Assert.Contains("width=3840", r.Out);
			Assert.Contains("time=12:00", r.Out);
			Assert.DoesNotContain("being built", r.Out + r.Err);
			Assert.Contains("TerrainRenderImage", r.Out);
			var site = FixLKit.Run(dir, "do", "give me the site report for Bern");
			Assert.Equal(0, site.Code);
			Assert.Contains("env.report", site.Out);
			var garden = FixLKit.Run(dir, "do", "design a garden for pollinators with 12 plants");
			Assert.Equal(0, garden.Code);
			Assert.Contains("plants.garden", garden.Out);
			Assert.Contains("count=12", garden.Out);
			var fr = FixLKit.Run(dir, "do", "exporte le terrain en STL", "--lang", "fr");
			Assert.Equal(0, fr.Code);
			Assert.Contains("terrain.export", fr.Out);
			Assert.Contains("décision : agir", fr.Out);
			Assert.Contains("Voici ce que je vais faire", fr.Out);
			Assert.DoesNotContain("decision:", fr.Out);
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}
}
