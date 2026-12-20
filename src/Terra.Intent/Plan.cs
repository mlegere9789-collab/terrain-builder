using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.Intent;

/// <summary>What the document side (the Rhino shell, or a test) offers to carry out steps. Services are looked up by interface; a missing service is reported, never faked.</summary>
public interface IIntentHost
{
	T Service<T>() where T : class;

	/// <summary>Starts recording what the plan changes. RhinoDoc.BeginUndoRecord cannot do this inside a running command, so the host keeps its own record (a change journal).</summary>
	void BeginPlan(string title);

	/// <summary>Stops recording. What was recorded stays available to <see cref="UndoPlan"/>.</summary>
	void EndPlan();

	/// <summary>Takes back what the plan changed, from the record of BeginPlan. Returns true only when every recorded change was really taken back; false when something stayed (or nothing could be done).</summary>
	bool UndoPlan();

	/// <summary>Shows a line to the person.</summary>
	void Report(string text);
}

public sealed class StepResult
{
	public bool Ok;

	public Bilingual Message = new Bilingual();

	public int Changed;

	public static StepResult Done(int changed, Bilingual message) => new StepResult { Ok = true, Changed = changed, Message = message };

	public static StepResult Fail(Bilingual message) => new StepResult { Ok = false, Message = message };
}

/// <summary>One thing the plan does. The text is what the person reads before confirming.</summary>
public sealed class PlanStep
{
	public string Operation = "";

	public Bilingual Text = new Bilingual();

	public Func<IIntentHost, StepResult> Run;

	/// <summary>True when the step only reads or answers and changes nothing in the document.</summary>
	public bool ReadOnly;

	/// <summary>The step asks the person to click a point or pick an area while it runs.</summary>
	public bool NeedsPick;
}

/// <summary>What one call turned into: steps, or a question, or a reason it cannot be done.</summary>
public sealed class PlanPart
{
	public List<PlanStep> Steps = new List<PlanStep>();

	public Question Question;

	public Bilingual Error;

	public List<Bilingual> Warnings = new List<Bilingual>();

	public static PlanPart Fail(Bilingual why) => new PlanPart { Error = why };

	public static PlanPart Of(params PlanStep[] steps)
	{
		PlanPart p = new PlanPart();
		p.Steps.AddRange(steps);
		return p;
	}
}

public enum PlanState
{
	Draft,
	Applied,
	Undone,
	Failed,
	Cancelled
}

public sealed class PlanOutcome
{
	public bool Ok;

	public int StepsRun;

	public List<Bilingual> Messages = new List<Bilingual>();

	public Bilingual Error;
}

/// <summary>
/// The steps the layer will do for a request. A plan is always shown first (Preview), only a confirmed plan can run,
/// it runs inside one undo record, and a plan that fails half way is taken back whole.
/// </summary>
public sealed class ActionPlan
{
	public Lang Lang = Lang.En;

	public string Request = "";

	public List<PlanStep> Steps = new List<PlanStep>();

	public List<Bilingual> Warnings = new List<Bilingual>();

	public List<Bilingual> Assumptions = new List<Bilingual>();

	public double Confidence;

	public PlanState State = PlanState.Draft;

	/// <summary>The host that applied the plan. It holds the record of what the plan changed, so Undo goes through the same host, not through a new one.</summary>
	public IIntentHost AppliedHost { get; private set; }

	/// <summary>The person has seen the preview.</summary>
	public bool Shown { get; private set; }

	public bool Confirmed { get; private set; }

	public bool ChangesDocument => Steps.Any(s => !s.ReadOnly);

	/// <summary>The text shown to the person before anything happens.</summary>
	public string Preview(Lang lang)
	{
		Shown = true;
		StringBuilder sb = new StringBuilder();
		bool fr = lang == Lang.Fr;
		sb.Append(fr ? "Voici ce que je vais faire :" : "Here is what I will do:").Append('\n');
		for (int i = 0; i < Steps.Count; i++)
		{
			sb.Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append(". ").Append(Steps[i].Text.Get(lang)).Append('\n');
		}
		foreach (Bilingual a in Assumptions)
		{
			sb.Append(fr ? "Hypothèse : " : "Assumed: ").Append(a.Get(lang)).Append('\n');
		}
		foreach (Bilingual w in Warnings)
		{
			sb.Append(fr ? "Attention : " : "Check: ").Append(w.Get(lang)).Append('\n');
		}
		if (ChangesDocument)
		{
			sb.Append(fr ? "Rien ne change tant que vous n'avez pas confirmé. Vous pourrez ensuite annuler." : "Nothing changes until you confirm. You can undo afterwards.").Append('\n');
		}
		return sb.ToString();
	}

	/// <summary>The person agreed. Only possible after the preview was shown.</summary>
	public void Confirm()
	{
		if (!Shown)
		{
			throw new InvalidOperationException("A plan must be shown before it can be confirmed.");
		}
		Confirmed = true;
	}

	public void Cancel()
	{
		State = PlanState.Cancelled;
		Confirmed = false;
	}

	public PlanOutcome Apply(IIntentHost host)
	{
		if (host == null)
		{
			throw new ArgumentNullException("host");
		}
		PlanOutcome o = new PlanOutcome();
		if (!Shown || !Confirmed)
		{
			o.Error = new Bilingual("The plan was not shown and confirmed, so nothing was done.", "Le plan n'a pas été montré et confirmé : rien n'a été fait.");
			return o;
		}
		if (State != PlanState.Draft)
		{
			o.Error = new Bilingual("This plan was already used.", "Ce plan a déjà été utilisé.");
			return o;
		}
		bool recorded = ChangesDocument;
		if (recorded)
		{
			host.BeginPlan(Request);
			AppliedHost = host;
		}
		try
		{
			foreach (PlanStep step in Steps)
			{
				StepResult r;
				try
				{
					r = step.Run(host);
				}
				catch (TerraException ex)
				{
					r = StepResult.Fail(new Bilingual(ex.Msg.ToString(), ex.Msg.ToString()));
				}
				catch (OperationCanceledException)
				{
					r = StepResult.Fail(new Bilingual("Cancelled.", "Annulé."));
				}
				if (r == null || !r.Ok)
				{
					o.Error = r?.Message ?? new Bilingual("A step failed.", "Une étape a échoué.");
					if (recorded)
					{
						// even a step that failed may have changed something before it failed, so the record is used whenever the plan changes the document
						bool back = host.UndoPlan();
						AppliedHost = null;
						if (o.StepsRun > 0 || !back)
						{
							o.Messages.Add(back
								? new Bilingual("The steps already done were taken back; nothing was changed.", "Les étapes déjà faites ont été annulées ; rien n'a été modifié.")
								: new Bilingual("Some of the changes could not be taken back here; use Rhino's Undo to return to the state before this command.", "Une partie des changements n'a pas pu être annulée ici ; utilisez Annuler de Rhino pour revenir à l'état d'avant cette commande."));
						}
					}
					State = PlanState.Failed;
					return o;
				}
				o.StepsRun++;
				if (r.Message != null && r.Message.En.Length > 0)
				{
					o.Messages.Add(r.Message);
				}
			}
			o.Ok = true;
			State = PlanState.Applied;
			return o;
		}
		finally
		{
			if (recorded)
			{
				host.EndPlan();
			}
		}
	}

	/// <summary>Takes the whole plan back.</summary>
	public bool Undo(IIntentHost host)
	{
		if (State != PlanState.Applied || !ChangesDocument)
		{
			return false;
		}
		IIntentHost applied = AppliedHost ?? host;
		bool ok = applied.UndoPlan();
		AppliedHost = null;
		if (ok)
		{
			State = PlanState.Undone;
			return true;
		}
		return false;
	}
}
