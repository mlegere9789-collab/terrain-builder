using System;

namespace Terra.Core;

public static class WizardNav
{
	public readonly record struct State(bool BackEnabled, bool NextVisible, bool NextEnabled, bool BuildVisible);

	public static State For(int tab, int tabCount, int buildTab)
	{
		return new State(tab > 0, tab < buildTab, tab < tabCount - 1, tab >= buildTab);
	}

	public static int Move(int tab, int delta, int tabCount)
	{
		return Math.Max(0, Math.Min(tabCount - 1, tab + delta));
	}
}
