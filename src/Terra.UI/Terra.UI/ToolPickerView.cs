using System;
using System.Collections.Generic;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;

namespace Terra.UI;

/// <summary>
/// "What do you want to do?": two drop-down lists (the kind of work, then the tool of that kind), a line that says what the chosen tool does, and a Start button. It is in the dockable panel and on the finish card of the wizard,
/// so that the city, the sun, people, trees, lawns, the garden, the site report, pictures, materials and the words command are one choice away without typing a command. The choices come from <see cref="ToolPicker"/>.
/// </summary>
public sealed class ToolPickerView : Panel
{
	private readonly IReadOnlyList<string> _areas;

	private readonly DropDown _area = new DropDown();

	private readonly DropDown _tool = new DropDown();

	private readonly Label _about = new Label { Wrap = WrapMode.Word, TextColor = Color.FromArgb(Accessibility.Palette.HintText) };

	private readonly Button _run = new Button();

	private readonly Action<PanelAction> _start;

	/// <param name="afterBuild">True on the finish card of the wizard (what to add to the terrain), false in the panel (every kind of work).</param>
	/// <param name="start">What to do with the chosen tool: the panel runs its command, the finish card closes and runs it after.</param>
	public ToolPickerView(bool afterBuild, Action<PanelAction> start)
	{
		_start = start;
		_areas = ToolPicker.AreasFor(afterBuild);
		foreach (string a in _areas)
		{
			_area.Items.Add(new ListItem { Text = ToolPicker.AreaLabel(a), Key = a });
		}
		_area.ToolTip = Loc.T("tools.area");
		_tool.ToolTip = Loc.T("tools.tool");
		_run.Text = Loc.T("tools.run");
		_run.ToolTip = Loc.T("tools.run.tip");
		_about.Text = ToolPicker.Describe(null);
		_area.SelectedIndexChanged += delegate
		{
			FillTools();
		};
		_tool.SelectedIndexChanged += delegate
		{
			ShowAbout();
		};
		_run.Click += delegate
		{
			PanelAction chosen = ToolPicker.Pick(_areas, _area.SelectedIndex, _tool.SelectedIndex);
			if (chosen != null)
			{
				_start(chosen);
			}
		};
		TableLayout row = new TableLayout { Spacing = new Size(6, 0) };
		row.Rows.Add(new TableRow(new TableCell(_tool, true), new TableCell(_run, false)));
		Content = FormLayout.Column(new Label { Text = Loc.T("tools.area"), TextColor = Color.FromArgb(Accessibility.Palette.HintText) }, _area, new Label { Text = Loc.T("tools.tool"), TextColor = Color.FromArgb(Accessibility.Palette.HintText) }, row, _about);
		if (_areas.Count > 0)
		{
			_area.SelectedIndex = 0;
		}
	}

	private void FillTools()
	{
		_tool.Items.Clear();
		if (_area.SelectedIndex < 0 || _area.SelectedIndex >= _areas.Count)
		{
			_about.Text = ToolPicker.Describe(null);
			return;
		}
		foreach (PanelAction a in ToolPicker.ToolsOf(_areas[_area.SelectedIndex]))
		{
			_tool.Items.Add(new ListItem { Text = ToolPicker.ToolLabel(a), Key = a.Id });
		}
		_tool.SelectedIndex = _tool.Items.Count > 0 ? 0 : -1;
		ShowAbout();
	}

	private void ShowAbout()
	{
		_about.Text = ToolPicker.Describe(ToolPicker.Pick(_areas, _area.SelectedIndex, _tool.SelectedIndex));
	}
}
