using System.Globalization;

namespace Terra.Core;

public static class WorkText
{
	public static string ProgressLine(string stage, WorkProgress p)
	{
		string text = ((p.Total > 0) ? $" ({p.Done.ToString(CultureInfo.InvariantCulture)}/{p.Total.ToString(CultureInfo.InvariantCulture)})" : "");
		return string.Format(CultureInfo.InvariantCulture, Localization.T("work.progress"), stage, StageText.Label(p.Step), text, p.Seconds.ToString("F0", CultureInfo.InvariantCulture));
	}
}
