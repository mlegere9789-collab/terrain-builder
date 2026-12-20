using System;
using System.Globalization;

namespace Terra.Core;

/// <summary>
/// The number format of the French text of the product: decimal comma, a no-break space between the thousands, the same signs and symbols as the invariant format otherwise. The French half of every
/// sentence that holds a number is formatted with it (<see cref="Invariant(FormattableString)"/> takes the place of <c>FormattableString.Invariant</c> there), so one French line never mixes
/// "2,025" (an English thousands comma that a French reader reads as 2.025) with "0,60" (a decimal comma). Machine files (JSON, hashes, CSV, DXF) never use it.
/// </summary>
public static class FrFormat
{
	/// <summary>The thousands separator: a no-break space (U+00A0), as the French typography and the rest of the product (DataSummary) write it.</summary>
	public const string Thousands = "\u00a0";

	public static readonly CultureInfo Culture = Make();

	private static CultureInfo Make()
	{
		CultureInfo c = (CultureInfo)CultureInfo.InvariantCulture.Clone();
		NumberFormatInfo n = c.NumberFormat;
		n.NumberDecimalSeparator = ",";
		n.NumberGroupSeparator = Thousands;
		n.CurrencyDecimalSeparator = ",";
		n.CurrencyGroupSeparator = Thousands;
		n.PercentDecimalSeparator = ",";
		n.PercentGroupSeparator = Thousands;
		return c;
	}

	/// <summary>The text of an interpolated string with the French number format.</summary>
	public static string Invariant(FormattableString text)
	{
		return text.ToString(Culture);
	}

	/// <summary>The number format of the language of the run: French when the run is French, invariant otherwise. The small number helpers of the sentences that exist in both languages (the audit, the printer check ...) use it, so the French half is French.</summary>
	public static CultureInfo RunCulture => Localization.French ? Culture : CultureInfo.InvariantCulture;

	/// <summary>The text of an interpolated string in the format of the language of the run: French numbers when the run is French, invariant numbers otherwise (for a line that has no separate French sentence, such as a time).</summary>
	public static string ForRun(FormattableString text)
	{
		return Localization.French ? text.ToString(Culture) : text.ToString(CultureInfo.InvariantCulture);
	}

	/// <summary>A number with the French format (<paramref name="format"/> as in double.ToString).</summary>
	public static string Number(double value, string format)
	{
		return value.ToString(format, Culture);
	}

	/// <summary>A whole number with the thousands separated by a no-break space.</summary>
	public static string Count(long value)
	{
		return value.ToString("N0", Culture);
	}

	/// <summary>
	/// A number written the invariant way ("2,025", "0.60", "-1,234.5") in the French way ("2 025", "0,60", "-1 234,5"). Only a text that is a number and nothing else is changed: any other text is returned as it is.
	/// The input is always text this product wrote with the invariant format (never text a person typed), so the comma is unambiguously a thousands separator.
	/// </summary>
	public static string FromInvariantNumber(string text)
	{
		if (string.IsNullOrEmpty(text) || !System.Text.RegularExpressions.Regex.IsMatch(text, "^-?(\\d{1,3}(,\\d{3})+|\\d+)(\\.\\d+)?$", System.Text.RegularExpressions.RegexOptions.CultureInvariant))
		{
			return text;
		}
		return text.Replace(",", Thousands).Replace('.', ',');
	}
}
