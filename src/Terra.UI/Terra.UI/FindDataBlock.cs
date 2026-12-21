using System;
using Eto.Drawing;
using Eto.Forms;
using Terra.Core;
using Terra.Pipeline;

namespace Terra.UI;

/// <summary>
/// The "where does my data come from?" block of the wizard's data cards (QC-4 M-4): a sentence on what to do next, the button that finds data for any place on Earth, the Online data switch with the
/// sentence on what is sent, and the IGN France download button, which is shown only when the area is inside France.
/// What is shown is decided by <see cref="DataStartModel"/>; this class only draws it.
/// </summary>
public sealed class FindDataBlock : Panel
{
	private readonly Label _hint;

	private readonly Label _consent;

	private readonly Button _find;

	private readonly CheckBox _online;

	private readonly CheckBox _autoFetch;

	private readonly Func<bool>? _getAuto;

	private readonly Action<bool>? _setAuto;

	private readonly Button _ign;

	private readonly Func<bool> _getOnline;

	private readonly Action<bool> _setOnline;

	private bool _syncing;

	public FindDataBlock(Func<bool> getOnline, Action<bool> setOnline, Action find, Action ignDownload, Func<bool>? getAuto = null, Action<bool>? setAuto = null)
	{
		_getAuto = getAuto;
		_setAuto = setAuto;
		_getOnline = getOnline;
		_setOnline = setOnline;
		_hint = new Label { Wrap = WrapMode.Word, TextColor = Color.FromArgb(Accessibility.Palette.HintText) };
		_consent = new Label { Wrap = WrapMode.Word, TextColor = Color.FromArgb(Accessibility.Palette.HintText) };
		_find = new Button { Text = Loc.T("finddata.button"), ToolTip = Loc.T("finddata.button.tip") };
		_find.Click += delegate
		{
			find();
		};
		_online = new CheckBox { Text = Loc.T("finddata.online"), ToolTip = Loc.T("place.onlinedata.tip") };
		_online.CheckedChanged += delegate
		{
			if (!_syncing)
			{
				_setOnline(_online.Checked == true);
				Update(_lastJob, _lastHasData);
			}
		};
		// site data after the build (off until the person agrees): shown only where the plug-in can store the choice
		_autoFetch = new CheckBox { Text = Loc.T("wizard.autofetch"), ToolTip = Loc.T("wizard.autofetch.tip"), Visible = getAuto != null && setAuto != null };
		_autoFetch.CheckedChanged += delegate
		{
			if (!_syncing)
			{
				_setAuto?.Invoke(_autoFetch.Checked == true);
			}
		};
		_ign = new Button { Text = Loc.T("download.tiles"), ToolTip = Loc.T("download.tiles.tip") };
		_ign.Click += delegate
		{
			ignDownload();
		};
		StackLayout bar = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6 };
		bar.Items.Add(new StackLayoutItem(_find));
		bar.Items.Add(new StackLayoutItem(_ign));
		StackLayout col = new StackLayout { Spacing = 4, HorizontalContentAlignment = HorizontalAlignment.Stretch };
		col.Items.Add(_hint);
		col.Items.Add(bar);
		col.Items.Add(_online);
		col.Items.Add(_autoFetch);
		col.Items.Add(_consent);
		Content = col;
		Update(null, false);
	}

	private Job? _lastJob;

	private bool _lastHasData;

	/// <summary>Shows what <see cref="DataStartModel.Decide"/> says for the job now.</summary>
	public void Update(Job? job, bool hasData)
	{
		_lastJob = job;
		_lastHasData = hasData;
		bool online = false;
		try
		{
			online = _getOnline();
		}
		catch (Exception ex) when (ex is InvalidOperationException || ex is NullReferenceException)
		{
		}
		DataStartModel.Card card = DataStartModel.Decide(job ?? new Job(), hasData, online);
		_hint.Text = Loc.T(card.HintKey);
		_consent.Text = card.ConsentKey.Length > 0 ? Loc.T(card.ConsentKey) : "";
		_consent.Visible = card.ConsentKey.Length > 0;
		_find.Visible = card.ShowFind;
		_find.Font = card.FindIsPrimary ? SystemFonts.Bold() : SystemFonts.Default();
		_ign.Visible = card.ShowIgn;
		_online.Visible = card.ShowOnlineSwitch;
		_syncing = true;
		try
		{
			_online.Checked = card.OnlineOn;
			bool auto = false;
			try
			{
				auto = _getAuto != null && _getAuto();
			}
			catch (Exception ex) when (ex is InvalidOperationException || ex is NullReferenceException)
			{
			}
			_autoFetch.Checked = auto;
		}
		finally
		{
			_syncing = false;
		}
	}
}
