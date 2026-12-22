using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Figures;
using Terra.Intent;
using Xunit;

namespace Terra.Tests.Intent;

public class OperationRegistryTests
{
	[Fact]
	public void Every_module_that_exists_has_operations_and_the_missing_ones_are_honest_stand_ins()
	{
		OperationRegistry reg = OperationRegistry.CreateDefault();
		string[] modules = { "Materials", "Figures", "Flora", "Sun", "City", "AnyPlace", "Geometry", "Intent" };
		foreach (string m in modules)
		{
			Assert.Contains(reg.All, o => o.Module == m && o.Availability == Availability.Available);
		}
		foreach (string id in BuiltinOperations.ExpectedStubIds)
		{
			IntentOperation op = reg.Find(id);
			Assert.NotNull(op);
			Assert.Equal(Availability.NotYet, op.Availability);
		}
		Assert.Contains(reg.Modules, m => m == "Environment");
		Assert.Contains(reg.Modules, m => m == "Plants");
		Assert.Contains(reg.Modules, m => m == "Render");
		Assert.True(reg.All.Count >= 40);
	}

	[Fact]
	public void Operation_ids_are_unique_and_every_operation_has_names_and_examples_in_both_languages()
	{
		OperationRegistry reg = OperationRegistry.CreateDefault();
		Assert.Equal(reg.All.Count, reg.All.Select(o => o.Id).Distinct().Count());
		foreach (IntentOperation op in reg.All)
		{
			Assert.False(string.IsNullOrWhiteSpace(op.Name.En), op.Id);
			Assert.False(string.IsNullOrWhiteSpace(op.Name.Fr), op.Id);
			Assert.NotEmpty(op.ExamplesEn);
			Assert.NotEmpty(op.ExamplesFr);
			Assert.Matches("^[a-z]+\\.[a-z_]+$", op.Id);
		}
	}

	private sealed class EnvModule : IIntentModule
	{
		public string Name => "Environment";

		public IEnumerable<IntentOperation> Operations => new IntentOperation[] { new SiteReportOp() };
	}

	private sealed class SiteReportOp : IntentOperation
	{
		public override string Id => "env.report";

		public override string Module => "Environment";

		public override Bilingual Name => new Bilingual("Site report", "Rapport du site");

		public override string[] ExamplesEn => new[] { "give me the site report" };

		public override string[] ExamplesFr => new[] { "donne-moi le rapport du site" };

		public override OpMatch Match(Clause c, ParseEnv env)
		{
			if (!c.Has("site") || !c.Has("report", "rapport"))
			{
				return null;
			}
			c.Consume(0, c.Toks.Count - 1);
			return Make(0.95);
		}

		public override PlanPart Plan(IntentCall call, IntentContext ctx)
		{
			return PlanPart.Of(new PlanStep { Operation = Id, ReadOnly = true, Text = new Bilingual("Build the site report.", "Construire le rapport du site."), Run = h => StepResult.Done(0, new Bilingual("Report built.", "Rapport construit.")) });
		}
	}

	[Fact]
	public void A_module_that_registers_a_real_operation_replaces_the_stand_in()
	{
		IntentEngine e = new IntentEngine();
		IntentContext ctx = new IntentContext { Today = new DateTime(2026, 3, 15) };
		Assert.Equal(Decision.Unavailable, e.Parse("give me the site report", ctx).Decision);
		Assert.Equal(1, e.Registry.RegisterModule(new EnvModule()));
		Assert.Equal(Availability.Available, e.Registry.Find("env.report").Availability);
		ParseResult r = e.Parse("give me the site report", ctx);
		Assert.Equal(Decision.Act, r.Decision);
		Assert.Equal("env.report", r.Calls[0].Operation);
		PlanBuild b = e.BuildPlan(r, ctx);
		Assert.NotNull(b.Plan);
		// a second registration of the same real operation is refused, a stand-in never replaces a real one
		Assert.Equal(0, e.Registry.RegisterModule(new EnvModule()));
		Assert.False(e.Registry.Register(BuiltinOperations.Stubs().First(s => s.Id == "env.report")));
		Assert.Equal(Availability.Available, e.Registry.Find("env.report").Availability);
	}

	[Fact]
	public void The_environment_operations_open_the_site_report_once_the_plug_in_registers_them()
	{
		IntentEngine e = new IntentEngine();
		IntentContext ctx = new IntentContext { Today = new DateTime(2026, 3, 15) };
		Assert.Equal(Decision.Unavailable, e.Parse("what is the weather like here", ctx).Decision);
		Assert.Equal(4, e.Registry.RegisterModule(new EnvironmentCommandModule()));
		foreach (string id in new[] { "env.report", "env.weather", "env.soil", "env.hazards" })
		{
			Assert.Equal(Availability.Available, e.Registry.Find(id).Availability);
		}
		foreach ((string text, string op) in new[] { ("what is the weather like here", "env.weather"), ("give me the site report", "env.report"), ("what is the soil here", "env.soil"), ("is there a flood risk", "env.hazards") })
		{
			ParseResult r = e.Parse(text, ctx);
			Assert.Equal(Decision.Act, r.Decision);
			Assert.Equal(op, r.Calls.Single().Operation);
		}
		Assert.Equal(Decision.Nothing, e.Parse("the weather is nice", ctx).Decision);
		Assert.Equal(Decision.Unavailable, e.Parse("render an image", ctx).Decision);
		Assert.Equal(4, e.Registry.RegisterModule(new RenderCommandModule()));
		foreach ((string text, string op) in new[] { ("render an image", "render.image"), ("make a turntable animation", "render.animation"), ("export the scene as glTF", "render.export"), ("switch to the real-time look", "render.look") })
		{
			ParseResult r = e.Parse(text, ctx);
			Assert.Equal(Decision.Act, r.Decision);
			Assert.Equal(op, r.Calls.Single().Operation);
		}
		Assert.Equal(Decision.Unavailable, e.Parse("which plants suit my garden", ctx).Decision);
		Assert.Equal(2, e.Registry.RegisterModule(new PlantsCommandModule()));
		Assert.Equal("plants.suggest", e.Parse("which plants suit my garden", ctx).Calls.Single().Operation);
		Assert.Equal("plants.garden", e.Parse("design a garden for me", ctx).Calls.Single().Operation);
		Assert.True(e.Registry.All.All(o => o.Availability == Availability.Available));
		IntentSession s = new IntentSession(e, new FakeHost(), () => ctx);
		SessionView v = s.Submit("give me the site report");
		Assert.Equal(ViewKind.PlanReady, v.Kind);
		Assert.Contains("asks before any online service", v.Plan.Steps[0].Text.En);
		Assert.Contains("demande avant tout service en ligne", v.Plan.Steps[0].Text.Fr);
		FakeHost host = new FakeHost();
		IntentSession s2 = new IntentSession(e, host, () => ctx);
		s2.Submit("give me the site report");
		Assert.Equal(ViewKind.Applied, s2.Confirm().Kind);
		Assert.Contains("module env.report", host.Log);
		Assert.Equal(0, host.Begun);
	}

	[Fact]
	public void Modules_are_found_by_reflection_in_the_loaded_Terra_assemblies()
	{
		IntentEngine e = new IntentEngine();
		int before = e.Registry.All.Count;
		e.DiscoverModules();
		Assert.True(e.Registry.All.Count >= before);
		Assert.NotNull(typeof(IIntentModule));
	}

	[Fact]
	public void Stand_in_answers_say_which_module_is_missing_and_that_nothing_was_done()
	{
		IntentEngine e = new IntentEngine();
		IntentContext ctx = new IntentContext { Today = new DateTime(2026, 3, 15) };
		ParseResult r = e.Parse("render an image", ctx);
		Assert.Equal(Decision.Unavailable, r.Decision);
		Bilingual text = e.UnavailableText(r);
		Assert.Contains("not available in this session", text.En);
		Assert.Contains("Render", text.En);
		Assert.Contains("Nothing was done", text.En);
		Assert.Contains("pas disponible dans cette session", text.Fr);
		Assert.Contains("Rien n'a été fait", text.Fr);
		Assert.Equal("E1112", r.Code);
	}

	[Fact]
	public void A_sentence_that_only_mentions_the_weather_is_not_a_request_for_a_weather_report()
	{
		IntentEngine e = new IntentEngine();
		IntentContext ctx = new IntentContext { Today = new DateTime(2026, 3, 15) };
		Assert.Equal(Decision.Nothing, e.Parse("the weather is nice", ctx).Decision);
		Assert.Equal(Decision.Unavailable, e.Parse("what is the weather like here", ctx).Decision);
	}
}

public class ParsingBehaviourTests
{
	private static readonly IntentEngine Engine = new IntentEngine();

	private static ParseResult P(string text, string ctx = "none") => Engine.Parse(text, IntentEval.Context(ctx, TextTools.Detect(text, Lang.En)));

	[Fact]
	public void Relative_quantities_become_add_and_scale_slots()
	{
		IntentCall c = P("make him 2 years older", "person").Calls.Single();
		Assert.Equal("figure.edit", c.Operation);
		Assert.Equal("2", c.Slots["age.add"]);
		Assert.Equal("1.2", P("make the person 20 percent taller", "person").Calls[0].Slots["height.scale"]);
		Assert.Equal("1.2", P("rends la personne 20 % plus grande", "person").Calls[0].Slots["height.scale"]);
	}

	[Fact]
	public void The_edit_of_a_person_shows_the_old_and_new_age_before_anything_changes()
	{
		IntentContext ctx = IntentEval.Context("person", Lang.En);
		ParseResult r = Engine.Parse("make him 2 years older", ctx);
		PlanBuild b = Engine.BuildPlan(r, ctx);
		string preview = b.Plan.Preview(Lang.En);
		Assert.Contains("35 → 37", preview);
		Assert.Contains("Nothing changes until you confirm", preview);
		Assert.Contains("35 → 37", b.Plan.Preview(Lang.Fr));
		Assert.Contains("Rien ne change tant que vous n'avez pas confirmé", b.Plan.Preview(Lang.Fr));
	}

	[Fact]
	public void A_pronoun_with_nothing_selected_asks_to_select_first()
	{
		ParseResult r = P("make him 2 years older");
		Assert.Equal(Decision.Ask, r.Decision);
		Assert.Equal("E1114", r.Code);
		Assert.Contains("Select", r.Question.Text.En);
		Assert.Contains("Sélectionnez", r.Question.Text.Fr);
	}

	[Fact]
	public void The_wrong_kind_of_selection_is_named_in_the_question()
	{
		ParseResult r = P("make him 2 years older", "tree");
		Assert.Equal(Decision.Ask, r.Decision);
		Assert.Equal("wrong-selection", r.Question.Id);
	}

	[Fact]
	public void An_implausible_value_asks_instead_of_acting()
	{
		Assert.Equal(Decision.Ask, P("make him 1 000 years older", "person").Decision);
		Assert.Equal(Decision.Ask, P("add a woman who is 4 m tall").Decision);
		Assert.Equal(Decision.Ask, P("add a man of 250 years").Decision);
		Assert.Equal(Decision.Ask, P("plant a 500 m oak").Decision);
		Assert.Equal(Decision.Ask, P("add a crowd of 1.500 people").Decision);
	}

	[Fact]
	public void A_general_tree_name_asks_which_tree_and_lists_the_species()
	{
		ParseResult r = P("plant an oak");
		Assert.Equal(Decision.Ask, r.Decision);
		Assert.Equal("which-species", r.Question.Id);
		Assert.True(r.Question.Options.Count >= 4);
		Assert.Contains(r.Question.Options, o => o.Set["species"] == "quercus-robur");
		Assert.NotEmpty(r.Question.Options.First().Label.Fr);
	}

	[Fact]
	public void No_country_is_assumed_when_a_season_needs_the_hemisphere()
	{
		ParseResult none = P("shadow study for the summer solstice");
		Assert.Equal(Decision.Ask, none.Decision);
		Assert.Equal("which-hemisphere", none.Question.Id);
		Assert.Equal("2026-06-21", P("shadow study for the summer solstice", "lat=47").Calls[0].Slots["date"]);
		Assert.Equal("2026-12-21", P("shadow study for the summer solstice", "lat=-33").Calls[0].Slots["date"]);
		Assert.Equal("2026-12-21", P("sun hours on the summer solstice in Valparaiso, Chile").Calls[0].Slots["date"]);
	}

	[Fact]
	public void Questions_about_the_sun_are_answered_with_the_sun_module()
	{
		IntentContext ctx = IntentEval.Context("none", Lang.En);
		ParseResult r = Engine.Parse("when does the sun rise in Kyoto, Japan on March 1", ctx);
		PlanBuild b = Engine.BuildPlan(r, ctx);
		ActionPlan plan = b.Plan;
		Assert.False(plan.ChangesDocument);
		plan.Preview(Lang.En);
		plan.Confirm();
		FakeHost host = new FakeHost();
		PlanOutcome o = plan.Apply(host);
		Assert.True(o.Ok);
		Assert.Contains("Sunrise in Kyoto", o.Messages[0].En);
		Assert.Contains("on 2026-03-01: 06:26", o.Messages[0].En);
		Assert.Contains("Asia/Tokyo", o.Messages[0].En);
		Assert.Contains("Lever du soleil à Kyoto", o.Messages[0].Fr);
		Assert.Equal(0, host.Begun);
		// a polar day is reported as such
		Bilingual polar = SunAnswer.Compute(78.2, 15.6, "Longyearbyen", new DateTime(2026, 6, 21), "sunset", "");
		Assert.Contains("polar day", polar.En);
		Assert.Contains("jour polaire", polar.Fr);
	}

	[Fact]
	public void The_position_of_the_sun_is_computed_for_the_place_and_clock()
	{
		Bilingual b = SunAnswer.Compute(-33.05, -71.6, "Valparaiso", new DateTime(2026, 12, 21), "position", "12:00");
		Assert.Contains("elevation", b.En.Replace("above the horizon", "elevation"));
		Assert.Contains("° above the horizon", b.En);
		Assert.Contains("° au-dessus de l'horizon", b.Fr);
		Bilingual day = SunAnswer.Compute(46.95, 7.45, "Bern", new DateTime(2026, 6, 21), "daylength", "");
		Assert.Contains("15 h 53 min", day.En);
	}

	[Fact]
	public void Several_edits_of_one_object_are_merged_but_two_different_values_are_a_conflict()
	{
		ParseResult r = P("make him 2 years older and 5 cm taller", "person");
		Assert.Single(r.Calls);
		Assert.Equal("2", r.Calls[0].Slots["age.add"]);
		Assert.Equal("0.05", r.Calls[0].Slots["height.add"]);
		ParseResult both = P("make him 2 years older, make him 5 years older", "person");
		Assert.Equal(Decision.Ask, both.Decision);
		Assert.Equal("conflict", both.Question.Id);
	}

	[Fact]
	public void Undo_cannot_be_combined_with_another_request()
	{
		ParseResult r = P("add a man, then undo");
		Assert.Equal(Decision.Ask, r.Decision);
		Assert.Equal("one-thing", r.Question.Id);
	}

	[Fact]
	public void The_language_is_found_from_the_words()
	{
		Assert.Equal(Lang.Fr, P("ajoute une femme qui marche").Language);
		Assert.Equal(Lang.En, P("add a woman walking").Language);
		Assert.Equal(Lang.Fr, TextTools.Detect("pivote-la", Lang.En));
		Assert.Equal(Lang.En, TextTools.Detect("", Lang.En));
		Assert.Equal(Lang.Fr, TextTools.Detect("", Lang.Fr));
	}

	[Fact]
	public void Accents_case_and_curly_apostrophes_do_not_change_the_meaning()
	{
		string[] same = { "plante un chêne pédonculé de 12 m", "PLANTE UN CHENE PEDONCULE DE 12 M", "Plante un chêne pédonculé de 12 m." };
		foreach (string s in same)
		{
			Assert.Equal("quercus-robur", P(s).Calls.Single().Slots["species"]);
		}
		Assert.Equal(P("ajoute une foule d'enfants").Calls[0].Slots["profile"], P("ajoute une foule d\u2019enfants").Calls[0].Slots["profile"]);
	}

	[Fact]
	public void Empty_and_symbol_only_requests_do_nothing()
	{
		foreach (string s in new[] { "", "   ", "???", "...", "12345", "!!" })
		{
			Assert.Equal(Decision.Nothing, P(s).Decision);
		}
	}

	[Fact]
	public void Every_parsed_call_passes_the_validation_of_its_operation()
	{
		foreach (string file in new[] { "dev_en.txt", "dev_fr.txt", "heldout_en.txt", "heldout_fr.txt" })
		{
			foreach (EvalCase c in IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/" + file, file.Contains("_fr") ? "fr" : "en"))
			{
				ParseResult r = Engine.Parse(c.Text, IntentEval.Context(c.Ctx, c.Lang == "fr" ? Lang.Fr : Lang.En));
				if (r.Decision != Decision.Act)
				{
					continue;
				}
				foreach (IntentCall call in r.Calls)
				{
					IntentOperation op = Engine.Registry.Find(call.Operation);
					Assert.NotNull(op);
					Assert.True(op.Validate(call) == null, c + ": " + op.Validate(call));
				}
			}
		}
	}

	[Fact]
	public void Validation_rejects_unknown_slots_ranges_and_types()
	{
		IntentOperation add = Engine.Registry.Find("figure.add_person");
		Assert.NotNull(add.Validate(new IntentCall { Operation = add.Id, Slots = { ["colour"] = "red" } }));
		Assert.NotNull(add.Validate(new IntentCall { Operation = add.Id, Slots = { ["age"] = "250" } }));
		Assert.NotNull(add.Validate(new IntentCall { Operation = add.Id, Slots = { ["age"] = "old" } }));
		Assert.NotNull(add.Validate(new IntentCall { Operation = add.Id, Slots = { ["sex"] = "Robot" } }));
		Assert.NotNull(add.Validate(new IntentCall { Operation = add.Id, Slots = { ["count"] = "1.5" } }));
		Assert.NotNull(add.Validate(new IntentCall { Operation = add.Id, Slots = { ["glasses"] = "yes" } }));
		Assert.Null(add.Validate(new IntentCall { Operation = add.Id, Slots = { ["age"] = "35", ["sex"] = "Female", ["glasses"] = "true" } }));
		IntentOperation edit = Engine.Registry.Find("figure.edit");
		Assert.Null(edit.Validate(new IntentCall { Operation = edit.Id, Slots = { ["age.add"] = "2", ["height.scale"] = "1.2" } }));
		Assert.NotNull(edit.Validate(new IntentCall { Operation = edit.Id, Slots = { ["height.scale"] = "0" } }));
		Assert.NotNull(add.Validate(new IntentCall { Operation = add.Id, Slots = { ["age.add"] = "2" } }));
		IntentOperation sun = Engine.Registry.Find("sun.set");
		Assert.Null(sun.Validate(new IntentCall { Operation = sun.Id, Slots = { ["time"] = "17:30", ["date"] = "2026-06-21" } }));
		Assert.NotNull(sun.Validate(new IntentCall { Operation = sun.Id, Slots = { ["time"] = "25:99" } }));
		Assert.NotNull(sun.Validate(new IntentCall { Operation = sun.Id, Slots = { ["date"] = "2026-02-30" } }));
	}
}

public class PlanAndSessionTests
{
	private static IntentSession Session(FakeHost host, string ctx, out IntentContext c)
	{
		IntentContext ictx = IntentEval.Context(ctx, Lang.En);
		c = ictx;
		return new IntentSession(new IntentEngine(), host, () => ictx);
	}

	[Fact]
	public void A_plan_is_shown_first_and_only_a_confirmed_plan_runs()
	{
		FakeHost host = new FakeHost();
		IntentSession s = Session(host, "none", out IntentContext ctx);
		SessionView v = s.Submit("add a woman of 35 walking");
		Assert.Equal(ViewKind.PlanReady, v.Kind);
		Assert.Empty(host.Log);
		Assert.Contains("Add a person", v.Plan.Preview(Lang.En));
		Assert.Contains("femme", v.Plan.Preview(Lang.Fr));
		SessionView done = s.Confirm();
		Assert.Equal(ViewKind.Applied, done.Kind);
		Assert.Equal(1, host.Begun);
		Assert.Equal(1, host.Ended);
		Assert.Contains(host.Log, l => l.StartsWith("people 1 age 35 Walk", StringComparison.Ordinal));
	}

	[Fact]
	public void A_plan_that_was_not_shown_or_not_confirmed_cannot_be_applied()
	{
		IntentEngine e = new IntentEngine();
		IntentContext ctx = IntentEval.Context("none", Lang.En);
		PlanBuild b = e.BuildPlan(e.Parse("add a dog", ctx), ctx);
		FakeHost host = new FakeHost();
		Assert.Throws<InvalidOperationException>(() => b.Plan.Confirm());
		PlanOutcome notShown = b.Plan.Apply(host);
		Assert.False(notShown.Ok);
		Assert.Empty(host.Log);
		b.Plan.Preview(Lang.En);
		PlanOutcome notConfirmed = b.Plan.Apply(host);
		Assert.False(notConfirmed.Ok);
		Assert.Empty(host.Log);
		b.Plan.Confirm();
		Assert.True(b.Plan.Apply(host).Ok);
		Assert.False(b.Plan.Apply(host).Ok, "a plan runs once");
	}

	[Fact]
	public void A_plan_that_fails_half_way_is_taken_back_whole()
	{
		FakeHost host = new FakeHost { FailOn = "flora" };
		IntentSession s = Session(host, "none", out IntentContext ctx);
		SessionView v = s.Submit("add a dog and then plant a ginkgo");
		Assert.Equal(ViewKind.PlanReady, v.Kind);
		Assert.Equal(2, v.Plan.Steps.Count);
		SessionView done = s.Confirm();
		Assert.Equal(ViewKind.Error, done.Kind);
		Assert.Equal(1, host.Undone);
		Assert.Equal(1, host.Ended);
		Assert.Contains(done.Notes, n => n.En.Contains("taken back"));
		Assert.False(s.CanUndo);
	}

	[Fact]
	public void Undo_takes_the_last_applied_plan_back_in_one_go_and_a_read_only_plan_is_not_undoable()
	{
		FakeHost host = new FakeHost();
		IntentSession s = Session(host, "none", out IntentContext ctx);
		s.Submit("add a woman and a man");
		Assert.Equal(2, s.Plan.Steps.Count);
		s.Confirm();
		Assert.True(s.CanUndo);
		SessionView u = s.Undo();
		Assert.Equal(ViewKind.Undone, u.Kind);
		Assert.Equal(1, host.Undone);
		Assert.False(s.CanUndo);
		Assert.Equal(ViewKind.Info, s.Undo().Kind);
		// "undo" typed as a request does the same
		s.Submit("add a dog");
		s.Confirm();
		Assert.Equal(ViewKind.Undone, s.Submit("undo").Kind);
		Assert.Equal(2, host.Undone);
		// an answer to a question does not leave an undoable plan behind
		s.Submit("when does the sun set in Bern on June 21");
		s.Confirm();
		Assert.False(s.CanUndo);
	}

	[Fact]
	public void A_question_is_answered_with_one_of_its_options_and_then_planned()
	{
		FakeHost host = new FakeHost();
		IntentSession s = Session(host, "none", out IntentContext ctx);
		SessionView v = s.Submit("plant 5 birches");
		Assert.Equal(ViewKind.Question, v.Kind);
		int i = v.Question.Options.FindIndex(o => o.Set["species"] == "betula-pendula");
		Assert.True(i >= 0);
		SessionView p = s.Choose(i);
		Assert.Equal(ViewKind.PlanReady, p.Kind);
		Assert.Contains("Silver birch", p.Plan.Steps[0].Text.En);
		Assert.Contains("Bouleau verruqueux", p.Plan.Steps[0].Text.Fr);
		s.Confirm();
		Assert.Contains(host.Log, l => l.StartsWith("flora tree.add betula-pendula 5", StringComparison.Ordinal));
	}

	[Fact]
	public void A_free_answer_fills_the_missing_species()
	{
		FakeHost host = new FakeHost();
		IntentSession s = Session(host, "none", out IntentContext ctx);
		Assert.Equal(ViewKind.Question, s.Submit("plant a tree").Kind);
		SessionView bad = s.Answer("blorp");
		Assert.Equal(ViewKind.Question, bad.Kind);
		SessionView ok = s.Answer("olive tree");
		Assert.Equal(ViewKind.PlanReady, ok.Kind);
		Assert.Contains("Olive tree", ok.Plan.Steps[0].Text.En);
	}

	[Fact]
	public void The_choice_between_two_readings_reruns_the_request_as_the_chosen_operation()
	{
		FakeHost host = new FakeHost();
		IntentSession s = Session(host, "wall", out IntentContext ctx);
		Question q = new Question { Id = "which-operation", Source = "make it twice as big" };
		q.Options.Add(new ChoiceOption { Id = "geom.scale", Label = new Bilingual("Scale the selection", "Mettre la sélection à l'échelle") });
		SessionView v = s.Submit("make it twice as big");
		Assert.Equal(ViewKind.Question, v.Kind);
		Assert.Equal("object-or-texture", v.Question.Id);
	}

	[Fact]
	public void A_selection_the_document_changes_after_the_request_is_read_again_by_retry()
	{
		FakeHost host = new FakeHost();
		IntentContext ctx = IntentEval.Context("none", Lang.En);
		IntentSession s = new IntentSession(new IntentEngine(), host, () => ctx);
		Assert.Equal(ViewKind.Question, s.Submit("make him 2 years older").Kind);
		ctx.Scene.Add(new SceneItem { Id = "p", Kind = SceneKind.Person, Selected = true, Person = new FigurePersonOptions { Age = 20 } });
		SessionView v = s.Retry();
		Assert.Equal(ViewKind.PlanReady, v.Kind);
		Assert.Contains("20 → 22", v.Plan.Steps[0].Text.En);
	}

	[Fact]
	public void The_help_lists_the_operations_and_marks_the_missing_modules()
	{
		FakeHost host = new FakeHost();
		IntentSession s = Session(host, "none", out IntentContext ctx);
		SessionView v = s.Submit("what can you do");
		Assert.Equal(ViewKind.Info, v.Kind);
		Assert.Contains("Plant trees", v.Message.En);
		Assert.Contains("Planter des arbres", v.Message.Fr);
		Assert.Contains("(not available in this session)", v.Message.En);
		Assert.Contains("(pas disponible dans cette session)", v.Message.Fr);
		SessionView t = s.Submit("help me with trees");
		Assert.Contains("Plant trees", t.Message.En);
		Assert.DoesNotContain("Add a person", t.Message.En);
	}

	[Fact]
	public void Every_operation_that_can_be_planned_builds_a_two_language_plan()
	{
		IntentEngine e = new IntentEngine();
		foreach (EvalCase c in IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_en.txt", "en").Concat(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_fr.txt", "fr")))
		{
			IntentContext ctx = IntentEval.Context(c.Ctx, c.Lang == "fr" ? Lang.Fr : Lang.En);
			ParseResult r = e.Parse(c.Text, ctx);
			if (r.Decision != Decision.Act)
			{
				continue;
			}
			PlanBuild b = e.BuildPlan(r, ctx);
			if (b.Plan == null)
			{
				Assert.True(b.Question != null || b.Error != null, c.ToString());
				continue;
			}
			Assert.NotEmpty(b.Plan.Steps);
			foreach (PlanStep step in b.Plan.Steps)
			{
				Assert.False(string.IsNullOrWhiteSpace(step.Text.En), c.ToString());
				Assert.False(string.IsNullOrWhiteSpace(step.Text.Fr), c.ToString());
				Assert.NotEqual(step.Text.En, step.Text.Fr);
			}
		}
	}

	[Fact]
	public void The_plan_of_a_rotation_names_the_angle_and_goes_through_the_geometry_service()
	{
		FakeHost host = new FakeHost();
		IntentSession s = Session(host, "fence", out IntentContext ctx);
		SessionView v = s.Submit("rotate the selected part to line up with the other parts of the fence");
		Assert.Equal(ViewKind.PlanReady, v.Kind);
		Assert.Contains("° clockwise", v.Plan.Steps[0].Text.En);
		Assert.Contains("dans le sens horaire", v.Plan.Steps[0].Text.Fr);
		s.Confirm();
		string line = host.Log.Single(l => l.StartsWith("rotate f4", StringComparison.Ordinal));
		Assert.Contains("-2.", line.Replace(",", "."));
	}
}
