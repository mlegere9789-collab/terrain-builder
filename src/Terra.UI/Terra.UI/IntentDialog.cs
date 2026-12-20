using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;
using Terra.Intent;

namespace Terra.UI;

/// <summary>
/// The TerrainDo window: a box to type in, an example that changes by itself (and names places in many countries), the plan that was understood,
/// a question when something is unclear, the optional online helper behind a consent, Back and Exit. The window never applies anything itself:
/// it returns what the person chose and the command applies the plan.
/// </summary>
public sealed class IntentDialog : Dialog<DialogAction>
{
	private readonly IntentDialogModel _model;

	private readonly LlmAssist _assist;

	private readonly TextBox _box = new TextBox();

	private readonly Label _example = new Label { Wrap = WrapMode.Word, TextColor = Color.FromArgb(Accessibility.Palette.HintText) };

	private readonly Label _selection = new Label { Wrap = WrapMode.Word };

	private readonly StackLayout _result = new StackLayout { Orientation = Orientation.Vertical, Spacing = 6, Padding = new Padding(4) };

	private readonly Label _llmState = new Label { Wrap = WrapMode.Word };

	private readonly Label _busy = new Label { Wrap = WrapMode.Word, Visible = false, Font = Eto.Drawing.SystemFonts.Bold() };

	private readonly UITimer _timer = new UITimer { Interval = 8.0 };

	private Button _apply;

	private Button _undo;

	public IntentDialog(IntentDialogModel model, LlmAssist assist)
	{
		_model = model;
		_assist = assist;
		Title = Loc.T("intent.ui.title");
		Resizable = true;
		Padding = new Padding(10);
		RectangleF wa = Screen.PrimaryScreen.WorkingArea;
		WindowPlacement.Rect r = WindowPlacement.Compute(null, wa.X, wa.Y, wa.Width, wa.Height, 600, 460, 860, 700);
		AutoSize = false;
		MinimumSize = new Size(r.MinWidth, r.MinHeight);
		Size = new Size(r.Width, r.Height);
		Location = new Point(r.X, r.Y);
		AbortButton = null;
		_box.Text = model.Text;
		_box.PlaceholderText = Loc.T("intent.ui.placeholder");
		_box.TextChanged += delegate { _model.Text = _box.Text; };
		_timer.Elapsed += delegate
		{
			if (_box.Text.Length == 0)
			{
				_model.NextExample();
				ShowExample();
			}
		};
		Closed += delegate { _timer.Stop(); };
		Build();
		ShowExample();
		Refresh();
		_timer.Start();
	}

	private void ShowExample()
	{
		_example.Text = Loc.T("intent.ui.example") + " " + _model.ExampleText;
	}

	private void Build()
	{
		Label head = new Label { Text = Loc.T("intent.ui.title"), Font = SystemFonts.Bold(14f) };
		Label intro = new Label { Text = Loc.T("intent.ui.intro"), Wrap = WrapMode.Word };
		Button understand = new Button { Text = Loc.T("intent.ui.understand") };
		understand.Click += delegate { Understand(); };
		_box.KeyDown += delegate (object s, KeyEventArgs e)
		{
			if (e.Key == Keys.Enter)
			{
				e.Handled = true;
				Understand();
			}
		};
		Button another = new Button { Text = Loc.T("intent.ui.nextExample") };
		another.Click += delegate
		{
			_model.NextExample();
			ShowExample();
		};
		Button use = new Button { Text = Loc.T("intent.ui.useExample") };
		use.Click += delegate
		{
			_model.UseExample();
			_box.Text = _model.Text;
		};
		Button pick = new Button { Text = Loc.T("intent.ui.select") };
		pick.Click += delegate { Finish(DialogAction.SelectObjects); };
		Button help = new Button { Text = Loc.T("intent.ui.help") };
		help.Click += delegate
		{
			_model.Text = _model.Lang == Lang.Fr ? "que sais-tu faire" : "what can you do";
			_box.Text = _model.Text;
			Understand();
		};
		StackLayout row1 = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6 };
		row1.Items.Add(new StackLayoutItem(_box, true));
		row1.Items.Add(understand);
		StackLayout row2 = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6 };
		row2.Items.Add(new StackLayoutItem(_example, true));
		row2.Items.Add(another);
		row2.Items.Add(use);
		StackLayout row3 = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6 };
		row3.Items.Add(new StackLayoutItem(_selection, true));
		row3.Items.Add(pick);
		row3.Items.Add(help);
		Scrollable scroll = new Scrollable { Content = _result, Border = BorderType.Bezel, ExpandContentWidth = true };
		Control llm = BuildLlm();
		Content = new TableLayout
		{
			Spacing = new Size(6, 8),
			Rows =
			{
				new TableRow(head),
				new TableRow(intro),
				new TableRow(row3),
				new TableRow(row1),
				new TableRow(row2),
				new TableRow(_busy),
				new TableRow(scroll) { ScaleHeight = true },
				new TableRow(llm),
				new TableRow(Buttons())
			}
		};
	}

	private Control Buttons()
	{
		Button back = new Button { Text = Loc.T("intent.ui.back") };
		back.Click += delegate
		{
			_model.Back();
			Refresh();
		};
		Button exit = new Button { Text = Loc.T("intent.ui.exit") };
		exit.Click += delegate { Finish(DialogAction.Exit); };
		_undo = new Button { Text = Loc.T("intent.ui.undo") };
		_undo.Click += delegate { Finish(DialogAction.Undo); };
		_apply = new Button { Text = Loc.T("intent.ui.apply"), Font = SystemFonts.Bold() };
		_apply.Click += delegate { Finish(DialogAction.Apply); };
		StackLayout row = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 8 };
		row.Items.Add(back);
		row.Items.Add(exit);
		row.Items.Add(new StackLayoutItem(null, true));
		row.Items.Add(_undo);
		row.Items.Add(_apply);
		DefaultButton = _apply;
		return row;
	}

	private Control BuildLlm()
	{
		CheckBox enable = new CheckBox { Text = Loc.T("intent.ui.llm.enable"), Checked = _model.Options.LlmEnabled };
		CheckBox agree = new CheckBox { Text = Loc.T("intent.ui.llm.consent"), Checked = _model.Options.LlmConsentVersion == LlmDisclosure.Version };
		Button show = new Button { Text = Loc.T("intent.ui.llm.what") };
		show.Click += delegate
		{
			string body = _assist != null ? _assist.Preview(_model.Text.Length > 0 ? _model.Text : _model.ExampleText, _model.Session.Engine.Registry, _model.Context().Today, _model.Lang).Body : "";
			MessageBox.Show(_model.Disclosure + "\n\n" + Loc.T("intent.ui.llm.body") + "\n" + body, Loc.T("intent.ui.llm.group"), MessageBoxButtons.OK);
		};
		enable.CheckedChanged += delegate
		{
			_model.EnableLlm(enable.Checked == true);
			UpdateLlm();
		};
		agree.CheckedChanged += delegate
		{
			_model.GiveConsent(agree.Checked == true);
			if (agree.Checked != true)
			{
				enable.Checked = false;
			}
			UpdateLlm();
		};
		StackLayout col = new StackLayout { Orientation = Orientation.Vertical, Spacing = 4, Padding = new Padding(4) };
		col.Items.Add(new Label { Text = Loc.T("intent.ui.llm.tip"), Wrap = WrapMode.Word });
		col.Items.Add(show);
		col.Items.Add(agree);
		col.Items.Add(enable);
		col.Items.Add(_llmState);
		UpdateLlm();
		Expander ex = new Expander { Header = new Label { Text = Loc.T("intent.ui.llm.group"), Font = SystemFonts.Bold() }, Content = col, Expanded = false };
		return ex;
	}

	private void UpdateLlm()
	{
		LlmState s = _model.LlmState(_assist);
		if (_assist == null)
		{
			s = LlmGate.Check(_model.Options, false);
		}
		Bilingual b = LlmGate.Explain(s);
		_llmState.Text = b.Get(_model.Lang) + (_assist != null ? "  " + Loc.F("intent.ui.llm.sent", _assist.Sent) : "");
	}

	private void Understand()
	{
		if (_box.Text.Trim().Length == 0)
		{
			return;
		}
		_model.Text = _box.Text;
		if (_assist != null && _assist.State == LlmState.Ready)
		{
			// the online helper may take seconds: ask on a worker thread and keep the window alive
			IntentContext snapshot = _model.Context();
			string text = _model.Text;
			_busy.Text = Loc.T("intent.ui.waiting");
			_busy.Visible = true;
			if (_apply != null)
			{
				_apply.Enabled = false;
			}
			Task.Run(() => _model.Session.Submit(text, snapshot)).ContinueWith(t => Application.Instance.AsyncInvoke(delegate
			{
				_busy.Visible = false;
				if (t.Status == TaskStatus.RanToCompletion)
				{
					_model.ShowView(t.Result);
				}
				Refresh();
			}));
			return;
		}
		_model.Understand();
		Refresh();
	}

	private void Finish(DialogAction a)
	{
		_model.Request(a);
		Close(a);
	}

	private void Refresh()
	{
		string sel = _model.SelectionText;
		_selection.Text = sel.Length == 0 ? Loc.T("intent.ui.selectionNone") : Loc.F("intent.ui.selection", sel);
		_result.Items.Clear();
		SessionView v = _model.View;
		if (v != null)
		{
			Lang lang = _model.Lang;
			if (v.Kind == ViewKind.PlanReady)
			{
				_result.Items.Add(new Label { Text = Loc.T("intent.ui.plan"), Font = SystemFonts.Bold() });
				if (_model.Options.ShowUnderstanding)
				{
					_result.Items.Add(new Label { Text = Loc.T("intent.ui.confidence." + _model.ConfidenceWord), Wrap = WrapMode.Word, TextColor = Color.FromArgb(Accessibility.Palette.HintText) });
				}
				int n = 1;
				foreach (string line in _model.PlanLines)
				{
					_result.Items.Add(new Label { Text = n++ + ". " + line, Wrap = WrapMode.Word });
				}
				if (v.Plan != null)
				{
					foreach (Bilingual a in v.Plan.Assumptions)
					{
						_result.Items.Add(new Label { Text = Loc.T("intent.ui.assumed") + " " + a.Get(lang), Wrap = WrapMode.Word });
					}
					foreach (Bilingual w in v.Plan.Warnings)
					{
						_result.Items.Add(new Label { Text = Loc.T("intent.ui.check") + " " + w.Get(lang), Wrap = WrapMode.Word });
					}
				}
				_result.Items.Add(new Label { Text = Loc.T("intent.ui.nothingYet"), Wrap = WrapMode.Word, Font = SystemFonts.Bold() });
			}
			else if (v.Kind == ViewKind.Question && v.Question != null)
			{
				_result.Items.Add(new Label { Text = Loc.T("intent.ui.question"), Font = SystemFonts.Bold() });
				_result.Items.Add(new Label { Text = v.Question.Text.Get(lang), Wrap = WrapMode.Word });
				for (int i = 0; i < v.Question.Options.Count; i++)
				{
					int index = i;
					Button b = new Button { Text = v.Question.Options[i].Label.Get(lang) };
					b.Click += delegate
					{
						_model.Choose(index);
						Refresh();
					};
					_result.Items.Add(b);
				}
				if (v.Question.FreeSlot.Length > 0)
				{
					TextBox answer = new TextBox { PlaceholderText = Loc.T("intent.ui.typeAnswer") };
					Button go = new Button { Text = Loc.T("intent.ui.answer") };
					go.Click += delegate
					{
						_model.Answer(answer.Text);
						Refresh();
					};
					_result.Items.Add(answer);
					_result.Items.Add(go);
				}
				if (v.Question.Code == "E1114")
				{
					Button selBtn = new Button { Text = Loc.T("intent.ui.select") };
					selBtn.Click += delegate { Finish(DialogAction.SelectObjects); };
					_result.Items.Add(selBtn);
				}
			}
			else
			{
				_result.Items.Add(new Label { Text = Loc.T("intent.ui.result"), Font = SystemFonts.Bold() });
				_result.Items.Add(new Label { Text = v.Message.Get(lang), Wrap = WrapMode.Word });
			}
			foreach (Bilingual note in v.Notes)
			{
				_result.Items.Add(new Label { Text = note.Get(lang), Wrap = WrapMode.Word, TextColor = Color.FromArgb(Accessibility.Palette.HintText) });
			}
		}
		if (_apply != null)
		{
			_apply.Enabled = _model.CanApply;
			_undo.Enabled = _model.CanUndo;
		}
		UpdateLlm();
	}
}
