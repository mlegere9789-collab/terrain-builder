using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Intent;
using Terra.Tests.FixG;
using Terra.Tests.FixL;
using Terra.Tests.Intent;
using Xunit;

namespace Terra.Tests.FixQ;

/// <summary>
/// Fix round Q: finding 3 (a usage error is exit code 2 for every verb, materials, aoi and recent included) and finding 5 (terra do: every phrase the manuals show goes through the parser once more;
/// every operation has an English and a French example and a one-line help in terra help do).
/// </summary>
[Collection("WorkingFolder")]
public sealed class FixQCliTests
{
	[Fact]
	public void AUsageErrorIsExitCodeTwoForMaterialsAoiAndRecentLikeForEveryOtherVerb()
	{
		string dir = FixLKit.NewFolder("q2");
		try
		{
			foreach (string[] args in new[]
			{
				new[] { "materials" },
				new[] { "materials", "frobnicate" },
				new[] { "materials", "list", "--category", "nope" },
				new[] { "materials", "ask" },
				new[] { "aoi" },
				new[] { "aoi", "list" },
				new[] { "aoi", "remove" },
				new[] { "aoi", "remove", "missing.terrajob", "x" },
				new[] { "recent", "bogus" },
				new[] { "render" },
				new[] { "contours" },
				new[] { "section" },
				new[] { "city" },
				new[] { "export" }
			})
			{
				var r = FixLKit.Run(dir, args);
				Assert.True(r.Code == 2, string.Join(" ", args) + " exited " + r.Code + ": " + r.Out + r.Err);
			}
			// and a good call is still 0
			Assert.Equal(0, FixLKit.Run(dir, "materials", "list").Code);
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}

	[Fact]
	public void TheHelpOfDoListsEveryOperationWithAOneLineHelpAndAnExampleInEachLanguage()
	{
		string dir = FixLKit.NewFolder("q5");
		try
		{
			OperationRegistry full = OperationRegistry.CreateFull();
			var en = FixLKit.Run(dir, "help", "do");
			Assert.Equal(0, en.Code);
			var fr = FixLKit.Run(dir, "help", "do", "--lang", "fr");
			Assert.Equal(0, fr.Code);
			Assert.Contains(full.All.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " operations it understands", en.Out);
			Assert.Contains(full.All.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " opérations comprises", fr.Out);
			foreach (IntentOperation op in full.All)
			{
				Assert.True(op.Name.En.Length > 3 && op.Name.Fr.Length > 3, op.Id);
				Assert.NotEmpty(op.ExamplesEn);
				Assert.NotEmpty(op.ExamplesFr);
				Assert.Contains(op.Id, en.Out);
				Assert.Contains(op.Name.En, en.Out);
				Assert.Contains(op.ExamplesEn[0], en.Out);
				Assert.Contains(op.ExamplesFr[0], en.Out);
				Assert.Contains(op.Name.Fr, fr.Out);
				Assert.Contains(op.ExamplesEn[0], fr.Out);
				Assert.Contains(op.ExamplesFr[0], fr.Out);
			}
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}

	private static IEnumerable<string> ItalicPhrases(string markdown)
	{
		foreach (Match m in Regex.Matches(markdown, @"(?<![\*\w])\*([^\*\n]{6,160})\*(?![\*\w])", RegexOptions.CultureInvariant))
		{
			yield return m.Groups[1].Value.Trim();
		}
	}

	/// <summary>The italic words of the two manuals that are not whole requests, each with the reason: the labels of buttons and of the window, a question the window asks, a fragment of a request (a time, a size, a coordinate, a place name) and a request not to do something (answered "nothing to do", on purpose).</summary>
	private static readonly Dictionary<string, string> NotRequests = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["Use this example"] = "button", ["Understand"] = "button", ["Utiliser cet exemple"] = "button", ["Comprendre"] = "button", ["Retour"] = "button", ["Show exactly what would be sent"] = "button", ["Sélectionner des objets du modèle..."] = "button", ["Select objects in the model..."] = "button",  ["Quitter"] = "button",
		["Montrer exactement ce qui serait envoyé"] = "button", ["I have read what is sent and I agree"] = "check box", ["J'ai lu ce qui est envoyé et je suis d'accord"] = "check box",
		["In the morning or in the evening?"] = "question of the window", ["Du matin ou du soir ?"] = "question of the window",
		["half past 4 in the afternoon"] = "fragment: a time", ["4 heures et demie de l'après-midi"] = "fragment: a time", ["to the left"] = "fragment: a direction", ["vers la gauche"] = "fragment: a direction",
		["300 m2"] = "fragment: a size", ["300 square metres"] = "fragment: a size", ["300 mètres carrés"] = "fragment: a size", ["20 m by 15 m"] = "fragment: a size", ["20 m sur 15 m"] = "fragment: a size",
		["33.0472 S, 71.6127 W"] = "fragment: a coordinate", ["33,0472 S, 71,6127 O"] = "fragment: a coordinate", ["near the fountain"] = "fragment: a place", ["près de la fontaine"] = "fragment: a place",
		["Don't make the wall red"] = "negative request", ["never add people"] = "negative request", ["Ne mets pas le mur en rouge"] = "negative request", ["n'ajoute jamais de personnes"] = "negative request"
	};

	[Fact]
	public void EveryPhraseOfTheNaturalLanguageManualsIsRunThroughTheParserOnceMore()
	{
		// the phrases the two manuals of "Say what you want" put in italics: each is a request that the parser understands, or is one of the listed words that are not requests
		List<string> phrases = new List<string>();
		foreach (string lang in new[] { "en", "fr" })
		{
			string md = File.ReadAllText(Path.Combine(Terra.Tests.Ux.RepoRoot.Path, "src", "Terra.Intent", "Terra.Intent.Manual." + lang + ".md"));
			phrases.AddRange(ItalicPhrases(md).Select(p => lang + "|" + p));
		}
		Assert.True(phrases.Count >= 60, "phrases found in the two manuals: " + phrases.Count);
		IntentEngine engine = new IntentEngine(OperationRegistry.CreateFull());
		int understood = 0;
		List<string> unknown = new List<string>();
		HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
		foreach (string entry in phrases)
		{
			string lang = entry.Substring(0, 2);
			string text = entry.Substring(3).TrimEnd('?', '!');
			string raw = entry.Substring(3);
			if (NotRequests.ContainsKey(raw) || NotRequests.ContainsKey(text))
			{
				seen.Add(NotRequests.ContainsKey(raw) ? raw : text);
				continue;
			}
			ParseResult r = null;
			foreach (string ctx in new[] { "none", "person,tree,lawn,building,wall,roof,fence" })
			{
				r = engine.Parse(text, IntentEval.Context(ctx, lang == "fr" ? Lang.Fr : Lang.En));
				if (r.Decision == Decision.Act || r.Decision == Decision.Ask || r.Decision == Decision.Unavailable || r.Calls.Count > 0)
				{
					break;
				}
			}
			if (r.Decision == Decision.Act || r.Decision == Decision.Ask || r.Decision == Decision.Unavailable || r.Calls.Count > 0)
			{
				understood++;
			}
			else
			{
				unknown.Add(entry);
			}
		}
		Assert.True(understood >= 40, "phrases understood: " + understood);
		Assert.True(unknown.Count == 0, "phrases of the manuals that the parser does not understand and that are not in the list of non-requests:\n" + string.Join("\n", unknown));
		// the list of non-requests does not rot: every word on it is still in a manual, and the negative requests do nothing
		foreach (string word in NotRequests.Keys)
		{
			Assert.True(seen.Contains(word), "\"" + word + "\" is on the list of non-requests but is no longer in the manuals");
		}
		foreach (KeyValuePair<string, string> kv in NotRequests.Where(k => k.Value == "negative request"))
		{
			ParseResult r = engine.Parse(kv.Key, IntentEval.Context("wall,person", kv.Key.StartsWith("Ne ", StringComparison.Ordinal) || kv.Key.StartsWith("n'", StringComparison.Ordinal) ? Lang.Fr : Lang.En));
			Assert.Equal(Decision.Nothing, r.Decision);
		}
	}

	[Fact]
	public void EveryOperationOfTheFullRegistryHasExamplesInBothLanguagesThatItUnderstands()
	{
		OperationRegistry reg = OperationRegistry.CreateFull();
		Assert.True(reg.All.Count >= 50, "operations: " + reg.All.Count);
		List<string> failures = new List<string>();
		string[] contexts = { "none", "person,tree,lawn,building,wall,roof,fence,site", "person", "tree", "lawn", "building", "wall", "roof", "fence" };
		foreach (IntentOperation op in reg.All)
		{
			Assert.Equal(Availability.Available, op.Availability);
			foreach (string lang in new[] { "en", "fr" })
			{
				string[] examples = lang == "en" ? op.ExamplesEn : op.ExamplesFr;
				Assert.NotEmpty(examples);
				foreach (string example in examples)
				{
					bool understood = false;
					foreach (string ctx in contexts)
					{
						ParseResult r = new IntentEngine(reg).Parse(example, IntentEval.Context(ctx, lang == "fr" ? Lang.Fr : Lang.En));
						if (r.Calls.Any(c => c.Operation == op.Id))
						{
							understood = true;
							break;
						}
					}
					if (!understood)
					{
						failures.Add(op.Id + " (" + lang + "): \"" + example + "\"");
					}
				}
			}
		}
		Assert.True(failures.Count == 0, "examples that the engine does not understand as their own operation:\n" + string.Join("\n", failures));
	}
}
