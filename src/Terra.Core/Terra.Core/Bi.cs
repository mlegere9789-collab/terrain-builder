namespace Terra.Core;

/// <summary>
/// A text in both languages at the place where it is written: the English one for a run in English, the French one for a run in French (<see cref="Localization.French"/>, set by --lang fr or by the
/// language of the Rhino UI). It is for the generated sentences of the audit, the verification, the reports and the command-line summaries, whose wording depends on the numbers in them; the texts of the
/// user interface and the message catalogue stay in the string tables.
/// </summary>
public static class Bi
{
	public static string T(string english, string french)
	{
		return Localization.French ? Plurals.Resolve(french, true) : english;
	}
}
