using System;
using System.Collections.Generic;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;
using Terra.Audit;
using Terra.Core;

namespace Terra.UI;

public sealed class AuditListView : Panel
{
	private readonly List<AuditRow> _rows = new List<AuditRow>();

	private readonly Panel _table = new Panel();

	private readonly CheckBox _selectAll = new CheckBox
	{
		ThreeState = true,
		Text = Loc.T("audit.selectall")
	};

	private readonly TextArea _evidence = new TextArea
	{
		ReadOnly = true,
		Wrap = true,
		Height = 130
	};

	private AuditHandled _handled = new AuditHandled();

	private TriState _state;

	private bool _sync;

	private AuditRow? _selected;

	public Action<AuditRow>? FixRequested { get; set; }

	public Action? AcknowledgementChanged { get; set; }

	public IReadOnlyList<AuditRow> Rows => _rows;

	public TriState SelectAllState => _state;

	public AuditListView()
	{
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Expected O, but got Unknown
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Expected O, but got Unknown
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Unknown result type (might be due to invalid IL or missing references)
		//IL_005c: Expected O, but got Unknown
		//IL_0085: Unknown result type (might be due to invalid IL or missing references)
		//IL_008b: Expected O, but got Unknown
		//IL_008e: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ad: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b3: Expected O, but got Unknown
		//IL_00b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bd: Expected O, but got Unknown
		//IL_00d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d8: Expected O, but got Unknown
		//IL_00d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e2: Expected O, but got Unknown
		//IL_00f7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fd: Expected O, but got Unknown
		//IL_00fd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0107: Expected O, but got Unknown
		_selectAll.CheckedChanged += delegate
		{
			if (!_sync)
			{
				bool value = AckSelection.ClickTicksAll(_state);
				foreach (AuditRow item in _rows.Where((AuditRow r) => r.Tickable))
				{
					item.Ack = value;
				}
				Rebuild();
				AcknowledgementChanged?.Invoke();
			}
		};
		TableLayout val = new TableLayout();
		val.Spacing = new Size(4, 6);
		val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell((Control)(object)_selectAll, true)
		}));
		val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell((Control)(object)_table, true)
		}));
		val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell((Control)(object)_evidence, true)
		}));
		((Panel)this).Content = (Control)(object)val;
		((TextControl)_evidence).Text = Loc.T("audit.pick");
		UpdateSelectAll();
	}

	public void Clear()
	{
		_rows.Clear();
		_selected = null;
		_table.Content = null;
		((TextControl)_evidence).Text = "";
		UpdateSelectAll();
	}

	public void Fill(IEnumerable<AuditItem> items, WarnPolicy policy, Func<AuditItem, bool> isAcknowledged, AuditHandled handled)
	{
		_handled = handled;
		_rows.Clear();
		_selected = null;
		foreach (AuditItem item in items)
		{
			_rows.Add(new AuditRow
			{
				Item = item,
				Policy = policy,
				Ack = isAcknowledged(item)
			});
		}
		((TextControl)_evidence).Text = Loc.T("audit.pick");
		Rebuild();
	}

	public void SetAcknowledged(bool tick, string? id = null)
	{
		string id2 = id;
		foreach (AuditRow item in _rows.Where((AuditRow r) => r.Tickable && (id2 == null || r.Id == id2)))
		{
			item.Ack = tick;
		}
		Rebuild();
		AcknowledgementChanged?.Invoke();
	}

	private void UpdateSelectAll()
	{
		List<AuditRow> list = _rows.Where((AuditRow r) => r.Tickable).ToList();
		_state = AckSelection.Of(list.Count, list.Count((AuditRow r) => r.Ack == true));
		_sync = true;
		try
		{
			CheckBox selectAll = _selectAll;
			selectAll.Checked = _state switch
			{
				TriState.Checked => true, 
				TriState.Unchecked => false, 
				_ => null, 
			};
			((Control)_selectAll).Enabled = list.Count > 0;
		}
		finally
		{
			_sync = false;
		}
	}

	private void Select(AuditRow r)
	{
		_selected = r;
		string value = AuditPlain.Meaning(r.Id, Loc.French);
		((TextControl)_evidence).Text = $"{r.Id}  {r.Name}  [{r.Status}]\n{Loc.T("audit.what")}: {value}\n\n{Loc.T("audit.technical")}: {r.Evidence}" + ((r.Item.Message != null) ? ("\n\n" + r.Item.Message) : "");
	}

	private static Color StatusColour(string status)
	{
		//IL_0048: Unknown result type (might be due to invalid IL or missing references)
		return Color.FromArgb(status switch
		{
			"PASS" => Accessibility.Palette.Pass, 
			"WARN" => Accessibility.Palette.Warn, 
			"BLOCK" => Accessibility.Palette.Block, 
			_ => Accessibility.Palette.HintText, 
		});
	}

	private void Rebuild()
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0009: Unknown result type (might be due to invalid IL or missing references)
		//IL_0014: Expected O, but got Unknown
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Expected O, but got Unknown
		//IL_004a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0050: Expected O, but got Unknown
		//IL_0062: Unknown result type (might be due to invalid IL or missing references)
		//IL_0068: Expected O, but got Unknown
		//IL_007a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0080: Expected O, but got Unknown
		//IL_0092: Unknown result type (might be due to invalid IL or missing references)
		//IL_0098: Expected O, but got Unknown
		//IL_0098: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a2: Expected O, but got Unknown
		//IL_0153: Unknown result type (might be due to invalid IL or missing references)
		//IL_015a: Expected O, but got Unknown
		//IL_00e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0112: Unknown result type (might be due to invalid IL or missing references)
		//IL_0127: Expected O, but got Unknown
		//IL_03b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ba: Expected O, but got Unknown
		//IL_0194: Unknown result type (might be due to invalid IL or missing references)
		//IL_0199: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ae: Expected O, but got Unknown
		//IL_01ae: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ef: Expected O, but got Unknown
		//IL_01ef: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f4: Unknown result type (might be due to invalid IL or missing references)
		//IL_0218: Unknown result type (might be due to invalid IL or missing references)
		//IL_021f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0226: Unknown result type (might be due to invalid IL or missing references)
		//IL_023e: Expected O, but got Unknown
		//IL_023e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0243: Unknown result type (might be due to invalid IL or missing references)
		//IL_0255: Expected O, but got Unknown
		//IL_02ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_02db: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e5: Expected O, but got Unknown
		//IL_0352: Unknown result type (might be due to invalid IL or missing references)
		//IL_0358: Expected O, but got Unknown
		//IL_035d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0363: Expected O, but got Unknown
		//IL_0368: Unknown result type (might be due to invalid IL or missing references)
		//IL_036e: Expected O, but got Unknown
		//IL_0373: Unknown result type (might be due to invalid IL or missing references)
		//IL_0379: Expected O, but got Unknown
		//IL_037e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0384: Expected O, but got Unknown
		//IL_0384: Unknown result type (might be due to invalid IL or missing references)
		//IL_038e: Expected O, but got Unknown
		TableLayout val = new TableLayout
		{
			Spacing = new Size(10, 6)
		};
		val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[5]
		{
			new TableCell((Control)(object)Head(Loc.T("audit.ack")), false),
			new TableCell((Control)(object)Head(Loc.T("audit.col.id")), false),
			new TableCell((Control)(object)Head(Loc.T("audit.result")), false),
			new TableCell((Control)(object)Head(Loc.T("audit.col.found")), true),
			new TableCell((Control)(object)Head(Loc.T("audit.col.fix")), false)
		}));
		foreach (AuditRow row2 in _rows)
		{
			Control val2;
			if (row2.Tickable)
			{
				CheckBox cb = new CheckBox
				{
					Checked = (row2.Ack == true),
					ToolTip = Loc.T("audit.ack")
				};
				AuditRow row = row2;
				cb.CheckedChanged += delegate
				{
					row.Ack = cb.Checked == true;
					UpdateSelectAll();
					AcknowledgementChanged?.Invoke();
				};
				val2 = (Control)(object)cb;
			}
			else
			{
				val2 = (Control)new Label();
			}
			object obj;
			if (row2.Item.Status != "PASS")
			{
				string text = _handled.LabelKey(row2.Id);
				if (text != null)
				{
					obj = Loc.T(text);
					goto IL_0192;
				}
			}
			obj = null;
			goto IL_0192;
			IL_0192:
			string text2 = (string)obj;
			Label val3 = new Label
			{
				Text = row2.Id,
				VerticalAlignment = (VerticalAlignment)1
			};
			Label val4 = new Label
			{
				Text = row2.Status,
				Font = SystemFonts.Bold((float?)null, (FontDecoration)0),
				TextColor = StatusColour(row2.Status),
				VerticalAlignment = (VerticalAlignment)1
			};
			Label val5 = new Label
			{
				Text = AuditPlain.RowText(row2.Id, row2.Status, row2.Name, text2, Loc.French),
				Wrap = (WrapMode)1,
				VerticalAlignment = (VerticalAlignment)1,
				ToolTip = AuditPlain.Meaning(row2.Id, Loc.French)
			};
			Button val6 = new Button
			{
				Text = Loc.T("audit.fix.button")
			};
			string toolTip;
			(string, string[]) fix;
			if (text2 != null)
			{
				((Control)val6).Enabled = false;
				toolTip = text2;
			}
			else if (AuditFixes.TryGet(row2.Id, out fix))
			{
				toolTip = Loc.T(fix.Item1);
				AuditRow rr = row2;
				val6.Click += delegate
				{
					FixRequested?.Invoke(rr);
				};
			}
			else
			{
				((Control)val6).Enabled = false;
				toolTip = Loc.T("audit.fix.nothing");
			}
			((Control)val6).ToolTip = toolTip;
			Panel val7 = new Panel
			{
				Content = (Control)(object)val6,
				ToolTip = toolTip
			};
			AuditRow picked = row2;
			Control[] array = (Control[])(object)new Control[3]
			{
				(Control)val3,
				(Control)val4,
				(Control)val5
			};
			for (int i = 0; i < array.Length; i++)
			{
				array[i].MouseDown += delegate
				{
					Select(picked);
				};
			}
			val.Rows.Add(new TableRow((TableCell[])(object)new TableCell[5]
			{
				new TableCell(val2, false),
				new TableCell((Control)(object)val3, false),
				new TableCell((Control)(object)val4, false),
				new TableCell((Control)(object)val5, true),
				new TableCell((Control)(object)val7, false)
			}));
		}
		val.Rows.Add(new TableRow());
		_table.Content = (Control)(object)val;
		UpdateSelectAll();
		if (_selected != null)
		{
			_rows.Contains(_selected);
		}
		static Label Head(string s)
		{
			//IL_0000: Unknown result type (might be due to invalid IL or missing references)
			//IL_0005: Unknown result type (might be due to invalid IL or missing references)
			//IL_000c: Unknown result type (might be due to invalid IL or missing references)
			//IL_0021: Unknown result type (might be due to invalid IL or missing references)
			//IL_0027: Unknown result type (might be due to invalid IL or missing references)
			//IL_0032: Expected O, but got Unknown
			return new Label
			{
				Text = s,
				Font = SystemFonts.Bold((float?)null, (FontDecoration)0),
				TextColor = Color.FromArgb(Accessibility.Palette.Navy)
			};
		}
	}
}
