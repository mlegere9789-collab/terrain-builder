using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Terra.Core;

namespace Terra.Intent;

/// <summary>The result of turning a parse into a plan: a plan, or a question, or the reason there is none.</summary>
public sealed class PlanBuild
{
	public ActionPlan Plan;

	public Question Question;

	public Bilingual Error;
}

/// <summary>Understands requests and turns what was understood into plans. The registry is the only list of what can be done.</summary>
public sealed class IntentEngine
{
	public OperationRegistry Registry { get; }

	public IntentEngine(OperationRegistry registry = null)
	{
		Registry = registry ?? OperationRegistry.CreateDefault();
	}

	public ParseResult Parse(string text, IntentContext ctx)
	{
		return IntentParser.Parse(text, ctx, Registry);
	}

	/// <summary>Reads the text as one given operation only (used when the person picked between two readings).</summary>
	public ParseResult ParseAs(string text, IntentContext ctx, string operationId)
	{
		IntentOperation op = Registry.Find(operationId);
		OperationRegistry only = new OperationRegistry();
		if (op != null)
		{
			only.Register(op);
		}
		return IntentParser.Parse(text, ctx, only);
	}

	public PlanBuild BuildPlan(ParseResult r, IntentContext ctx)
	{
		PlanBuild b = new PlanBuild();
		if (r.Decision != Decision.Act || r.Calls.Count == 0)
		{
			b.Error = new Bilingual("There is nothing to plan.", "Il n'y a rien à planifier.");
			return b;
		}
		ActionPlan plan = new ActionPlan { Lang = r.Language, Request = r.Input, Confidence = r.Confidence };
		foreach (IntentCall call in r.Calls)
		{
			IntentOperation op = Registry.Find(call.Operation);
			if (op == null)
			{
				b.Error = new Bilingual("The operation " + call.Operation + " does not exist.", "L'opération " + call.Operation + " n'existe pas.");
				return b;
			}
			string invalid = op.Validate(call);
			if (invalid != null)
			{
				b.Error = new Bilingual("The request holds a value that cannot be used: " + invalid + ".", "La demande contient une valeur inutilisable : " + invalid + ".");
				return b;
			}
			PlanPart part = op.Plan(call, ctx);
			if (part.Question != null)
			{
				b.Question = part.Question;
				return b;
			}
			if (part.Error != null)
			{
				b.Error = part.Error;
				return b;
			}
			plan.Steps.AddRange(part.Steps);
			plan.Warnings.AddRange(part.Warnings);
			plan.Assumptions.AddRange(call.Assumptions);
		}
		foreach (string u in r.Unavailable)
		{
			NotYetOp stub = Registry.Find(u) as NotYetOp;
			if (stub != null)
			{
				plan.Warnings.Add(new Bilingual("Left out: " + stub.Honest().En, "Laissé de côté : " + stub.Honest().Fr));
			}
		}
		if (r.Band == Band.Probable)
		{
			plan.Warnings.Add(new Bilingual("I am not fully sure I understood; please check the steps.", "Je ne suis pas tout à fait sûr d'avoir compris ; vérifiez les étapes."));
		}
		foreach (Bilingual n in r.Notes)
		{
			plan.Warnings.Add(n);
		}
		b.Plan = plan;
		return b;
	}

	/// <summary>The honest answer for a request whose module is not built yet.</summary>
	public Bilingual UnavailableText(ParseResult r)
	{
		List<Bilingual> parts = new List<Bilingual>();
		foreach (string id in r.Unavailable.Distinct())
		{
			NotYetOp stub = Registry.Find(id) as NotYetOp;
			parts.Add(stub != null ? stub.Honest() : new Bilingual(id + " is not available in this session.", id + " n'est pas disponible dans cette session."));
		}
		return Bilingual.Join(" ", parts);
	}

	/// <summary>Registers every IIntentModule found in the loaded Terra assemblies (Env, Plants and Render add theirs this way).</summary>
	public int DiscoverModules()
	{
		int n = 0;
		foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
		{
			string name = a.GetName().Name ?? "";
			if (!name.StartsWith("Terra.", StringComparison.Ordinal) && name != "TerrainBuilder")
			{
				continue;
			}
			Type[] types;
			try
			{
				types = a.GetTypes();
			}
			catch (ReflectionTypeLoadException ex)
			{
				types = ex.Types.Where(t => t != null).ToArray();
			}
			catch (Exception)
			{
				continue;
			}
			foreach (Type t in types)
			{
				if (t.IsAbstract || t.IsInterface || !typeof(IIntentModule).IsAssignableFrom(t) || t.GetConstructor(Type.EmptyTypes) == null)
				{
					continue;
				}
				try
				{
					IIntentModule m = (IIntentModule)Activator.CreateInstance(t);
					n += Registry.RegisterModule(m);
				}
				catch (Exception)
				{
				}
			}
		}
		return n;
	}
}

public enum ViewKind
{
	/// <summary>A plan is shown and waits for the person to confirm.</summary>
	PlanReady,
	Question,
	Applied,
	Undone,
	Nothing,
	Unavailable,
	Error,
	Info
}

/// <summary>What the dialog shows after each step of the conversation.</summary>
public sealed class SessionView
{
	public ViewKind Kind;

	public Bilingual Message = new Bilingual();

	public ActionPlan Plan;

	public Question Question;

	public ParseResult Parse;

	public List<Bilingual> Notes = new List<Bilingual>();

	public string Code = "";
}

/// <summary>
/// One conversation: ask in words, see a plan, confirm or cancel, undo. Nothing is ever applied before the plan was shown and confirmed.
/// </summary>
public sealed class IntentSession
{
	private readonly IntentEngine _engine;

	private readonly List<ActionPlan> _applied = new List<ActionPlan>();

	private ParseResult _last;

	private string _lastText = "";

	private readonly Func<IIntentHost> _hostFactory;

	public IntentSession(IntentEngine engine, IIntentHost host, Func<IntentContext> context)
		: this(engine, () => host, context)
	{
	}

	/// <summary>The host is made again for every plan, so that it sees the selection as it is at that moment.</summary>
	public IntentSession(IntentEngine engine, Func<IIntentHost> hostFactory, Func<IntentContext> context)
	{
		_engine = engine;
		_hostFactory = hostFactory;
		ContextProvider = context;
	}

	public IIntentHost Host => _hostFactory();

	public Func<IntentContext> ContextProvider { get; }

	public ActionPlan Plan { get; private set; }

	public Question Pending { get; private set; }

	public ParseResult LastParse => _last;

	public bool CanUndo => _applied.Any(p => p.State == PlanState.Applied && p.ChangesDocument);

	public IntentEngine Engine => _engine;

	/// <summary>The optional online helper; null or off means nothing is ever sent.</summary>
	public LlmAssist Assist { get; set; }

	private IntentContext Ctx => ContextProvider();

	/// <summary>Reads a request; the view says what happens next (a plan to confirm, a question, nothing).</summary>
	public SessionView Submit(string text)
	{
		return Submit(text, Ctx);
	}

	/// <summary>The same with the document facts read beforehand (the window reads them on its own thread, then asks on a worker thread).</summary>
	public SessionView Submit(string text, IntentContext ctx)
	{
		_lastText = text ?? "";
		Plan = null;
		Pending = null;
		ParseResult r = _engine.Parse(_lastText, ctx);
		SessionView llmNote = null;
		if (Assist != null && Assist.State == LlmState.Ready && (r.Decision == Decision.Nothing && r.Code != "W1111" || r.Decision == Decision.Ask && r.Band == Band.Low))
		{
			LlmResponseReader.Reading ans = Assist.TryAssist(_lastText, _engine.Registry, ctx, r, System.Threading.CancellationToken.None);
			if (ans != null && ans.Result.Decision != Decision.Nothing)
			{
				r = ans.Result;
			}
			else if (ans != null)
			{
				llmNote = new SessionView { Notes = { new Bilingual("The language model's answer was not usable and was ignored: " + string.Join("; ", ans.Rejected), "La réponse du modèle de langage était inutilisable et a été ignorée : " + string.Join(" ; ", ans.Rejected)) } };
			}
		}
		SessionView v = Show(r, ctx);
		if (llmNote != null)
		{
			v.Notes.AddRange(llmNote.Notes);
		}
		return v;
	}

	/// <summary>The same request again, after the person changed the selection.</summary>
	public SessionView Retry()
	{
		return Submit(_lastText);
	}

	private SessionView Show(ParseResult r)
	{
		return Show(r, Ctx);
	}

	private SessionView Show(ParseResult r, IntentContext ctx)
	{
		_last = r;
		SessionView v = new SessionView { Parse = r, Notes = r.Notes.ToList(), Code = r.Code };
		Lang lang = r.Language;
		switch (r.Decision)
		{
		case Decision.Act:
			{
				if (r.Calls.Count == 1 && r.Calls[0].Operation.StartsWith("meta.", StringComparison.Ordinal))
				{
					return Meta(r, v);
				}
				PlanBuild b = _engine.BuildPlan(r, ctx);
				if (b.Question != null)
				{
					Pending = b.Question;
					v.Kind = ViewKind.Question;
					v.Question = b.Question;
					v.Message = b.Question.Text;
					return v;
				}
				if (b.Error != null)
				{
					v.Kind = ViewKind.Error;
					v.Message = b.Error;
					v.Code = "E1119";
					return v;
				}
				Plan = b.Plan;
				Plan.Preview(lang);
				v.Kind = ViewKind.PlanReady;
				v.Plan = Plan;
				v.Message = new Bilingual(Plan.Preview(Lang.En), Plan.Preview(Lang.Fr));
				v.Code = "I1115";
				return v;
			}
		case Decision.Ask:
			Pending = r.Question;
			v.Kind = ViewKind.Question;
			v.Question = r.Question;
			v.Message = r.Question != null ? r.Question.Text : new Bilingual("Please say it in other words.", "Dites-le autrement, s'il vous plaît.");
			return v;
		case Decision.Unavailable:
			v.Kind = ViewKind.Unavailable;
			v.Message = _engine.UnavailableText(r);
			v.Code = "E1112";
			return v;
		default:
			v.Kind = ViewKind.Nothing;
			v.Message = r.Notes.Count > 0 ? Bilingual.Join(" ", r.Notes) : NotUnderstood;
			return v;
		}
	}

	/// <summary>What the person is told when nothing in the request could be used (also printed by <c>terra do</c>, QC-8 m1).</summary>
	public static readonly Bilingual NotUnderstood = new Bilingual("I did not understand the request; nothing was changed. Try one of the examples (say \"help\" to see them).", "Je n'ai pas compris la demande ; rien n'a été modifié. Essayez l'un des exemples (dites « aide » pour les voir).");

	private SessionView Meta(ParseResult r, SessionView v)
	{
		IntentCall call = r.Calls[0];
		switch (call.Operation)
		{
		case "meta.undo":
			return Undo(call.Has("count") ? (int)call.Num("count") : 1);
		case "meta.cancel":
			Plan = null;
			Pending = null;
			v.Kind = ViewKind.Info;
			v.Message = new Bilingual("Dropped; nothing was done.", "Abandonné ; rien n'a été fait.");
			return v;
		default:
			v.Kind = ViewKind.Info;
			string topic = call.Str("topic");
			v.Message = new Bilingual(HelpText.Build(_engine.Registry, topic, Lang.En), HelpText.Build(_engine.Registry, topic, Lang.Fr));
			return v;
		}
	}

	/// <summary>The person chose one of the options of the pending question.</summary>
	public SessionView Choose(int optionIndex)
	{
		Question q = Pending;
		if (q == null || optionIndex < 0 || optionIndex >= q.Options.Count)
		{
			return new SessionView { Kind = ViewKind.Error, Message = new Bilingual("There is no question to answer.", "Il n'y a pas de question à laquelle répondre.") };
		}
		ChoiceOption opt = q.Options[optionIndex];
		if (q.Id == "which-operation")
		{
			Pending = null;
			return Show(_engine.ParseAs(q.Source, Ctx, opt.Id));
		}
		return Complete(q, opt.Set);
	}

	/// <summary>The person typed the answer to a question that has a free slot (a species, a place).</summary>
	public SessionView Answer(string text)
	{
		Question q = Pending;
		if (q == null || q.FreeSlot.Length == 0 || q.Partial == null)
		{
			return Submit(text);
		}
		string value = (text ?? "").Trim();
		Dictionary<string, string> set = new Dictionary<string, string>(StringComparer.Ordinal);
		if (q.FreeSlot == "species")
		{
			Clause c = IntentParser.BuildClause(Tokenizer.Tokenize(value, Lang.En), TextTools.Detect(value, Lang.En), Ctx, 0);
			Mention<string> m = FloraReader.Species(c);
			if (m == null)
			{
				return new SessionView { Kind = ViewKind.Question, Question = q, Message = new Bilingual("I do not know that tree. " + q.Text.En, "Je ne connais pas cet arbre. " + q.Text.Fr) };
			}
			if (m.Candidates.Count > 1)
			{
				Question again = FloraReader.WhichSpecies(m);
				again.Partial = q.Partial;
				again.CallIndex = q.CallIndex;
				Pending = again;
				return new SessionView { Kind = ViewKind.Question, Question = again, Message = again.Text };
			}
			set["species"] = m.Candidates[0];
		}
		else
		{
			set[q.FreeSlot] = value;
		}
		return Complete(q, set);
	}

	private SessionView Complete(Question q, Dictionary<string, string> set)
	{
		if (q.Partial == null || _last == null)
		{
			return new SessionView { Kind = ViewKind.Error, Message = new Bilingual("That answer cannot be used here.", "Cette réponse ne peut pas être utilisée ici.") };
		}
		IntentCall call = q.Partial;
		foreach (KeyValuePair<string, string> kv in set)
		{
			call.Slots[kv.Key] = kv.Value;
		}
		ParseResult r = new ParseResult { Input = _last.Input, Language = _last.Language, Decision = Decision.Act, Confidence = Math.Max(0.6, _last.Confidence), Notes = _last.Notes.ToList() };
		r.Calls.AddRange(_last.Calls);
		int at = Math.Max(0, Math.Min(q.CallIndex, r.Calls.Count));
		r.Calls.Insert(at, call);
		IntentOperation op = _engine.Registry.Find(call.Operation);
		string invalid = op?.Validate(call);
		if (invalid != null)
		{
			Pending = q;
			return new SessionView { Kind = ViewKind.Question, Question = q, Message = new Bilingual("That answer cannot be used: " + invalid + ".", "Cette réponse est inutilisable : " + invalid + ".") };
		}
		Pending = null;
		return Show(r);
	}

	/// <summary>The person agreed to the plan that was shown.</summary>
	public SessionView Confirm()
	{
		if (Plan == null)
		{
			return new SessionView { Kind = ViewKind.Error, Message = new Bilingual("There is no plan to apply.", "Il n'y a pas de plan à appliquer.") };
		}
		ActionPlan plan = Plan;
		plan.Confirm();
		PlanOutcome o = plan.Apply(_hostFactory());
		SessionView v = new SessionView { Plan = plan };
		if (!o.Ok)
		{
			v.Kind = ViewKind.Error;
			v.Message = o.Error ?? new Bilingual("The plan failed.", "Le plan a échoué.");
			if (o.Messages.Count > 0)
			{
				v.Notes.AddRange(o.Messages);
			}
			v.Code = "E1119";
			Plan = null;
			return v;
		}
		_applied.Add(plan);
		Plan = null;
		v.Kind = ViewKind.Applied;
		v.Message = o.Messages.Count > 0 ? Bilingual.Join(" ", o.Messages) : new Bilingual("Done.", "Fait.");
		v.Notes.AddRange(o.Messages);
		v.Code = "I1116";
		return v;
	}

	public SessionView Cancel()
	{
		if (Plan != null)
		{
			Plan.Cancel();
		}
		Plan = null;
		Pending = null;
		return new SessionView { Kind = ViewKind.Info, Message = new Bilingual("Cancelled; nothing was changed.", "Annulé ; rien n'a été modifié.") };
	}

	/// <summary>Takes back the last applied plan.</summary>
	/// <summary>Takes back the last <paramref name="count"/> plans one after the other (QC-8 M4: "undo the last two things" took back one). Stops when there is nothing more to undo and says how many were taken back.</summary>
	public SessionView Undo(int count)
	{
		if (count <= 1)
		{
			return Undo();
		}
		List<string> taken = new List<string>();
		SessionView last = null;
		for (int i = 0; i < count; i++)
		{
			SessionView v = Undo();
			if (v.Kind != ViewKind.Undone)
			{
				if (taken.Count == 0)
				{
					return v;
				}
				break;
			}
			taken.Add(v.Plan.Request);
			last = v;
		}
		string list = string.Join("; ", taken);
		last.Message = new Bilingual("Taken back " + taken.Count + (taken.Count < count ? " of " + count + " (there is nothing more to undo)" : "") + ": " + list, "Annulé " + taken.Count + (taken.Count < count ? " sur " + count + " (il n'y a rien d'autre à annuler)" : "") + " : " + list);
		return last;
	}

	public SessionView Undo()
	{
		for (int i = _applied.Count - 1; i >= 0; i--)
		{
			ActionPlan p = _applied[i];
			if (p.State != PlanState.Applied)
			{
				continue;
			}
			if (!p.ChangesDocument)
			{
				p.Cancel();
				continue;
			}
			if (p.Undo(_hostFactory()))
			{
				return new SessionView { Kind = ViewKind.Undone, Message = new Bilingual("Taken back: " + p.Request, "Annulé : " + p.Request), Plan = p, Code = "I1116" };
			}
			return new SessionView { Kind = ViewKind.Error, Message = new Bilingual("The last plan could not be taken back here; use Rhino's Undo.", "Le dernier plan n'a pas pu être annulé ici ; utilisez Annuler de Rhino."), Code = "E1119" };
		}
		return new SessionView { Kind = ViewKind.Info, Message = new Bilingual("There is nothing to undo.", "Il n'y a rien à annuler.") };
	}
}
