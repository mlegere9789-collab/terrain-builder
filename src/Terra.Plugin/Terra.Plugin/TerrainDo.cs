using System;
using System.Collections.Generic;
using System.Linq;
using Eto.Forms;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using Terra.Core;
using Terra.Intent;
using Terra.RhinoBuild;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>
/// Natural-language commands in English or French: type what you want, see the plan, confirm. The window, or the command line when scripted.
/// Nothing is applied before the plan was shown and confirmed, and one Undo takes a whole plan back.
/// </summary>
public sealed class TerrainDo : TerraCommand
{
	public override string EnglishName => "TerrainDo";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		Lang lang = Loc.French ? Lang.Fr : Lang.En;
		Job job = TerraPlugin.Instance.LoadDefaults();
		IntentOptions opts = job.Intent;
		if (opts.ExampleLanguage == "en")
		{
			lang = Lang.En;
		}
		else if (opts.ExampleLanguage == "fr")
		{
			lang = Lang.Fr;
		}
		IntentEngine engine = new IntentEngine();
		engine.Registry.RegisterModule(new EnvironmentCommandModule());
		engine.Registry.RegisterModule(new RenderCommandModule());
		engine.Registry.RegisterModule(new PlantsCommandModule());
		engine.DiscoverModules();
		Func<IntentContext> context = () => RhinoIntentScene.Read(doc, Loc.French ? Lang.Fr : Lang.En);
		IntentSession session = new IntentSession(engine, () => new PluginIntentHost(doc), context);
		LlmAssist assist = new LlmAssist(() => opts, () => System.Environment.GetEnvironmentVariable(opts.LlmKeyVariable ?? ""), new HttpLlmClient());
		session.Assist = assist;
		try
		{
			if (mode == RunMode.Interactive)
			{
				return RunWindow(doc, session, assist, context, lang, job, opts);
			}
			return RunLine(doc, session, job);
		}
		finally
		{
			job.Intent = opts;
			TerraPlugin.Instance.SaveDefaults(job);
		}
	}

	private static Result RunWindow(RhinoDoc doc, IntentSession session, LlmAssist assist, Func<IntentContext> context, Lang lang, Job job, IntentOptions opts)
	{
		IntentDialogModel model = new IntentDialogModel(session, context, lang, opts);
		while (true)
		{
			IntentDialog dlg = new IntentDialog(model, assist);
			DialogAction action = ((Dialog<DialogAction>)dlg).ShowModal(RhinoEtoApp.MainWindow);
			job.Intent = opts;
			TerraPlugin.Instance.SaveDefaults(job);
			switch (action)
			{
			case DialogAction.Apply:
				Show(model, session.Confirm());
				break;
			case DialogAction.Undo:
				Show(model, session.Undo());
				break;
			case DialogAction.SelectObjects:
				{
					GetObject go = new GetObject();
					go.SetCommandPrompt(Loc.T("intent.cmd.select"));
					go.AcceptNothing(true);
					go.EnablePreSelect(true, true);
					go.GroupSelect = true;
					go.SubObjectSelect = false;
					go.GetMultiple(1, 0);
					if (model.Text.Trim().Length > 0)
					{
						model.Understand();
					}
					break;
				}
			default:
				doc.Views.Redraw();
				return Result.Success;
			}
		}
	}

	private static void Show(IntentDialogModel model, SessionView v)
	{
		model.ShowView(v);
		RhinoApp.WriteLine(v.Message.Get(model.Lang));
		doc_Redraw();
	}

	private static void doc_Redraw()
	{
		RhinoDoc d = RhinoDoc.ActiveDoc;
		if (d != null)
		{
			d.Views.Redraw();
		}
	}

	private static Result RunLine(RhinoDoc doc, IntentSession session, Job job)
	{
		GetString gs = new GetString();
		gs.SetCommandPrompt(Loc.T("intent.cmd.prompt"));
		gs.AcceptNothing(true);
		// the whole sentence: GetString.Get() stops at the first space ("add 10 trees" would give "add")
		GetResult gr = gs.GetLiteralString();
		if (gr != GetResult.String)
		{
			return Result.Cancel;
		}
		SessionView v = session.Submit(gs.StringResult());
		Lang lang = session.LastParse != null ? session.LastParse.Language : Lang.En;
		RhinoApp.WriteLine(v.Message.Get(lang));
		foreach (Bilingual n in v.Notes)
		{
			RhinoApp.WriteLine(n.Get(lang));
		}
		if (v.Kind == ViewKind.Question && v.Question != null)
		{
			for (int i = 0; i < v.Question.Options.Count; i++)
			{
				RhinoApp.WriteLine("  " + (i + 1) + ". " + v.Question.Options[i].Label.Get(lang));
			}
			return Result.Nothing;
		}
		if (v.Kind != ViewKind.PlanReady)
		{
			return Result.Nothing;
		}
		GetOption go = new GetOption();
		go.SetCommandPrompt(Loc.T("intent.cmd.confirm"));
		go.AcceptNothing(true);
		int iApply = go.AddOption(OptionPair.Of("Apply", Loc.T("intent.opt.apply")));
		int iCancel = go.AddOption(OptionPair.Of("Cancel", Loc.T("intent.opt.cancel")));
		GetResult r = go.Get();
		if (r == GetResult.Option && go.OptionIndex() == iApply)
		{
			SessionView done = session.Confirm();
			RhinoApp.WriteLine(done.Message.Get(lang));
			doc.Views.Redraw();
			return done.Kind == ViewKind.Applied ? Result.Success : Result.Failure;
		}
		session.Cancel();
		RhinoApp.WriteLine(Loc.T("intent.cmd.cancelled"));
		return Result.Cancel;
	}
}
