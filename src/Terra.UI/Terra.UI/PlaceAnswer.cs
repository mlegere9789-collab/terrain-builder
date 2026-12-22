using Terra.AnyPlace;
using Terra.Core;

namespace Terra.UI;

/// <summary>
/// The words of the "Where?" box when a place is not understood, as plain strings (no controls: tested without Rhino). The line is short: what is wrong and what to do about it,
/// without the code and the severity of a message of the command line.
/// </summary>
public static class PlaceAnswer
{
	/// <summary>The longest line the panel shows for a place that was not found; longer evidence is cut, the sentences stay whole.</summary>
	public const int MaxLine = 240;

	/// <summary>One short line for a message of the place module: its text, what it says about the input, and its advice.</summary>
	public static string Failure(Msg message, bool french)
	{
		Msg m = MessageLocalization.Localize(message, french);
		string line = m.Text;
		if (m.Evidence.Length > 0)
		{
			line += " " + m.Evidence + (m.Evidence.EndsWith(".", System.StringComparison.Ordinal) ? "" : ".");
		}
		if (m.Fix.Length > 0)
		{
			line += " " + m.Fix;
		}
		return line;
	}
}
