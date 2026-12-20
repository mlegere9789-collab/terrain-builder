using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Intent;

public enum DialogAction
{
	None,
	/// <summary>Close the window and apply the shown plan (the command applies it, because applying may ask for clicks).</summary>
	Apply,
	Undo,
	/// <summary>Close the window so that objects can be selected, then open it again with the same request.</summary>
	SelectObjects,
	Exit
}

/// <summary>What the TerrainDo window shows and does, without any window: the text, the example that rotates, the last answer, the language model switches.</summary>
public sealed class IntentDialogModel
{
	public IntentDialogModel(IntentSession session, Func<IntentContext> context, Lang lang, IntentOptions options)
	{
		Session = session;
		Context = context;
		Lang = lang;
		Options = options ?? new IntentOptions();
	}

	public IntentSession Session { get; }

	public Func<IntentContext> Context { get; }

	public Lang Lang { get; set; }

	public IntentOptions Options { get; }

	public string Text { get; set; } = "";

	public SessionView View { get; private set; }

	public int ExampleIndex { get; private set; }

	public DialogAction Result { get; private set; }

	public ExampleSpec Example => Examples.At(ExampleIndex);

	public string ExampleText => Example.Get(Lang);

	public ExampleSpec NextExample()
	{
		int i = ExampleIndex;
		ExampleSpec e = Examples.Next(ref i, Context().SelectedKinds);
		ExampleIndex = i;
		return e;
	}

	public void UseExample()
	{
		Text = ExampleText;
	}

	public SessionView Understand()
	{
		View = Session.Submit(Text);
		return View;
	}

	/// <summary>Reads the request with document facts that were read beforehand, so that it may run on a worker thread.</summary>
	public SessionView Understand(IntentContext snapshot)
	{
		View = Session.Submit(Text, snapshot);
		return View;
	}

	public SessionView Choose(int option)
	{
		View = Session.Choose(option);
		return View;
	}

	public SessionView Answer(string text)
	{
		View = Session.Answer(text);
		return View;
	}

	/// <summary>Back: drops the plan or the question and returns to the text box.</summary>
	public void Back()
	{
		Session.Cancel();
		View = null;
	}

	public void Request(DialogAction a)
	{
		Result = a;
	}

	public void ShowView(SessionView v)
	{
		View = v;
	}

	public bool CanApply => View != null && View.Kind == ViewKind.PlanReady && Session.Plan != null;

	public bool CanUndo => Session.CanUndo;

	/// <summary>"high", "medium" or "low": the key suffix of the sentence about how sure the layer is.</summary>
	public string ConfidenceWord
	{
		get
		{
			if (View == null || View.Parse == null)
			{
				return "";
			}
			switch (View.Parse.Band)
			{
			case Band.Confident:
				return "high";
			case Band.Probable:
				return "medium";
			default:
				return "low";
			}
		}
	}

	public IReadOnlyList<string> PlanLines
	{
		get
		{
			if (View == null || View.Plan == null)
			{
				return new string[0];
			}
			return View.Plan.Steps.Select(s => s.Text.Get(Lang)).ToList();
		}
	}

	public string SelectionText
	{
		get
		{
			List<SceneItem> sel = Context().Selection.ToList();
			if (sel.Count == 0)
			{
				return "";
			}
			return string.Join(", ", sel.GroupBy(s => s.Kind).Select(g => g.Count() + " " + g.Key.ToString().ToLowerInvariant()));
		}
	}

	public LlmState LlmState(LlmAssist assist) => assist == null ? Terra.Intent.LlmState.Off : assist.State;

	public string Disclosure => LlmDisclosure.Text(Lang, Options.LlmEndpoint, Options.LlmModel);

	/// <summary>The person agrees to the current "what is sent" text. Only then, together with the switch, can anything be sent.</summary>
	public void GiveConsent(bool agreed)
	{
		if (agreed)
		{
			LlmDisclosure.Agree(Options);
		}
		else
		{
			Options.LlmConsentVersion = 0;
		}
		if (!agreed)
		{
			Options.LlmEnabled = false;
		}
	}

	public void EnableLlm(bool on)
	{
		Options.LlmEnabled = on;
	}
}
