using System;
using System.IO;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;

namespace Terra.UI;

public sealed class ResultDialog : Dialog<string>
{
	private readonly BuildOutcome _o;

	private readonly Job _job;

	public ResultDialog(BuildOutcome outcome, Job job, string? wizardPlacement = null, (int X, int Y, int W, int H)? mainWindow = null)
	{
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_0068: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fa: Unknown result type (might be due to invalid IL or missing references)
		//IL_0104: Unknown result type (might be due to invalid IL or missing references)
		//IL_010d: Expected O, but got Unknown
		//IL_010d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0112: Unknown result type (might be due to invalid IL or missing references)
		//IL_011f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0128: Expected O, but got Unknown
		//IL_0170: Unknown result type (might be due to invalid IL or missing references)
		//IL_0175: Unknown result type (might be due to invalid IL or missing references)
		//IL_017c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0185: Expected O, but got Unknown
		//IL_01de: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f3: Unknown result type (might be due to invalid IL or missing references)
		//IL_0205: Expected O, but got Unknown
		//IL_022b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0230: Unknown result type (might be due to invalid IL or missing references)
		//IL_0237: Unknown result type (might be due to invalid IL or missing references)
		//IL_023e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0249: Unknown result type (might be due to invalid IL or missing references)
		//IL_0261: Expected O, but got Unknown
		//IL_0261: Unknown result type (might be due to invalid IL or missing references)
		//IL_0266: Unknown result type (might be due to invalid IL or missing references)
		//IL_0267: Unknown result type (might be due to invalid IL or missing references)
		//IL_026c: Unknown result type (might be due to invalid IL or missing references)
		//IL_027c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0297: Expected O, but got Unknown
		//IL_0297: Unknown result type (might be due to invalid IL or missing references)
		//IL_029f: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a8: Expected O, but got Unknown
		//IL_02a8: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ad: Unknown result type (might be due to invalid IL or missing references)
		//IL_02bf: Expected O, but got Unknown
		//IL_02da: Unknown result type (might be due to invalid IL or missing references)
		//IL_02df: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f3: Unknown result type (might be due to invalid IL or missing references)
		//IL_030a: Expected O, but got Unknown
		//IL_030a: Unknown result type (might be due to invalid IL or missing references)
		//IL_030f: Unknown result type (might be due to invalid IL or missing references)
		//IL_031c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0323: Unknown result type (might be due to invalid IL or missing references)
		//IL_033a: Expected O, but got Unknown
		//IL_036b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0370: Unknown result type (might be due to invalid IL or missing references)
		//IL_0380: Unknown result type (might be due to invalid IL or missing references)
		//IL_0396: Unknown result type (might be due to invalid IL or missing references)
		//IL_039c: Unknown result type (might be due to invalid IL or missing references)
		//IL_03a7: Expected O, but got Unknown
		string wizardPlacement2 = wizardPlacement;
		base._002Ector();
		ResultDialog resultDialog = this;
		_o = outcome;
		_job = job;
		bool french = Loc.French;
		((Window)this).Title = Loc.T("result.title");
		((Window)this).Resizable = false;
		((Panel)this).Padding = Padding.op_Implicit(12);
		((Window)this).AutoSize = true;
		((Panel)this).MinimumSize = new Size(380, 0);
		ResultLevel resultLevel = ResultCard.Level(outcome);
		int num = resultLevel switch
		{
			ResultLevel.Green => Accessibility.Palette.Pass, 
			ResultLevel.Amber => Accessibility.Palette.Warn, 
			_ => Accessibility.Palette.Block, 
		};
		string text2 = resultLevel switch
		{
			ResultLevel.Green => "● ", 
			ResultLevel.Amber => "▲ ", 
			_ => "■ ", 
		};
		Label val = new Label
		{
			Text = text2 + ResultCard.Badge(outcome, french),
			Font = SystemFonts.Bold((float?)Accessibility.Scaled(14f), (FontDecoration)0),
			TextColor = Color.FromArgb(num),
			Wrap = (WrapMode)1
		};
		Label val2 = new Label
		{
			Text = ResultCard.Summary(outcome, french),
			Wrap = (WrapMode)1
		};
		Button val3 = Make("report", Loc.T("result.report"));
		((Control)val3).Enabled = !string.IsNullOrEmpty(outcome.ReportPath);
		((CommonControl)val3).Font = SystemFonts.Bold((float?)null, (FontDecoration)0);
		StackLayout val4 = new StackLayout
		{
			Orientation = (Orientation)1,
			Spacing = 6
		};
		foreach (NextStep item in NextSteps.All)
		{
			val4.Items.Add(StackLayoutItem.op_Implicit((Control)(object)Make(item.Id, item.Label(french))));
		}
		Button val5 = new Button
		{
			Text = Loc.T("result.preset"),
			ToolTip = Loc.T("result.preset.tip")
		};
		val5.Click += delegate
		{
			resultDialog.SavePreset();
		};
		val4.Items.Add(StackLayoutItem.op_Implicit((Control)(object)val5));
		TextArea content = new TextArea
		{
			ReadOnly = true,
			Wrap = false,
			Height = 190,
			Text = string.Join("\n", ResultCard.CheckLines(outcome))
		};
		Expander val6 = new Expander
		{
			Header = (Control)new Label
			{
				Text = Loc.T("result.checks"),
				Font = SystemFonts.Bold((float?)null, (FontDecoration)0)
			},
			Content = (Control)(object)content,
			Expanded = false
		};
		Button val7 = new Button
		{
			Text = Loc.T("result.done")
		};
		val7.Click += delegate
		{
			((Dialog<string>)(object)resultDialog).Close("done");
		};
		((Dialog)this).AbortButton = val7;
		Label val8 = new Label
		{
			Text = ResultCard.SizeLine(outcome, french),
			Wrap = (WrapMode)1,
			Visible = (ResultCard.SizeLine(outcome, french).Length > 0)
		};
		Label val9 = new Label
		{
			Text = ResultCard.GapLine(outcome, french),
			Wrap = (WrapMode)1,
			Visible = (ResultCard.GapLine(outcome, french).Length > 0)
		};
		((Panel)this).Content = (Control)(object)FormLayout.Column((Control)val, (Control)val2, (Control)val8, (Control)val9, FormLayout.Bar((Control)val3), (Control)new Label
		{
			Text = Loc.T("result.next"),
			Font = SystemFonts.Bold((float?)null, (FontDecoration)0),
			TextColor = Color.FromArgb(Accessibility.Palette.Navy)
		}, (Control)val4, (Control)val6, FormLayout.Bar((Control)val7));
		val6.ExpandedChanged += delegate
		{
			Application.Instance.AsyncInvoke((Action)delegate
			{
				//IL_0008: Unknown result type (might be due to invalid IL or missing references)
				try
				{
					((Control)resultDialog).Size = new Size(-1, -1);
				}
				catch (Exception ex2) when (((ex2 is InvalidOperationException || ex2 is NotSupportedException) ? 1 : 0) != 0)
				{
				}
			});
		};
		((Control)this).Shown += delegate
		{
			//IL_0014: Unknown result type (might be due to invalid IL or missing references)
			//IL_0019: Unknown result type (might be due to invalid IL or missing references)
			//IL_0098: Unknown result type (might be due to invalid IL or missing references)
			try
			{
				RectangleF workingArea = (((Window)resultDialog).Screen ?? Screen.PrimaryScreen).WorkingArea;
				WindowPlacement.Rect rect = CardPlacement.Position(wizardPlacement2, (int)Math.Round((double)((Control)resultDialog).Width + 0.0), (int)Math.Round((double)((Control)resultDialog).Height + 0.0), mainWindow, ((RectangleF)(ref workingArea)).X, ((RectangleF)(ref workingArea)).Y, ((RectangleF)(ref workingArea)).Width, ((RectangleF)(ref workingArea)).Height);
				((Window)resultDialog).Location = new Point(rect.X, rect.Y);
			}
			catch (Exception ex) when (((ex is InvalidOperationException || ex is NotSupportedException || ex is NullReferenceException) ? 1 : 0) != 0)
			{
			}
		};
		Button Make(string id, string text, string tip = "")
		{
			//IL_000d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0012: Unknown result type (might be due to invalid IL or missing references)
			//IL_0019: Unknown result type (might be due to invalid IL or missing references)
			//IL_0027: Unknown result type (might be due to invalid IL or missing references)
			//IL_003a: Expected O, but got Unknown
			Button val10 = new Button
			{
				Text = text,
				ToolTip = tip
			};
			string key = id;
			val10.Click += delegate
			{
				((Dialog<string>)(object)resultDialog).Close(key);
			};
			return val10;
		}
	}

	private void SavePreset()
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Expected O, but got Unknown
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0044: Expected O, but got Unknown
		//IL_0046: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Invalid comparison between Unknown and I4
		//IL_00d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_008f: Unknown result type (might be due to invalid IL or missing references)
		SaveFileDialog val = new SaveFileDialog
		{
			Title = Loc.T("result.preset"),
			FileName = "my-terrain-settings.terrapreset"
		};
		((FileDialog)val).Filters.Add(new FileFilter("Terrain preset", new string[1] { ".terrapreset" }));
		if ((int)((CommonDialog)val).ShowDialog((Window)(object)this) != 1)
		{
			return;
		}
		try
		{
			SettingsPreset.FromJob(_job, Path.GetFileNameWithoutExtension(((FileDialog)val).FileName)).Save(((FileDialog)val).FileName);
			MessageBox.Show((Control)(object)this, ((FileDialog)val).FileName, Loc.T("result.preset"), (MessageBoxButtons)0, (MessageBoxType)0, (MessageBoxDefaultButton)0);
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			MessageBox.Show((Control)(object)this, ex.Message, Loc.T("result.preset"), (MessageBoxButtons)0, (MessageBoxType)2, (MessageBoxDefaultButton)0);
		}
	}
}
