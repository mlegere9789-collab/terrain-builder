using System;
using Terra.Core;

namespace Terra.Verify;

/// <summary>What a report may say about the accuracy of the source. A provider's published figures are quoted only for that provider's own data.</summary>
public static class SourceAccuracy
{
	public const string IgnStatement = "IGN specifies absolute accuracy limits of 50 cm horizontal and 10 cm vertical (RMSE) for the point cloud; the 0.5 m terrain model is already an interpolation of selected ground points. Between source nodes nothing is measured.";

	public const string NeutralStatement = "The accuracy of the source data is stated by its provider; the report does not claim better. Between source nodes nothing is measured.";

	/// <summary>True when the credit names IGN (France) as the origin of the data.</summary>
	public static bool IsIgn(string attribution)
	{
		string a = (attribution ?? "").TrimStart();
		return a.StartsWith("IGN ", StringComparison.Ordinal) || a.StartsWith("IGN-", StringComparison.Ordinal);
	}

	public static string Statement(string attribution)
	{
		return IsIgn(attribution) ? IgnStatement : NeutralStatement;
	}
}
