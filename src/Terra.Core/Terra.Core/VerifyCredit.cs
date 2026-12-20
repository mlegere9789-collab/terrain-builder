using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Terra.Core;

/// <summary>
/// The credit of a run, kept beside the options and never in them: <see cref="DerivedCredits"/> are the credits worked out from the records beside the data
/// (and the imagery service) for the run in progress, and <see cref="EffectiveAttribution"/> is what reports and exports print: what the user typed in
/// <see cref="VerifyOptions.Attribution"/>, then every derived credit it does not already contain. Nothing here is saved with the job, so a job moved to
/// another place cannot carry the old place's credit.
/// </summary>
public static class VerifyCredit
{
	private static readonly ConditionalWeakTable<VerifyOptions, List<string>> Table = new ConditionalWeakTable<VerifyOptions, List<string>>();

	/// <summary>The credits worked out for this run (a list that can be cleared and refilled).</summary>
	public static List<string> DerivedCredits(this VerifyOptions v)
	{
		return Table.GetOrCreateValue(v);
	}

	/// <summary>The text printed in reports and exports.</summary>
	public static string EffectiveAttribution(this VerifyOptions v)
	{
		return Credit.Merge(v.Attribution, v.DerivedCredits());
	}
}
