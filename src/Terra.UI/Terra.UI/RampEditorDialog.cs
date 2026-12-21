using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;
using Terra.Style;

namespace Terra.UI;

public sealed class RampEditorDialog : Dialog<string?>
{
	private sealed class StopRow
	{
		public string At { get; set; } = "";


		public string Color { get; set; } = "#000000";

	}

	private RampDefinition _def;

	private readonly GridView _grid = new GridView
	{
		AllowMultipleSelection = false
	};

	private readonly Drawable _preview = new Drawable
	{
		Height = 56,
		MinimumSize = new Size(360, 56)
	};

	private readonly DropDown _interp = new DropDown();

	private readonly TextBox _name = new TextBox();

	/// <summary>What the window returns when Exit was pressed: not a ramp, so a caller that does not know it never stores it. <see cref="IsExit"/> tells it apart.</summary>
	public const string ExitSentinel = "\u0001exit";

	public static bool IsExit(string? returned) => string.Equals(returned, ExitSentinel, StringComparison.Ordinal);

	private readonly Label _msg = new Label();

	private readonly Label _cvd = new Label();

	private readonly Button _ok = new Button
	{
		Text = Loc.T("cmd.rampeditordialog.01")
	};

	private readonly ObservableCollection<StopRow> _rows = new ObservableCollection<StopRow>();

	private readonly double _zmin;

	private readonly double _zmax;

	public RampEditorDialog(RampDefinition? start, double zmin, double zmax)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Expected O, but got Unknown
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Expected O, but got Unknown
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Expected O, but got Unknown
		//IL_0043: Unknown result type (might be due to invalid IL or missing references)
		//IL_004d: Expected O, but got Unknown
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0058: Expected O, but got Unknown
		//IL_0059: Unknown result type (might be due to invalid IL or missing references)
		//IL_0063: Expected O, but got Unknown
		//IL_0064: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Unknown result type (might be due to invalid IL or missing references)
		//IL_0079: Expected O, but got Unknown
		//IL_0112: Unknown result type (might be due to invalid IL or missing references)
		//IL_0128: Unknown result type (might be due to invalid IL or missing references)
		//IL_012d: Unknown result type (might be due to invalid IL or missing references)
		//IL_017f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0198: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_0225: Unknown result type (might be due to invalid IL or missing references)
		//IL_022c: Expected O, but got Unknown
		//IL_023f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0246: Expected O, but got Unknown
		//IL_02bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c2: Expected O, but got Unknown
		//IL_02d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_02dc: Expected O, but got Unknown
		//IL_03d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_03d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_03e6: Expected O, but got Unknown
		//IL_03f8: Unknown result type (might be due to invalid IL or missing references)
		//IL_03fd: Unknown result type (might be due to invalid IL or missing references)
		//IL_040e: Expected O, but got Unknown
		//IL_0420: Unknown result type (might be due to invalid IL or missing references)
		//IL_0425: Unknown result type (might be due to invalid IL or missing references)
		//IL_0437: Expected O, but got Unknown
		//IL_044a: Unknown result type (might be due to invalid IL or missing references)
		//IL_044f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0461: Expected O, but got Unknown
		//IL_04fd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0502: Unknown result type (might be due to invalid IL or missing references)
		//IL_0512: Unknown result type (might be due to invalid IL or missing references)
		//IL_051a: Expected O, but got Unknown
		//IL_0566: Unknown result type (might be due to invalid IL or missing references)
		//IL_056d: Expected O, but got Unknown
		//IL_0571: Unknown result type (might be due to invalid IL or missing references)
		//IL_058d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0593: Expected O, but got Unknown
		//IL_0593: Unknown result type (might be due to invalid IL or missing references)
		//IL_0598: Unknown result type (might be due to invalid IL or missing references)
		//IL_05a4: Expected O, but got Unknown
		//IL_05cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_05d3: Expected O, but got Unknown
		//IL_05d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_05dd: Expected O, but got Unknown
		_zmin = zmin;
		_zmax = ((zmax > zmin) ? zmax : (zmin + 1.0));
		_def = start ?? new RampDefinition("Custom", RampPositionMode.Absolute, RampInterpolation.Oklab, new RampStopDef[3]
		{
			new RampStopDef(zmin, "#2C7BB6"),
			new RampStopDef((zmin + zmax) / 2.0, "#FFFFBF"),
			new RampStopDef(zmax, "#D7191C")
		});
		((Window)this).Title = Loc.T("ramp.title");
		((Panel)this).Padding = (Padding)(10);
		((Window)this).Resizable = true;
		RectangleF workingArea = Screen.PrimaryScreen.WorkingArea;
		WindowPlacement.Rect rect = WindowPlacement.Compute(null, workingArea.X, workingArea.Y, workingArea.Width, workingArea.Height, 480, 400, 640, 620);
		((Window)this).AutoSize = false;
		((Panel)this).MinimumSize = new Size(rect.MinWidth, rect.MinHeight);
		((Control)this).Size = new Size(rect.Width, rect.Height);
		((Window)this).Location = new Point(rect.X, rect.Y);
		string[] array = Compat.EnumGetNames<RampInterpolation>();
		foreach (string text in array)
		{
			((ListControl)_interp).Items.Add(text);
		}
		((ListControl)_interp).SelectedIndex = (int)_def.Interpolation;
		((TextControl)_name).Text = _def.Name;
		GridColumnCollection columns = ((Grid)_grid).Columns;
		GridColumn val = new GridColumn();
		val.HeaderText = Loc.T("ramp.elevation");
		GridColumn obj = val;
		TextBoxCell val2 = new TextBoxCell();
		((SingleValueCell<string>)(object)val2).Binding = (IIndirectBinding<string>)(object)Binding.Delegate<StopRow, string>((StopRow r) => r.At, (StopRow r, string v) => r.At = v);
		obj.DataCell = (Cell)(object)val2;
		val.Editable = true;
		val.Width = 140;
		((Collection<GridColumn>)(object)columns).Add(val);
		GridColumnCollection columns2 = ((Grid)_grid).Columns;
		val = new GridColumn();
		val.HeaderText = Loc.T("ramp.colour");
		GridColumn obj2 = val;
		val2 = new TextBoxCell();
		((SingleValueCell<string>)(object)val2).Binding = (IIndirectBinding<string>)(object)Binding.Delegate<StopRow, string>((StopRow r) => r.Color, (StopRow r, string v) => r.Color = v);
		obj2.DataCell = (Cell)(object)val2;
		val.Editable = true;
		val.Width = 140;
		((Collection<GridColumn>)(object)columns2).Add(val);
		_grid.DataStore = _rows;
		Fill();
		_rows.CollectionChanged += delegate
		{
			Refresh();
		};
		((Grid)_grid).CellEdited += delegate
		{
			Refresh();
		};
		((ListControl)_interp).SelectedIndexChanged += delegate
		{
			Refresh();
		};
		((TextControl)_name).TextChanged += delegate
		{
			Refresh();
		};
		_preview.Paint += delegate(object? _, PaintEventArgs e)
		{
			Draw(e.Graphics);
		};
		Button val3 = new Button
		{
			Text = Loc.T("ramp.add")
		};
		val3.Click += delegate
		{
			double num;
			if (_rows.Count <= 0)
			{
				num = _zmin;
			}
			else
			{
				ObservableCollection<StopRow> rows = _rows;
				num = ParseOr(rows[rows.Count - 1].At, _zmax) + 1.0;
			}
			double num2 = num;
			_rows.Add(new StopRow
			{
				At = num2.ToString("0.###", CultureInfo.InvariantCulture),
				Color = "#808080"
			});
		};
		Button val4 = new Button
		{
			Text = Loc.T("remove")
		};
		val4.Click += delegate
		{
			if (((Grid)_grid).SelectedRows.Any())
			{
				_rows.RemoveAt(((Grid)_grid).SelectedRows.First());
			}
		};
		Button val5 = new Button
		{
			Text = Loc.T("ramp.reverse")
		};
		val5.Click += delegate
		{
			RampDefinition rampDefinition2 = Current();
			if (rampDefinition2 != null)
			{
				_def = rampDefinition2.Reverse();
				Fill();
			}
		};
		Button val6 = new Button
		{
			Text = Loc.T(DialogNav.BackKey),
			ToolTip = Loc.T(DialogNav.BackTipKey)
		};
		val6.Click += delegate
		{
			base.Close((string)null);
		};
		Button exitButton = new Button
		{
			Text = Loc.T(DialogNav.ExitKey),
			ToolTip = Loc.T(DialogNav.ExitTipKey)
		};
		exitButton.Click += delegate
		{
			base.Close(ExitSentinel);
		};
		_ok.Click += delegate
		{
			RampDefinition rampDefinition = Current();
			if (rampDefinition != null && rampDefinition.Validate().IsValid)
			{
				base.Close(rampDefinition.ToJson());
			}
		};
		((Dialog)this).DefaultButton = _ok;
		((Dialog)this).AbortButton = val6;
		((Control)_grid).Height = 170;
		Scrollable val7 = FormLayout.Scroll((Control)(object)FormLayout.Stack((Control)FormLayout.Form((Loc.T("ramp.name"), (Control)(object)_name), (Loc.T("ramp.interp"), (Control)(object)_interp)), (Control)new Label
		{
			Text = Loc.T("ramp.hint"),
			Wrap = (WrapMode)1
		}, (Control)_grid, FormLayout.Bar((Control)val3, (Control)val4, (Control)val5), (Control)_preview, (Control)_cvd, (Control)_msg));
		TableLayout val8 = new TableLayout();
		val8.Spacing = new Size(4, 8);
		val8.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell((Control)(object)val7, true)
		})
		{
			ScaleHeight = true
		});
		val8.Rows.Add(new TableRow((TableCell[])(object)new TableCell[1]
		{
			new TableCell(FormLayout.Bar((Control)_ok, (Control)val6, (Control)exitButton), false)
		}));
		((Panel)this).Content = (Control)(object)val8;
		Refresh();
	}

	private static double ParseOr(string s, double d)
	{
		if (!double.TryParse(s?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
		{
			return d;
		}
		return result;
	}

	private void Fill()
	{
		_rows.Clear();
		foreach (RampStopDef stop in _def.Stops)
		{
			_rows.Add(new StopRow
			{
				At = stop.At.ToString("0.###", CultureInfo.InvariantCulture),
				Color = stop.Color
			});
		}
	}

	private RampDefinition? Current()
	{
		List<RampStopDef> list = new List<RampStopDef>();
		foreach (StopRow row in _rows)
		{
			if (!double.TryParse((row.At ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) || !Compat.IsFinite(result))
			{
				return null;
			}
			list.Add(new RampStopDef(result, (row.Color ?? "").Trim()));
		}
		return new RampDefinition(string.IsNullOrWhiteSpace(((TextControl)_name).Text) ? "Custom" : ((TextControl)_name).Text, RampPositionMode.Absolute, (RampInterpolation)Math.Max(0, ((ListControl)_interp).SelectedIndex), list);
	}

	private void Refresh()
	{
		RampDefinition rampDefinition = Current();
		if (rampDefinition == null)
		{
			((TextControl)_msg).Text = Loc.T("ramp.unreadable");
			((Control)_ok).Enabled = false;
			((Control)_preview).Invalidate();
			return;
		}
		RampValidation rampValidation = rampDefinition.Validate();
		((TextControl)_msg).Text = ((rampValidation.Errors.Count > 0) ? string.Join("; ", rampValidation.Errors) : string.Join("; ", rampValidation.Warnings));
		((Control)_ok).Enabled = rampValidation.IsValid;
		_def = rampDefinition;
		if (rampValidation.IsValid)
		{
			try
			{
				RampAccessibilityReport rampAccessibilityReport = RampAccessibility.Check(rampDefinition.ToRamp(_zmin, _zmax));
				((TextControl)_cvd).Text = System.FormattableString.Invariant($"{Loc.T("ramp.cvd")}: {(rampAccessibilityReport.Passed ? "OK" : "!")}  (min ΔE {rampAccessibilityReport.Score:0.0})");
			}
			catch (Exception ex) when (((ex is TerraException || ex is ArgumentException) ? 1 : 0) != 0)
			{
				((TextControl)_cvd).Text = "";
			}
		}
		((Control)_preview).Invalidate();
	}

	private void Draw(Graphics g)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0092: Unknown result type (might be due to invalid IL or missing references)
		//IL_0110: Unknown result type (might be due to invalid IL or missing references)
		//IL_0136: Unknown result type (might be due to invalid IL or missing references)
		g.Clear(Colors.White);
		RampDefinition rampDefinition = Current();
		if (rampDefinition == null || !rampDefinition.Validate().IsValid)
		{
			return;
		}
		PerceptualRamp perceptualRamp = rampDefinition.ToRamp(_zmin, _zmax);
		int num = Math.Max(10, ((Control)_preview).Width - 2);
		for (int i = 0; i < num; i++)
		{
			double z = _zmin + (_zmax - _zmin) * (double)i / (double)(num - 1);
			Rgb rgb = perceptualRamp.At(z);
			g.FillRectangle(Color.FromArgb((int)rgb.R, (int)rgb.G, (int)rgb.B, 255), (float)(1 + i), 0f, 1f, 36f);
		}
		foreach (RampStopDef stop in rampDefinition.Stops)
		{
			float num2 = (float)(1.0 + (stop.At - _zmin) / (_zmax - _zmin) * (double)(num - 1));
			if (!(num2 < 0f) && !(num2 > (float)num))
			{
				g.DrawLine(Colors.Black, num2, 30f, num2, 42f);
				g.DrawText(SystemFonts.Default((float?)8f, (FontDecoration)0), Colors.Black, num2 - 12f, 42f, stop.At.ToString("0.#", CultureInfo.InvariantCulture));
			}
		}
	}
}
