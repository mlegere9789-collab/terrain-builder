using System.Globalization;
using Terra.Core;

namespace Terra.Intent;

/// <summary>Messages of the natural-language layer (codes 1110 to 1119). The French texts are in the string catalogue.</summary>
public static class IntentMessages
{
	public static readonly string[] Codes = { "W1110", "W1111", "E1112", "W1113", "E1114", "I1115", "I1116", "E1117", "W1118", "E1119" };

	public static Msg W1110()
	{
		return new Msg("W1110", Severity.Warn, "The request was not understood well enough to act; nothing was changed.", "", "Say it in other words, or try one of the examples.");
	}

	public static Msg W1111(string said)
	{
		return new Msg("W1111", Severity.Warn, "The request says not to do something; nothing was changed.", said, "Say what you do want instead.");
	}

	public static Msg E1112(string what, string module)
	{
		return new Msg("E1112", Severity.Block, what + " is not available in this session: the " + module + " tools are not connected here.", module, "Nothing was done; the other parts of the request are not affected.");
	}

	public static Msg W1113(string text)
	{
		return new Msg("W1113", Severity.Warn, "The number " + text + " can be read two ways.", text, "Choose one, or write the number without separators.");
	}

	public static Msg E1114(string what)
	{
		return new Msg("E1114", Severity.Block, "Nothing suitable is selected: " + what + ".", what, "Select it in the viewport, then ask again.");
	}

	public static Msg I1115(int steps)
	{
		return new Msg("I1115", Severity.Info, "A plan of " + steps.ToString(CultureInfo.InvariantCulture) + " step(s) is ready; nothing changes until you confirm.", "", "");
	}

	public static Msg I1116(int steps)
	{
		return new Msg("I1116", Severity.Info, "The plan was applied (" + steps.ToString(CultureInfo.InvariantCulture) + " step(s)); Undo takes it back.", "", "");
	}

	public static Msg E1117(string why)
	{
		return new Msg("E1117", Severity.Block, "The online language model cannot be used: " + why + ".", why, "It is optional; the built-in grammar works without it.");
	}

	public static Msg W1118(string why)
	{
		return new Msg("W1118", Severity.Warn, "The language model's answer was not usable and was ignored.", why, "Say the request in other words.");
	}

	public static Msg E1119(string why)
	{
		return new Msg("E1119", Severity.Block, "The plan could not be carried out: " + why + ".", why, "Nothing was changed.");
	}
}
