using System;
using System.Text;

namespace Terra.Core;

/// <summary>
/// Rhino command-line option names. RhinoCommon says an option name "Must only consist of letters and numbers (no characters like periods,
/// spaces, or dashes)" and that the Add* call returns 0 when the option cannot be added. A name that breaks the rule silently does not exist
/// in the menu. Every option name (the English one and the localised one) goes through <see cref="Compact"/>, so a descriptive label from the
/// string catalog can be used as the label and still be a valid option name: "Distance between points" becomes "DistanceBetweenPoints".
/// </summary>
public static class OptionNames
{
	public static string Humanize(string id)
	{
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < id.Length; i++)
		{
			char c = id[i];
			bool flag = i > 0 && char.IsUpper(c) && (char.IsLower(id[i - 1]) || char.IsDigit(id[i - 1]) || (char.IsUpper(id[i - 1]) && i + 1 < id.Length && char.IsLower(id[i + 1])));
			if (flag)
			{
				stringBuilder.Append(' ');
			}
			stringBuilder.Append((i > 0 && flag && i + 1 < id.Length && char.IsLower(id[i + 1])) ? char.ToLowerInvariant(c) : c);
		}
		return stringBuilder.ToString();
	}

	/// <summary>True when the text is not empty and consists only of letters and digits.</summary>
	public static bool IsValid(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return false;
		}
		foreach (char c in name)
		{
			if (!char.IsLetterOrDigit(c))
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// The label as an option name: letters and digits only. A name that is already valid is returned unchanged. Otherwise the words (runs of
	/// letters and digits) are joined, each starting with a capital, so the result stays readable. Accented letters are kept. Never empty:
	/// <paramref name="fallback"/> is used when the label holds no letter or digit, then "Option".
	/// </summary>
	public static string Compact(string label, string fallback = null)
	{
		if (IsValid(label))
		{
			return label;
		}
		string text = Words(label);
		if (text.Length > 0)
		{
			return text;
		}
		if (fallback != null && !ReferenceEquals(fallback, label))
		{
			string other = IsValid(fallback) ? fallback : Words(fallback);
			if (other.Length > 0)
			{
				return other;
			}
		}
		return "Option";
	}

	private static string Words(string label)
	{
		if (label == null)
		{
			return "";
		}
		StringBuilder sb = new StringBuilder(label.Length);
		bool startOfWord = true;
		foreach (char c in label)
		{
			if (char.IsLetterOrDigit(c))
			{
				sb.Append(startOfWord ? char.ToUpperInvariant(c) : c);
				startOfWord = false;
			}
			else
			{
				startOfWord = true;
			}
		}
		return sb.ToString();
	}
}
