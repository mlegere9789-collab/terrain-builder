using System;
using System.Collections.Generic;

namespace Terra.Core;

/// <summary>How a window of one page lets a person leave it, the same way everywhere (the wizard has Back and Exit; so does every other window).</summary>
public enum DialogExit
{
	/// <summary>Leave this window and return to where it was opened from (the wizard, the panel or the command line); what was typed here is kept when the window applies its changes on closing.</summary>
	Back,

	/// <summary>Leave this window and end the whole tool that opened it.</summary>
	Exit,

	/// <summary>The window's own main action (Apply, Go, Use these): it also returns to where the window was opened from.</summary>
	Done
}

/// <summary>The words and decisions for Back and Exit of the single-page windows (Materials, Settings, Where, Colour ramp, Result). Windows return these names as text so a caller can read them without Rhino.</summary>
public static class DialogNav
{
	public const string BackName = "back";

	public const string ExitName = "exit";

	public const string DoneName = "done";

	public const string BackKey = "nav.back";

	public const string ExitKey = "nav.exit";

	public const string BackTipKey = "nav.back.tip";

	public const string ExitTipKey = "nav.exit.tip";

	public static string Name(DialogExit e)
	{
		switch (e)
		{
		case DialogExit.Back:
			return BackName;
		case DialogExit.Exit:
			return ExitName;
		default:
			return DoneName;
		}
	}

	/// <summary>The exit a returned name stands for. A name that is not one of the three (a cancelled window returns null, an old caller "close" or "cancel") is a Back: the safe way out that changes nothing more.</summary>
	public static DialogExit Parse(string name)
	{
		if (string.Equals(name, ExitName, StringComparison.Ordinal))
		{
			return DialogExit.Exit;
		}
		if (string.Equals(name, DoneName, StringComparison.Ordinal))
		{
			return DialogExit.Done;
		}
		return DialogExit.Back;
	}

	/// <summary>Does this way out end the tool that opened the window (and not just the window)?</summary>
	public static bool EndsTool(string name)
	{
		return Parse(name) == DialogExit.Exit;
	}

	/// <summary>The keys of the labels of the two buttons every one-page window carries, in the order they are shown.</summary>
	public static IReadOnlyList<string> ButtonKeys => new[] { BackKey, ExitKey };
}
