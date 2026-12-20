namespace Terra.Core;

public static class AckSelection
{
	public static TriState Of(int warnings, int ticked)
	{
		if (warnings > 0 && ticked > 0)
		{
			if (ticked < warnings)
			{
				return TriState.Mixed;
			}
			return TriState.Checked;
		}
		return TriState.Unchecked;
	}

	public static bool ClickTicksAll(TriState current)
	{
		return current != TriState.Checked;
	}

	public static TriState After(TriState current)
	{
		if (!ClickTicksAll(current))
		{
			return TriState.Unchecked;
		}
		return TriState.Checked;
	}
}
