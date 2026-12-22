using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;

namespace Terra.UI;

/// <summary>
/// The data list of the wizard (FixZ): the sentence that counts the files, one line for EVERY file or folder that was added with its plain status, and, directly under, what to do for each file that cannot be used.
/// The owner pressed "Add folder", chose a folder of map layers and saw an empty list, "11 files cannot be used" and a blank "Details of the check". The lines come from <see cref="DataLines"/>, which decides
/// everything headlessly; this control only shows them: the buttons raise events and the wizard acts.
/// </summary>
public sealed class DataListView : Panel
{
	private readonly Label _head = new Label
	{
		Wrap = WrapMode.Word,
		Font = SystemFonts.Bold()
	};

	private readonly ListBox _list = new ListBox
	{
		Height = 150
	};

	private readonly Label _detail = new Label
	{
		Wrap = WrapMode.Word,
		TextColor = Color.FromArgb(Accessibility.Palette.HintText)
	};

	private readonly TextArea _problems = new TextArea
	{
		ReadOnly = true,
		Wrap = true,
		Height = 110
	};

	private readonly Label _problemsHead = new Label
	{
		Text = Loc.T("data.lines.problems"),
		Font = SystemFonts.Bold()
	};

	private readonly Label _mixed = new Label
	{
		Wrap = WrapMode.Word,
		TextColor = Color.FromArgb(Accessibility.Palette.Warn)
	};

	private readonly Button _setCrs = new Button
	{
		Text = Loc.T("data.btn.setcrs"),
		ToolTip = Loc.T("data.btn.setcrs.tip")
	};

	private readonly Button _setAll = new Button
	{
		Text = Loc.T("data.btn.setall"),
		ToolTip = Loc.T("data.btn.setall.tip")
	};

	private readonly Button _keep = new Button
	{
		Text = Loc.T("data.btn.keep"),
		ToolTip = Loc.T("data.btn.keep.tip")
	};

	private readonly Button _find = new Button
	{
		Text = Loc.T("data.btn.find"),
		ToolTip = Loc.T("data.btn.find.tip")
	};

	private readonly Button _remove = new Button
	{
		Text = Loc.T("data.btn.remove"),
		ToolTip = Loc.T("data.btn.remove.tip")
	};

	private IReadOnlyList<DataLine> _lines = Array.Empty<DataLine>();

	/// <summary>Raised with the path of the line whose coordinate system is to be set.</summary>
	public Action<string>? SetCrsRequested { get; set; }

	/// <summary>Raised for "Use the same for all files" (every file that needs a coordinate system).</summary>
	public Action? SetAllRequested { get; set; }

	/// <summary>Raised with the path of a line: keep only the files of the coordinate system of that file.</summary>
	public Action<string>? KeepSystemRequested { get; set; }

	/// <summary>Raised for "Find data for my place...".</summary>
	public Action? FindDataRequested { get; set; }

	/// <summary>Raised with the path of the line to take out of the list.</summary>
	public Action<string>? RemoveRequested { get; set; }

	/// <summary>False when the sentence is shown by the card around the list (the quick start page).</summary>
	public bool ShowHead
	{
		get => _head.Visible;
		set => _head.Visible = value;
	}

	/// <summary>The lines now shown (for the tests of the wizard's wiring and for the details of the check).</summary>
	public IReadOnlyList<DataLine> Lines => _lines;

	public DataListView()
	{
		_head.Text = Loc.T("quick.nodata");
		_detail.Text = Loc.T("data.lines.pick");
		_setCrs.Enabled = false;
		_remove.Enabled = false;
		_keep.Visible = false;
		_find.Visible = false;
		_mixed.Visible = false;
		_problems.Visible = false;
		_problemsHead.Visible = false;
		_setAll.Visible = false;
		_list.SelectedIndexChanged += delegate
		{
			ShowSelection();
		};
		_list.MouseDoubleClick += delegate
		{
			DataLine? l = Selected();
			if (l != null && l.CanSetCrs)
			{
				SetCrsRequested?.Invoke(l.Path);
			}
		};
		_setCrs.Click += delegate
		{
			DataLine? l = Selected();
			if (l != null)
			{
				SetCrsRequested?.Invoke(l.Path);
			}
		};
		_setAll.Click += delegate
		{
			SetAllRequested?.Invoke();
		};
		_keep.Click += delegate
		{
			DataLine? l = Selected();
			if (l != null)
			{
				KeepSystemRequested?.Invoke(l.Path);
			}
		};
		_find.Click += delegate
		{
			FindDataRequested?.Invoke();
		};
		_remove.Click += delegate
		{
			DataLine? l = Selected();
			if (l != null)
			{
				RemoveRequested?.Invoke(l.Path);
			}
		};
		Content = FormLayout.Column(_head, _find == null ? null : FormLayout.Bar(_find), _list, _detail, FormLayout.Bar(_setCrs, _setAll, _keep, _remove), _mixed, _problemsHead, _problems);
	}

	private DataLine? Selected()
	{
		int i = _list.SelectedIndex;
		return i >= 0 && i < _lines.Count ? _lines[i] : null;
	}

	private static string Mark(DataLineStatus s)
	{
		switch (s)
		{
		case DataLineStatus.Ok:
			return "\u25CF ";
		case DataLineStatus.NeedsCrs:
			return "\u25B2 ";
		case DataLineStatus.Cannot:
			return "\u25A0 ";
		case DataLineStatus.Checking:
			return "\u25CC ";
		default:
			return "\u25CB ";
		}
	}

	private void ShowSelection()
	{
		DataLine? l = Selected();
		_detail.Text = l == null ? Loc.T("data.lines.pick") : l.Detail;
		_setCrs.Enabled = l != null && l.CanSetCrs;
		_remove.Enabled = l != null;
		_keep.Enabled = l != null && l.Status == DataLineStatus.Ok;
	}

	/// <summary>Shows the lines. The selection is kept when the file is still there.</summary>
	/// <param name="lines">One per file.</param>
	/// <param name="summary">The counts and the sentence.</param>
	/// <param name="mixedText">The sentence about files of several coordinate systems ("" when there is one).</param>
	public void Update(IReadOnlyList<DataLine> lines, DataLineSummary summary, string mixedText)
	{
		string keep = Selected()?.Path ?? "";
		_lines = lines;
		_head.Text = summary.Headline;
		Collection<IListItem> items = (Collection<IListItem>)_list.Items;
		items.Clear();
		foreach (DataLine l in lines)
		{
			items.Add(new ListItem
			{
				Text = Mark(l.Status) + l.Row,
				Key = l.Path
			});
		}
		int at = keep.Length == 0 ? -1 : lines.ToList().FindIndex(l => l.Path == keep);
		_list.SelectedIndex = at;
		ShowSelection();
		List<DataLine> problems = lines.Where(l => l.Status == DataLineStatus.Cannot || l.Status == DataLineStatus.NeedsCrs).ToList();
		_problems.Text = string.Join("\n\n", problems.Select(l => l.FileName + ": " + l.Text + (l.NextStep.Length > 0 ? "\n    " + l.NextStep : "")));
		_problems.Visible = problems.Count > 0;
		_problemsHead.Visible = problems.Count > 0;
		_setAll.Visible = lines.Count(l => l.Status == DataLineStatus.NeedsCrs) > 1;
		_find.Visible = summary.OfferFindData && lines.Count > 0;
		_mixed.Text = mixedText;
		_mixed.Visible = mixedText.Length > 0;
		_keep.Visible = mixedText.Length > 0;
	}
}
