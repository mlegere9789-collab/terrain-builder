using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Terra.Core;
using Terra.Intent;
using Xunit;

namespace Terra.Tests.Intent;

[Xunit.Collection("Localization")]
internal sealed class FakeClient : ILlmClient
{
	public int Calls;

	public List<string> Bodies = new List<string>();

	public List<string> Keys = new List<string>();

	public string Answer = "{\"calls\":[],\"question\":\"which?\"}";

	public bool Throw;

	public string Complete(LlmRequest request, string apiKey, int timeoutSeconds, CancellationToken ct)
	{
		Calls++;
		Bodies.Add(request.Body);
		Keys.Add(apiKey);
		if (Throw)
		{
			throw new InvalidOperationException("offline");
		}
		return Answer;
	}
}

[Xunit.Collection("Localization")]
public class LlmFrontEndTests
{
	private static IntentOptions Ready()
	{
		IntentOptions o = new IntentOptions { LlmEnabled = true };
		LlmDisclosure.Agree(o); // the agreement is tied to the address and the model
		return o;
	}

	private static IntentContext Ctx() => IntentEval.Context("none", Lang.En);

	[Fact]
	public void Nothing_is_sent_unless_every_condition_holds()
	{
		FakeClient client = new FakeClient();
		IntentEngine engine = new IntentEngine();
		IntentOptions o = new IntentOptions();
		string key = "sk-test";
		LlmAssist assist = new LlmAssist(() => o, () => key, client);
		ParseResult unclear = engine.Parse("please sort out the thing near the whatsit", Ctx());
		Assert.Equal(Decision.Nothing, unclear.Decision);
		// off by default
		Assert.Equal(LlmState.Off, assist.State);
		Assert.Null(assist.TryAssist("x", engine.Registry, Ctx(), unclear, CancellationToken.None));
		// switched on but not agreed
		o.LlmEnabled = true;
		Assert.Equal(LlmState.NoConsent, assist.State);
		Assert.Null(assist.TryAssist("x", engine.Registry, Ctx(), unclear, CancellationToken.None));
		// agreed to an older version of the text
		o.LlmConsentVersion = LlmDisclosure.Version - 1;
		Assert.Equal(LlmState.NoConsent, assist.State);
		// agreed, but the address is not https
		o.LlmConsentVersion = LlmDisclosure.Version;
		o.LlmEndpoint = "http://example.com/v1";
		Assert.Equal(LlmState.BadEndpoint, assist.State);
		o.LlmEndpoint = "https://user:pw@example.com/v1";
		Assert.Equal(LlmState.BadEndpoint, assist.State);
		o.LlmEndpoint = "ftp://example.com";
		Assert.Equal(LlmState.BadEndpoint, assist.State);
		o.LlmEndpoint = "not a url";
		Assert.Equal(LlmState.BadEndpoint, assist.State);
		// no key on this computer
		o.LlmEndpoint = "https://api.example.com/v1/messages";
		LlmDisclosure.Agree(o);
		key = "";
		Assert.Equal(LlmState.NoKey, assist.State);
		Assert.Null(assist.TryAssist("x", engine.Registry, Ctx(), unclear, CancellationToken.None));
		Assert.Equal(0, client.Calls);
		Assert.Equal(0, assist.Sent);
		key = "sk-test";
		Assert.Equal(LlmState.Ready, assist.State);
	}

	[Fact]
	public void The_default_settings_send_nothing_and_ship_no_key()
	{
		IntentOptions d = new IntentOptions();
		Assert.False(d.LlmEnabled);
		Assert.Equal(0, d.LlmConsentVersion);
		Assert.Equal(LlmState.Off, LlmGate.Check(d, true));
		Assert.StartsWith("https://", d.LlmEndpoint);
		Assert.DoesNotContain("sk-", d.LlmKeyVariable);
		Assert.Equal("TERRAIN_LLM_API_KEY", d.LlmKeyVariable);
		foreach (System.Reflection.PropertyInfo p in typeof(IntentOptions).GetProperties())
		{
			Assert.DoesNotContain("Key", p.Name.Replace("KeyVariable", ""));
		}
	}

	[Fact]
	public void A_request_the_grammar_understood_is_never_sent_and_neither_is_a_refusal()
	{
		FakeClient client = new FakeClient();
		IntentEngine engine = new IntentEngine();
		LlmAssist assist = new LlmAssist(() => Ready(), () => "k", client);
		Assert.Null(assist.TryAssist("add a dog", engine.Registry, Ctx(), engine.Parse("add a dog", Ctx()), CancellationToken.None));
		ParseResult refusal = engine.Parse("don't add a dog", Ctx());
		Assert.Equal("W1111", refusal.Code);
		Assert.Null(assist.TryAssist("don't add a dog", engine.Registry, Ctx(), refusal, CancellationToken.None));
		ParseResult na = engine.Parse("render an image", Ctx());
		Assert.Null(assist.TryAssist("render an image", engine.Registry, Ctx(), na, CancellationToken.None));
		Assert.Equal(0, client.Calls);
	}

	[Fact]
	public void The_body_holds_only_the_sentence_the_catalogue_the_date_and_the_language()
	{
		FakeClient client = new FakeClient();
		IntentEngine engine = new IntentEngine();
		IntentContext ctx = IntentEval.Context("person,site", Lang.En);
		ctx.SiteName = "Secret Villa";
		ctx.Scene[0].Name = "my-private-model-name";
		LlmAssist assist = new LlmAssist(() => Ready(), () => "sk-secret-key-123", client);
		ParseResult local = engine.Parse("frobnicate the thing", ctx);
		LlmResponseReader.Reading r = assist.TryAssist("frobnicate the thing", engine.Registry, ctx, local, CancellationToken.None);
		Assert.NotNull(r);
		Assert.Equal(1, client.Calls);
		Assert.Equal(1, assist.Sent);
		string body = client.Bodies[0];
		Assert.Contains("frobnicate the thing", body);
		Assert.Contains("figure.add_person", body);
		Assert.Contains("2026-03-15", body);
		Assert.DoesNotContain("sk-secret-key-123", body);
		Assert.DoesNotContain("Secret Villa", body);
		Assert.DoesNotContain("my-private-model-name", body);
		Assert.DoesNotContain("46.95", body);
		Assert.DoesNotContain("7.45", body);
		Assert.Equal("sk-secret-key-123", client.Keys[0]);
		Assert.Equal(body, assist.LastBody);
		// the preview is the same bytes
		Assert.Equal(body, assist.Preview("frobnicate the thing", engine.Registry, ctx.Today, local.Language).Body);
	}

	[Fact]
	public void A_valid_answer_becomes_a_probable_plan_that_still_needs_confirmation()
	{
		FakeClient client = new FakeClient { Answer = "{\"content\":[{\"type\":\"text\",\"text\":\"{\\\"calls\\\":[{\\\"operation\\\":\\\"figure.add_animal\\\",\\\"slots\\\":{\\\"species\\\":\\\"Dog\\\",\\\"pose\\\":\\\"Sit\\\"}}],\\\"question\\\":null}\"}]}" };
		FakeHost host = new FakeHost();
		IntentContext ctx = IntentEval.Context("none", Lang.En);
		IntentSession s = new IntentSession(new IntentEngine(), host, () => ctx);
		s.Assist = new LlmAssist(() => Ready(), () => "k", client);
		SessionView v = s.Submit("a good boy resting on his haunches");
		Assert.Equal(ViewKind.PlanReady, v.Kind);
		Assert.True(v.Parse.Confidence < ConfidenceModel.ConfidentAt);
		Assert.Equal(Band.Probable, v.Parse.Band);
		Assert.Empty(host.Log);
		s.Confirm();
		Assert.Contains(host.Log, l => l.StartsWith("animals 1 Dog Sit", StringComparison.Ordinal));
	}

	[Theory]
	[InlineData("{\"calls\":[{\"operation\":\"format.disk\",\"slots\":{}}]}")]
	[InlineData("{\"calls\":[{\"operation\":\"figure.add_person\",\"slots\":{\"age\":\"900\"}}]}")]
	[InlineData("{\"calls\":[{\"operation\":\"figure.add_person\",\"slots\":{\"secret\":\"x\"}}]}")]
	[InlineData("{\"calls\":[{\"operation\":\"figure.add_person\",\"slots\":{\"age\":{\"deep\":1}}}]}")]
	[InlineData("{\"calls\":[{\"operation\":\"meta.undo\",\"slots\":{}}]}")]
	[InlineData("not json at all")]
	[InlineData("{\"calls\":\"nope\"}")]
	[InlineData("{\"calls\":[{\"operation\":\"figure.add_person\",\"slots\":{\"age\":\"30\"}},{\"operation\":\"nonsense.op\",\"slots\":{}}]}")]
	public void An_answer_that_breaks_the_rules_is_ignored_and_nothing_is_planned(string answer)
	{
		FakeClient client = new FakeClient { Answer = answer };
		IntentEngine engine = new IntentEngine();
		LlmAssist assist = new LlmAssist(() => Ready(), () => "k", client);
		LlmResponseReader.Reading r = assist.TryAssist("blorp", engine.Registry, Ctx(), engine.Parse("blorp", Ctx()), CancellationToken.None);
		Assert.NotNull(r);
		Assert.Equal(Decision.Nothing, r.Result.Decision);
		Assert.Empty(r.Result.Calls);
		Assert.NotEmpty(r.Rejected);
	}

	[Fact]
	public void The_model_may_name_a_module_that_is_not_built_and_gets_the_honest_answer()
	{
		FakeClient client = new FakeClient { Answer = "{\"calls\":[{\"operation\":\"render.image\",\"slots\":{}}]}" };
		IntentEngine engine = new IntentEngine();
		LlmAssist assist = new LlmAssist(() => Ready(), () => "k", client);
		LlmResponseReader.Reading r = assist.TryAssist("blorp", engine.Registry, Ctx(), engine.Parse("blorp", Ctx()), CancellationToken.None);
		Assert.Equal(Decision.Unavailable, r.Result.Decision);
		Assert.Contains("render.image", r.Result.Unavailable);
	}

	[Fact]
	public void A_service_that_fails_leaves_the_built_in_answer_and_never_throws()
	{
		FakeClient client = new FakeClient { Throw = true };
		IntentEngine engine = new IntentEngine();
		IntentContext ctx = Ctx();
		IntentSession s = new IntentSession(engine, new FakeHost(), () => ctx);
		s.Assist = new LlmAssist(() => Ready(), () => "k", client);
		SessionView v = s.Submit("blorp");
		Assert.Equal(ViewKind.Nothing, v.Kind);
		Assert.Single(client.Bodies);
		Assert.Contains(v.Notes, n => n.En.Contains("not usable"));
	}

	[Fact]
	public void The_http_client_refuses_an_address_that_is_not_https()
	{
		HttpLlmClient c = new HttpLlmClient();
		Assert.Throws<InvalidOperationException>(() => c.Complete(new LlmRequest { Url = "http://example.com/x", Body = "{}" }, "k", 5, CancellationToken.None));
		Assert.Throws<InvalidOperationException>(() => c.Complete(new LlmRequest { Url = "file:///etc/passwd", Body = "{}" }, "k", 5, CancellationToken.None));
	}

	[Fact]
	public void The_disclosure_says_what_is_sent_and_what_is_not_in_both_languages_and_names_the_service()
	{
		string en = LlmDisclosure.Text(Lang.En, "https://svc.example/v1", "m-1");
		string fr = LlmDisclosure.Text(Lang.Fr, "https://svc.example/v1", "m-1");
		foreach (string t in new[] { en, fr })
		{
			Assert.Contains("https://svc.example/v1", t);
			Assert.Contains("m-1", t);
		}
		Assert.Contains("WHAT IS SENT", en);
		Assert.Contains("WHAT IS NOT SENT", en);
		Assert.Contains("No key is bundled", en);
		Assert.Contains("CE QUI EST ENVOYÉ", fr);
		Assert.Contains("CE QUI N'EST PAS ENVOYÉ", fr);
		Assert.Contains("Aucune clé n'est fournie", fr);
		Assert.True(LlmDisclosure.Version >= 1);
		foreach (LlmState s in Enum.GetValues(typeof(LlmState)))
		{
			Bilingual b = LlmGate.Explain(s);
			Assert.False(string.IsNullOrWhiteSpace(b.En));
			Assert.False(string.IsNullOrWhiteSpace(b.Fr));
		}
	}

	[Fact]
	public void The_consent_switches_work_together_and_withdrawing_consent_switches_the_model_off()
	{
		IntentOptions o = new IntentOptions();
		IntentEngine engine = new IntentEngine();
		IntentContext ctx = Ctx();
		IntentDialogModel m = new IntentDialogModel(new IntentSession(engine, new FakeHost(), () => ctx), () => ctx, Lang.En, o);
		m.EnableLlm(true);
		Assert.Equal(LlmState.NoConsent, LlmGate.Check(o, true));
		m.GiveConsent(true);
		Assert.Equal(LlmState.Ready, LlmGate.Check(o, true));
		m.GiveConsent(false);
		Assert.False(o.LlmEnabled);
		Assert.Equal(0, o.LlmConsentVersion);
		Assert.Equal(LlmState.Off, LlmGate.Check(o, true));
		Assert.Contains("WHAT IS SENT", m.Disclosure);
	}

	[Fact]
	public void The_llm_options_are_kept_out_of_shared_presets_and_have_catalog_entries_in_both_languages()
	{
		foreach (string p in new[] { "Intent.LlmEnabled", "Intent.LlmConsentVersion", "Intent.LlmEndpoint", "Intent.LlmModel", "Intent.LlmKeyVariable" })
		{
			Assert.True(SettingsPreset.IsProjectSpecific(p), p);
		}
		foreach (JobOption o in JobOptions.All.Where(x => x.Path.StartsWith("Intent.", StringComparison.Ordinal)))
		{
			SettingEntry e = SettingsCatalog.Find(o.Path);
			Assert.NotNull(e);
			Assert.False(e.IsFallback, o.Path);
		}
		Assert.True(JobOptions.All.Count(x => x.Path.StartsWith("Intent.", StringComparison.Ordinal)) >= 8);
	}
}

[Xunit.Collection("Localization")]
public class ExamplesAndWindowModelTests
{
	[Fact]
	public void Every_example_is_understood_in_both_languages_and_names_the_operation_it_claims()
	{
		IntentEngine engine = new IntentEngine();
		foreach (ExampleSpec e in Examples.All)
		{
			foreach (Lang lang in new[] { Lang.En, Lang.Fr })
			{
				string ctxKey = e.Needs == "wall" ? "wall" : e.Needs;
				IntentContext ctx = IntentEval.Context(ctxKey, lang);
				ParseResult r = engine.Parse(e.Get(lang), ctx);
				Assert.True(r.Decision == Decision.Act, e.Get(lang) + " => " + r.Describe());
				Assert.Equal(e.Operation, r.Calls[0].Operation);
				Assert.Equal(lang, r.Language);
			}
		}
	}

	[Fact]
	public void The_examples_rotate_over_many_countries_and_never_favour_one()
	{
		Assert.True(Examples.Countries.Count() >= 8);
		HashSet<string> c = new HashSet<string>(Examples.Countries);
		foreach (string iso in new[] { "NL", "CL", "KE", "JP", "CH", "US", "PE", "AU" })
		{
			Assert.Contains(iso, c);
		}
		int[] counts = c.Select(x => Examples.All.Count(e => e.Country == x)).ToArray();
		Assert.True(counts.Max() <= 2, "no country appears more than twice");
		Assert.DoesNotContain(Examples.All, e => e.En.Contains("France") || e.Fr.Contains("France"));
	}

	[Fact]
	public void The_example_that_follows_fits_what_is_selected_and_the_cycle_visits_every_example()
	{
		IntentContext none = IntentEval.Context("none", Lang.En);
		IntentContext fence = IntentEval.Context("fence", Lang.En);
		IntentDialogModel m = new IntentDialogModel(new IntentSession(new IntentEngine(), new FakeHost(), () => none), () => none, Lang.En, new IntentOptions());
		HashSet<string> seen = new HashSet<string>();
		for (int i = 0; i < Examples.All.Count * 2; i++)
		{
			ExampleSpec e = m.NextExample();
			Assert.Equal("none", e.Needs);
			seen.Add(e.En);
		}
		Assert.Equal(Examples.All.Count(e => e.Needs == "none"), seen.Count);
		int idx = 0;
		HashSet<string> withFence = new HashSet<string>();
		for (int i = 0; i < Examples.All.Count; i++)
		{
			withFence.Add(Examples.Next(ref idx, fence.SelectedKinds).Needs);
		}
		Assert.Contains("fence", withFence);
		Assert.DoesNotContain("person", withFence);
	}

	[Fact]
	public void The_window_model_follows_the_conversation()
	{
		IntentContext ctx = IntentEval.Context("none", Lang.Fr);
		FakeHost host = new FakeHost();
		IntentDialogModel m = new IntentDialogModel(new IntentSession(new IntentEngine(), host, () => ctx), () => ctx, Lang.Fr, new IntentOptions());
		m.UseExample();
		Assert.Equal(m.ExampleText, m.Text);
		m.Text = "ajoute une femme de 35 ans qui marche";
		SessionView v = m.Understand();
		Assert.Equal(ViewKind.PlanReady, v.Kind);
		Assert.True(m.CanApply);
		Assert.Equal("high", m.ConfidenceWord);
		Assert.Contains("femme", m.PlanLines.Single());
		m.Back();
		Assert.False(m.CanApply);
		Assert.Null(m.View);
		Assert.Equal("", m.SelectionText);
		m.Request(DialogAction.Exit);
		Assert.Equal(DialogAction.Exit, m.Result);
	}

	[Fact]
	public void The_confidence_words_follow_the_band()
	{
		IntentContext ctx = IntentEval.Context("none", Lang.En);
		IntentDialogModel m = new IntentDialogModel(new IntentSession(new IntentEngine(), new FakeHost(), () => ctx), () => ctx, Lang.En, new IntentOptions());
		m.Text = "plant a ginkgo";
		m.Understand();
		Assert.Equal("high", m.ConfidenceWord);
		m.Text = "make a very old stone wall around my dog";
		m.Understand();
		Assert.NotEqual("high", m.ConfidenceWord);
	}
}

[Collection("Localization")]
public class MessageAndStringTests
{
	[Fact]
	public void Every_message_code_has_english_and_french_text_with_the_same_placeholders()
	{
		string[] codes = IntentMessages.Codes;
		Assert.Equal(10, codes.Length);
		foreach (string code in codes)
		{
			foreach (string key in new[] { ".en", ".fixen", ".text", ".fix" })
			{
				Assert.True(Localization.Table("en").ContainsKey("msg." + code + key), code + key);
				Assert.True(Localization.Table("fr").ContainsKey("msg." + code + key), code + key);
			}
			string en = Localization.Table("en")["msg." + code + ".text"];
			string fr = Localization.Table("fr")["msg." + code + ".text"];
			Assert.False(string.IsNullOrWhiteSpace(fr));
			Assert.Equal(System.Text.RegularExpressions.Regex.Matches(en, "\\{\\d\\}").Count, System.Text.RegularExpressions.Regex.Matches(fr, "\\{\\d\\}").Count);
			Assert.Equal(1, codes.Count(c => c == code));
		}
		Assert.Equal("W1110", codes.First());
		Assert.Equal("E1119", codes.Last());
		Assert.True(codes.All(c => int.Parse(c.Substring(1)) >= 1110 && int.Parse(c.Substring(1)) <= 1119));
	}

	[Fact]
	public void The_message_factories_use_the_catalogue_templates_so_the_french_text_is_found()
	{
		bool old = Localization.French;
		try
		{
			Localization.French = true;
			string text = IntentMessages.E1112("Rapport", "Environment").ToString();
			Assert.Contains("n'est pas disponible dans cette session", text);
			Assert.Contains("BLOCAGE", text);
			Assert.Contains("1112", text);
			Assert.Contains("Le plan n'a pas pu être exécuté : boum", IntentMessages.E1119("boum").ToString());
			Localization.French = false;
			Assert.Contains("is not available in this session", IntentMessages.E1112("Rapport", "Environment").ToString());
		}
		finally
		{
			Localization.French = old;
		}
	}

	[Fact]
	public void Every_ui_string_exists_in_both_languages_and_the_french_is_not_a_copy_of_the_english()
	{
		List<string> keys = Localization.Table("en").Keys.Where(k => k.StartsWith("intent.", StringComparison.Ordinal)).ToList();
		Assert.True(keys.Count >= 40, "keys: " + keys.Count);
		foreach (string k in keys)
		{
			Assert.True(Localization.Table("fr").ContainsKey(k), k);
			Assert.False(string.IsNullOrWhiteSpace(Localization.Table("fr")[k]), k);
			if (Localization.Table("en")[k].Length > 14)
			{
				Assert.NotEqual(Localization.Table("en")[k], Localization.Table("fr")[k]);
			}
		}
	}
}
