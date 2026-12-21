using System;
using System.Collections.ObjectModel;
using Eto.Forms;
using Terra.Core;

namespace Terra.UI;

internal sealed class RampRow : SettingRow
{
	private readonly DropDown _ramp = new DropDown();

	private readonly Button _edit = new Button
	{
		Text = Loc.T("ramp.edit")
	};

	private string? _customJson;

	private string _base = "";

	public Func<string?, string?>? EditRamp { get; set; }

	/// <summary>Called when the person pressed Exit in the ramp window: the tool that holds this row (the wizard) leaves too.</summary>
	public Action? ExitRequested { get; set; }

	public override string Text
	{
		get
		{
			string text;
			if (!(((ListControl)_ramp).SelectedKey == "\u0001custom"))
			{
				text = ((ListControl)_ramp).SelectedKey;
				if (text == null)
				{
					return "";
				}
			}
			else
			{
				text = "\u0001" + _customJson;
			}
			return text;
		}
	}

	public string? CustomJson => _customJson;

	public RampRow(SettingEntry e)
		: base(e)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Expected O, but got Unknown
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Expected O, but got Unknown
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_0056: Unknown result type (might be due to invalid IL or missing references)
		//IL_005d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Expected O, but got Unknown
		//IL_007e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0083: Unknown result type (might be due to invalid IL or missing references)
		//IL_0093: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a3: Expected O, but got Unknown
		string[] ramps = ChoiceLabels.Ramps;
		foreach (string text in ramps)
		{
			((Collection<IListItem>)(object)((ListControl)_ramp).Items).Add((IListItem)new ListItem
			{
				Text = text,
				Key = text
			});
		}
		((Collection<IListItem>)(object)((ListControl)_ramp).Items).Add((IListItem)new ListItem
		{
			Text = Loc.T("ramp.custom"),
			Key = "\u0001custom"
		});
		base.Editor = (Control)(object)_ramp;
		((Control)_ramp).ToolTip = ((Control)base.Label).ToolTip;
		((Control)_edit).ToolTip = Loc.T("ramp.edit");
		((ListControl)_ramp).SelectedIndexChanged += delegate
		{
			base.Changed?.Invoke();
		};
		_edit.Click += delegate
		{
			string text2 = EditRamp?.Invoke(_customJson);
			if (RampEditorDialog.IsExit(text2))
			{
				ExitRequested?.Invoke();
				return;
			}
			if (text2 != null)
			{
				_customJson = text2;
				((ListControl)_ramp).SelectedIndex = ((Collection<IListItem>)(object)((ListControl)_ramp).Items).Count - 1;
				base.Changed?.Invoke();
			}
		};
	}

	public override void Load(Job j)
	{
		//IL_00ae: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00da: Expected O, but got Unknown
		_customJson = (string.IsNullOrWhiteSpace(j.Style.CustomRampJson) ? null : j.Style.CustomRampJson);
		if (_customJson != null)
		{
			((ListControl)_ramp).SelectedIndex = ((Collection<IListItem>)(object)((ListControl)_ramp).Items).Count - 1;
		}
		else
		{
			int num = ((Collection<IListItem>)(object)((ListControl)_ramp).Items).Count - 1;
			int num2 = -1;
			for (int i = 0; i < num; i++)
			{
				if (string.Equals(((Collection<IListItem>)(object)((ListControl)_ramp).Items)[i].Key, j.Style.Ramp, StringComparison.OrdinalIgnoreCase))
				{
					num2 = i;
					break;
				}
			}
			if (num2 < 0)
			{
				((Collection<IListItem>)(object)((ListControl)_ramp).Items).Insert(num, (IListItem)new ListItem
				{
					Text = j.Style.Ramp,
					Key = j.Style.Ramp
				});
				num2 = num;
			}
			((ListControl)_ramp).SelectedIndex = num2;
		}
		_base = Text;
	}

	public override bool TryApply(Job j, out string err)
	{
		err = "";
		if (Text == _base)
		{
			return true;
		}
		if (((ListControl)_ramp).SelectedKey == "\u0001custom")
		{
			if (_customJson == null)
			{
				err = Loc.T("ramp.edit");
				return false;
			}
			j.Style.CustomRampJson = _customJson;
		}
		else
		{
			j.Style.CustomRampJson = null;
			if (!JobOptions.TrySet(j, base.Entry.Path, ((ListControl)_ramp).SelectedKey ?? "", out err))
			{
				return false;
			}
		}
		_base = Text;
		return true;
	}

	protected override Control EditorCell()
	{
		return FormLayout.Bar(FormLayout.Sized((Control)(object)_ramp), (Control)_edit);
	}
}
