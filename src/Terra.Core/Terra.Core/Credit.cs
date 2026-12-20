using System;
using System.Collections.Generic;
using System.Text;

namespace Terra.Core;

/// <summary>
/// The credit line written into reports and exports. It comes from the data's own provenance (the provider's credit recorded in the job,
/// or recognised from the tiles themselves) and is never filled in with another country's provider.
/// </summary>
public static class Credit
{
	/// <summary>What a credit line says when nothing was recorded.</summary>
	public const string NotRecordedText = "not recorded - add the credit of your data provider in Verify > Attribution";

	/// <summary>Appended to a provider credit whose provider record was never fetched from the provider (its credit and licence were written from documentation).</summary>
	public const string NotVerifiedText = "(credit not verified)";

	/// <summary>The typed credit, then each further credit that it does not already contain, joined with "; ".</summary>
	public static string Merge(string typed, IEnumerable<string> derived)
	{
		List<string> parts = new List<string>();
		string t = (typed ?? "").Trim();
		if (t.Length > 0)
		{
			parts.Add(t.TrimEnd(';').TrimEnd());
		}
		if (derived != null)
		{
			foreach (string d in derived)
			{
				string x = (d ?? "").Trim();
				if (x.Length == 0)
				{
					continue;
				}
				bool have = false;
				foreach (string p in parts)
				{
					if (p.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0)
					{
						have = true;
						break;
					}
				}
				if (!have)
				{
					parts.Add(x);
				}
			}
		}
		return string.Join("; ", parts);
	}

	/// <summary>Licence that goes with the IGN France credit text, kept for jobs and sidecars that name IGN as their origin.</summary>
	private const string IgnLicence = "Licence Ouverte / Etalab 2.0";

	/// <summary>The credit text of IGN LiDAR HD tiles, recognised from their names or sidecars (never a default).</summary>
	public const string IgnLidarHdCredit = "IGN - Programme LiDAR HD";

	/// <summary>The licence that belongs to a credit text when the plug-in knows it (IGN credits only); "" otherwise: other providers write their licence into the credit itself.</summary>
	public static string LicenceOf(string attribution)
	{
		string a = (attribution ?? "").Trim();
		if (a.Length == 0 || a.IndexOf("Licen", StringComparison.OrdinalIgnoreCase) >= 0 || a.IndexOf("licens", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			return "";
		}
		return a.StartsWith("IGN ", StringComparison.Ordinal) || a.StartsWith("IGN-", StringComparison.Ordinal) ? IgnLicence : "";
	}

	/// <summary>"credit (licence)" or just the credit.</summary>
	public static string WithLicence(string attribution)
	{
		string a = (attribution ?? "").Trim();
		if (a.Length == 0)
		{
			return NotRecordedText;
		}
		string l = LicenceOf(a);
		return l.Length == 0 ? a : a + " (" + l + ")";
	}

	public static string Line(string attribution)
	{
		return "Source credit: " + WithLicence(attribution);
	}

	public static string Ascii(string attribution)
	{
		StringBuilder stringBuilder = new StringBuilder();
		string text = Line(attribution);
		foreach (char c in text)
		{
			stringBuilder.Append((c >= ' ' && c < '\u007f') ? c : ' ');
		}
		return stringBuilder.ToString();
	}

	public static string DxfComment(string dxf, string attribution)
	{
		return "999\n" + Ascii(attribution) + "\n" + dxf;
	}

	public static string CsvComment(string csv, string attribution)
	{
		return "# " + Line(attribution) + "\n" + csv;
	}

	public static string SvgDesc(string svg, string attribution)
	{
		int num = svg.IndexOf("<svg", StringComparison.Ordinal);
		if (num < 0)
		{
			return svg;
		}
		int num2 = svg.IndexOf('>', num);
		if (num2 < 0)
		{
			return svg;
		}
		string text = Line(attribution).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
		return svg.Substring(0, num2 + 1) + "<desc>" + text + "</desc>" + svg.Substring(num2 + 1);
	}
}
