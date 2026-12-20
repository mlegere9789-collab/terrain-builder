using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Eto.Forms;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.UI;

/// <summary>
/// The setting "Coordinate system you name for the model" (Place.Crs) as a drop-down you can also type in (QC-1 N-16): the list is the whole EPSG registry, searched by the words
/// or the code you type (CrsChoices.Search); the systems that fit the place come first when the place is known; free text (a code, an alias, WKT, PROJ text) is allowed and is
/// checked (CrsChoices.Check) before it is accepted. The decisions are in Terra.Geodesy.CrsChoices; this class only shows them.
/// </summary>
internal sealed class CrsRow : SettingRow
{
	private readonly ComboBox _combo = new ComboBox
	{
		AutoComplete = true
	};

	private readonly Label _hint = new Label
	{
		Text = Loc.T("crs.row.hint"),
		Wrap = WrapMode.Word
	};

	private readonly UITimer _search = new UITimer
	{
		Interval = 0.35
	};

	private bool _filling;

	private IReadOnlyList<CrsListItem> _fixed = Array.Empty<CrsListItem>();

	/// <summary>The systems to offer before anything is typed: the one already named and the UTM zone of the place (CityCrsSuggestions); set by the owner of the row.</summary>
	public Func<IEnumerable<string>>? Suggest { get; set; }

	public override string Text => CrsChoices.CodeOf(_combo.Text ?? "");

	public CrsRow(SettingEntry e)
		: base(e)
	{
		base.Editor = _combo;
		_combo.ToolTip = base.Label.ToolTip;
		_hint.ToolTip = base.Label.ToolTip;
		_combo.TextChanged += delegate
		{
			if (_filling)
			{
				return;
			}
			_search.Stop();
			_search.Start();
			base.Changed?.Invoke();
		};
		_search.Elapsed += delegate
		{
			_search.Stop();
			Refill(_combo.Text ?? "");
		};
		_combo.LostFocus += delegate
		{
			ShowCheck();
		};
	}

	protected override void SetText(string t)
	{
		_filling = true;
		try
		{
			FillFixed();
			_combo.Text = t ?? "";
		}
		finally
		{
			_filling = false;
		}
	}

	private void FillFixed()
	{
		List<CrsListItem> list = new List<CrsListItem>();
		foreach (string code in (Suggest?.Invoke() ?? Enumerable.Empty<string>()).Where((string c) => !string.IsNullOrWhiteSpace(c)))
		{
			CrsCheck check = CrsChoices.Check(code);
			if (check.Kind == CrsCheckKind.Valid && list.All((CrsListItem x) => x.Id != check.Id))
			{
				list.Add(new CrsListItem(check.Id, CrsChoices.Label(check.Id, check.Name)));
			}
		}
		_fixed = list;
		Fill(list);
	}

	private void Refill(string typed)
	{
		string text = typed.Trim();
		if (text.Length == 0 || _fixed.Any((CrsListItem c) => string.Equals(c.Label, text, StringComparison.OrdinalIgnoreCase)))
		{
			return;
		}
		IReadOnlyList<CrsListItem> found = CrsChoices.Search(text, 30);
		_filling = true;
		try
		{
			string keep = _combo.Text;
			Fill(found.Count > 0 ? found : _fixed);
			_combo.Text = keep;
		}
		finally
		{
			_filling = false;
		}
	}

	private void Fill(IEnumerable<CrsListItem> choices)
	{
		Collection<IListItem> items = (Collection<IListItem>)(object)_combo.Items;
		items.Clear();
		items.Add(new ListItem
		{
			Text = Loc.T("crs.row.files"),
			Key = ""
		});
		foreach (CrsListItem c in choices)
		{
			items.Add(new ListItem
			{
				Text = c.Label,
				Key = c.Id
			});
		}
	}

	private string Describe(CrsCheck check, string typed)
	{
		switch (check.Kind)
		{
		case CrsCheckKind.Unknown:
			return Loc.F("crs.row.unknown", typed);
		case CrsCheckKind.NotImplemented:
			return Loc.F("crs.row.notimpl", check.Id, check.Name, check.Method);
		case CrsCheckKind.Unreadable:
			return Loc.F("crs.row.unreadable", check.Message);
		default:
			return "";
		}
	}

	private void ShowCheck()
	{
		string typed = Text;
		CrsCheck check = CrsChoices.Check(typed);
		if (check.Acceptable)
		{
			_hint.Text = check.Kind == CrsCheckKind.Valid ? Loc.F("crs.row.valid", check.Id, check.Name) : Loc.T("crs.row.hint");
		}
		else
		{
			_hint.Text = Describe(check, typed);
		}
	}

	public override bool TryApply(Job j, out string err)
	{
		err = "";
		if (IsEdited)
		{
			string typed = Text;
			CrsCheck check = CrsChoices.Check(typed);
			if (!check.Acceptable)
			{
				err = Describe(check, typed);
				ShowError(err);
				return false;
			}
		}
		return base.TryApply(j, out err);
	}

	protected override Control EditorCell()
	{
		return FormLayout.Stack(FormLayout.Sized(_combo), _hint);
	}
}
