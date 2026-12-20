using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Terra.Core;

namespace Terra.Pipeline;

/// <summary>
/// The sentence of a <see cref="BuildEstimate"/> in English or French (QC-4 M-3). <see cref="BuildEstimate.ToString"/> stays the English line of the command-line tool; the wizard and the commands of Rhino use
/// <see cref="BuildEstimate.Describe"/>, whose words come from the string table. The "basis" the estimators write is English prose assembled from a handful of fixed templates; each template has its translation here.
/// </summary>
public static class EstimateText
{
	private static readonly RegexOptions Opt = RegexOptions.CultureInvariant;

	/// <summary>(pattern of one part of the basis, string-table key, names of the groups that are numbers, in the order of the {n} holes of the translation).</summary>
	private static readonly (Regex Pattern, string Key)[] Parts =
	{
		(new Regex(@"^area size only \(adaptive reduction factor assumed\)$", Opt), "est.basis.areaonly"),
		(new Regex(@"^exact count from the data$", Opt), "est.basis.exactdata"),
		(new Regex(@"^complete cells assumed, sampled$", Opt), "est.basis.cellsassumed"),
		(new Regex(@"^pilot = the real TIN \(area fits the pilot size\)$", Opt), "est.basis.pilotfits"),
		(new Regex(@"^pilot = the real TIN \(second pilot stride is 1\)$", Opt), "est.basis.pilotstride1"),
		(new Regex(@"^timing pilot not possible$", Opt), "est.basis.nopilot"),
		(new Regex(@"^exact grid: two per complete cell$", Opt), "est.basis.exactgrid"),
		(new Regex(@"^pilot TIN at strides (?<a>[\d.,]+) and (?<b>[\d.,]+), extrapolated \(exponent (?<c>[\d.,\-]+)\)$", Opt), "est.basis.pilotextra"),
		(new Regex(@"^time scaled x(?<a>[\d.,]+) from a measured pilot of (?<b>[\d.,]+) nodes \((?<c>[\d.,]+) s, model (?<d>[\d.,]+) s\) and x(?<e>[\d.,]+) for the larger area$", Opt), "est.basis.timescaled"),
		(new Regex(@"^includes the second geometry build of the AC-8 reproducibility check \(areas up to (?<a>[\d.,]+) nodes, Verify\.RebuildCheck\)$", Opt), "est.basis.rebuild"),
		(new Regex(@"^sampled curvature of (?<a>[\d.,]+) cells, model corrected x(?<b>[\d.,]+) and time scaled x(?<c>[\d.,]+) by real TINs on (?<d>[\d.,]+) sampled blocks \((?<e>[\d.,]+) nodes\), e=(?<f>[\d.eE+\-]+) m$", Opt), "est.basis.curvreal"),
		(new Regex(@"^sampled curvature of (?<a>[\d.,]+) cells, e=(?<f>[\d.eE+\-]+) m$", Opt), "est.basis.curv")
	};

	/// <summary>The basis in the language asked for. A part that matches no template is kept in English (<paramref name="complete"/> is then false), so nothing is ever lost.</summary>
	public static string Basis(string basis, bool french, out bool complete)
	{
		complete = true;
		if (!french || string.IsNullOrEmpty(basis))
		{
			return basis ?? "";
		}
		string[] parts = basis.Split(new[] { "; " }, StringSplitOptions.None);
		for (int i = 0; i < parts.Length; i++)
		{
			string translated = null;
			foreach ((Regex pattern, string key) in Parts)
			{
				Match m = pattern.Match(parts[i]);
				if (!m.Success)
				{
					continue;
				}
				string[] holes = new string[m.Groups.Count - 1];
				for (int g = 1; g < m.Groups.Count; g++)
				{
					holes[g - 1] = m.Groups[g].Value;
				}
				translated = string.Format(CultureInfo.InvariantCulture, Localization.Table("fr")[key], holes);
				break;
			}
			if (translated == null)
			{
				complete = false;
				translated = parts[i];
			}
			parts[i] = translated;
		}
		return string.Join("; ", parts);
	}

	internal static NumberFormatInfo Numbers(bool french)
	{
		if (!french)
		{
			return CultureInfo.InvariantCulture.NumberFormat;
		}
		// French reading of numbers without depending on the machine's culture: no-break space between thousands, comma for decimals
		return new NumberFormatInfo { NumberGroupSeparator = "\u00A0", NumberDecimalSeparator = ",", NumberGroupSizes = new[] { 3 } };
	}

	/// <summary>The one-line description of the estimate in the language asked for.</summary>
	public static string Describe(BuildEstimate e, bool french)
	{
		NumberFormatInfo nf = Numbers(french);
		string lang = french ? "fr" : "en";
		var table = Localization.Table(lang);
		string about = e.Exact ? "" : table["est.about"];
		string basis = Basis(e.Basis, french, out _);
		return string.Format(CultureInfo.InvariantCulture, table["est.line"], e.Nodes.ToString("N0", nf), about, e.TotalFaces.ToString("N0", nf), e.Vertices.ToString("N0", nf), e.MemoryMB.ToString("F0", nf), e.Seconds.ToString("F1", nf), basis);
	}
}
