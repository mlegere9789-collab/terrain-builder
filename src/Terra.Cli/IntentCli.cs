using System;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Figures;
using Terra.Intent;

/// <summary>terra do "request" [--lang en|fr] [--today yyyy-MM-dd] [--site lat,lon] [--select person|tree|lawn|building|wall|roof] [--trace]: shows how a request is understood and the plan, without Rhino. Nothing is applied.</summary>
internal static class IntentCli
{
	public static int Run(string[] a)
	{
		string text = "";
		Lang lang = Lang.En;
		bool langGiven = false;
		DateTime today = DateTime.Today;
		IntentContext ctx = new IntentContext();
		bool trace = false;
		for (int i = 1; i < a.Length; i++)
		{
			string s = a[i];
			switch (s)
			{
			case "--lang":
				lang = i + 1 < a.Length && a[++i] == "fr" ? Lang.Fr : Lang.En;
				langGiven = true;
				break;
			case "--today":
				today = DateTime.ParseExact(a[++i], "yyyy-MM-dd", CultureInfo.InvariantCulture);
				break;
			case "--site":
				{
					string[] p = a[++i].Split(',');
					ctx.Latitude = double.Parse(p[0], CultureInfo.InvariantCulture);
					ctx.Longitude = double.Parse(p[1], CultureInfo.InvariantCulture);
					break;
				}
			case "--select":
				{
					SceneItem picked = Selected(a[++i]);
					if (picked != null)
					{
						ctx.Scene.Add(picked);
					}
					break;
				}
			case "--trace":
				trace = true;
				break;
			default:
				text += (text.Length > 0 ? " " : "") + s;
				break;
			}
		}
		if (text.Length == 0)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra do \"request\" [--lang en|fr] [--today yyyy-MM-dd] [--site lat,lon] [--select none|person|tree|lawn|building|wall|roof] [--trace]");
			return 2;
		}
		ctx.Today = today;
		ctx.Lang = lang;
		IntentEngine engine = new IntentEngine(OperationRegistry.CreateFull());
		ParseResult r = engine.Parse(text, ctx);
		if (!langGiven)
		{
			lang = r.Language;
		}
		bool fr = lang == Lang.Fr;
		string confidence = r.Confidence.ToString("0.00", fr ? FrFormat.Culture : CultureInfo.InvariantCulture);
		Console.WriteLine(fr
			? "langue : " + (r.Language == Lang.Fr ? "fr" : "en") + "  décision : " + FrDecision(r.Decision) + "  confiance : " + confidence + " (" + FrBand(r.Band) + ")"
			: "language: " + (r.Language == Lang.Fr ? "fr" : "en") + "  decision: " + r.Decision + "  confidence: " + confidence + " (" + r.Band + ")");
		foreach (IntentCall c in r.Calls)
		{
			Console.WriteLine("  " + c);
		}
		foreach (Bilingual n in r.Notes)
		{
			Console.WriteLine((fr ? "  remarque : " : "  note: ") + n.Get(lang));
		}
		if (r.Decision == Decision.Ask && r.Question != null)
		{
			Console.WriteLine((fr ? "  question : " : "  question: ") + r.Question.Text.Get(lang));
			for (int i = 0; i < r.Question.Options.Count; i++)
			{
				Console.WriteLine("    " + (i + 1).ToString(CultureInfo.InvariantCulture) + ". " + r.Question.Options[i].Label.Get(lang));
			}
		}
		if (r.Decision == Decision.Unavailable)
		{
			Console.WriteLine("  " + engine.UnavailableText(r).Get(lang));
		}
		if (r.Decision == Decision.Nothing)
		{
			Console.WriteLine("  " + IntentSession.NotUnderstood.Get(lang));
		}
		if (r.Decision == Decision.Act)
		{
			PlanBuild b = engine.BuildPlan(r, ctx);
			if (b.Plan != null)
			{
				Console.Write(b.Plan.Preview(lang));
			}
			else if (b.Question != null)
			{
				Console.WriteLine((fr ? "  question : " : "  question: ") + b.Question.Text.Get(lang));
			}
			else if (b.Error != null)
			{
				Console.WriteLine((fr ? "  impossible à planifier : " : "  cannot plan: ") + b.Error.Get(lang));
			}
		}
		if (trace)
		{
			foreach (string t in r.Trace)
			{
				Console.WriteLine("  trace: " + t);
			}
		}
		return r.Decision == Decision.Act ? 0 : 3;
	}

	private static string FrDecision(Decision d)
	{
		switch (d)
		{
		case Decision.Act:
			return "agir";
		case Decision.Ask:
			return "demander";
		case Decision.Unavailable:
			return "indisponible";
		default:
			return "rien";
		}
	}

	private static string FrBand(Band b)
	{
		switch (b)
		{
		case Band.Confident:
			return "sûr";
		case Band.Probable:
			return "probable";
		default:
			return "faible";
		}
	}

	private static SceneItem Selected(string kind)
	{
		switch (kind)
		{
		case "person":
			return new SceneItem { Id = "p", Kind = SceneKind.Person, Selected = true, Person = new FigurePersonOptions { Age = 35 } };
		case "tree":
			return new SceneItem { Id = "t", Kind = SceneKind.Tree, Selected = true, HeightM = 10 };
		case "lawn":
			return new SceneItem { Id = "l", Kind = SceneKind.Lawn, Selected = true };
		case "building":
			return new SceneItem { Id = "b", Kind = SceneKind.Building, Selected = true, HeightM = 9 };
		case "wall":
			return new SceneItem { Id = "w", Kind = SceneKind.Wall, Selected = true };
		case "roof":
			return new SceneItem { Id = "r", Kind = SceneKind.Roof, Selected = true };
		case "none":
		case "aucun":
		case "aucune":
			return null;
		default:
			throw new ArgumentException(Localization.F("cli.intent.unknownselection", kind));
		}
	}
}
