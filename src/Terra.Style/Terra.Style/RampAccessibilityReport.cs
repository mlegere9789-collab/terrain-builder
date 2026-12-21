using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.Style;

public sealed class RampAccessibilityReport
{
	public string RampName { get; init; } = "";


	public int Classes { get; init; }

	public double[] Elevations { get; init; } = Array.Empty<double>();


	public Rgb[] Colors { get; init; } = Array.Empty<Rgb>();


	public IReadOnlyList<RampConditionResult> Results { get; init; } = Array.Empty<RampConditionResult>();


	public double PassDeltaE { get; init; }

	public double WarnDeltaE { get; init; }

	public double Score
	{
		get
		{
			if (Results.Count != 0)
			{
				return Results.Min((RampConditionResult r) => r.MinDeltaE);
			}
			return 0.0;
		}
	}

	public bool Passed => Results.All((RampConditionResult r) => r.Verdict != "FAIL");

	public string ToText()
	{
		// the language of the run (fix round Q): French numbers and words with --lang fr, the same text as before in English
		StringBuilder stringBuilder = new StringBuilder();
		CultureInfo culture = FrFormat.RunCulture;
		stringBuilder.AppendLine(Localization.F("cli.ramp.head", RampName, Classes, PassDeltaE.ToString("0.#", culture), WarnDeltaE.ToString("0.#", culture)));
		foreach (RampConditionResult result in Results)
		{
			stringBuilder.AppendLine("  " + result.Condition.ToString().PadRight(14) + " " + Localization.F("cli.ramp.row", result.MinDeltaE.ToString("0.00", culture).PadLeft(6), result.MeanDeltaE.ToString("0.00", culture).PadLeft(6), result.WorstFromZ.ToString("0.###", culture), result.WorstToZ.ToString("0.###", culture), Localization.T(result.LightnessMonotone ? "cli.ramp.monotone" : "cli.ramp.notmonotone"), result.Verdict));
		}
		stringBuilder.AppendLine(Localization.F("cli.ramp.score", Score.ToString("0.00", culture), Passed ? "PASS" : "FAIL"));
		return stringBuilder.ToString();
	}

	public string ToJson()
	{
		CultureInfo inv = CultureInfo.InvariantCulture;
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("{\"ramp\":\"").Append(RampName.Replace("\"", "'")).Append("\",\"classes\":")
			.Append(Classes)
			.Append(",\"passDeltaE\":")
			.Append(Num(PassDeltaE))
			.Append(",\"warnDeltaE\":")
			.Append(Num(WarnDeltaE))
			.Append(",\"score\":")
			.Append(Num(Score))
			.Append(",\"passed\":")
			.Append(Passed ? "true" : "false")
			.Append(",\"conditions\":[");
		for (int i = 0; i < Results.Count; i++)
		{
			RampConditionResult rampConditionResult = Results[i];
			if (i > 0)
			{
				stringBuilder.Append(',');
			}
			stringBuilder.Append("{\"condition\":\"").Append(rampConditionResult.Condition).Append("\",\"minDeltaE\":")
				.Append(Num(rampConditionResult.MinDeltaE))
				.Append(",\"meanDeltaE\":")
				.Append(Num(rampConditionResult.MeanDeltaE))
				.Append(",\"worstPair\":")
				.Append(rampConditionResult.WorstPair)
				.Append(",\"lightnessMonotone\":")
				.Append(rampConditionResult.LightnessMonotone ? "true" : "false")
				.Append(",\"verdict\":\"")
				.Append(rampConditionResult.Verdict)
				.Append("\",\"colors\":[")
				.Append(string.Join(",", rampConditionResult.Simulated.Select((Rgb c) => "\"" + c.Hex + "\"")))
				.Append("]}");
		}
		return stringBuilder.Append("]}").ToString();
		string Num(double d)
		{
			return d.ToString("R", inv);
		}
	}

	public string ToSvg(int widthPx = 480, int rowPx = 28)
	{
		CultureInfo inv = CultureInfo.InvariantCulture;
		int value = (Results.Count + 1) * (rowPx + 6) + 6;
		int label = 110;
		StringBuilder sb = new StringBuilder();
		StringBuilder stringBuilder = sb;
		stringBuilder.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{widthPx + label + 12}\" height=\"{value}\" font-family=\"sans-serif\" font-size=\"12\">\n");
		Row(0, "normal", Colors, "");
		for (int i = 0; i < Results.Count; i++)
		{
			Row(i + 1, Results[i].Condition, Results[i].Simulated, "");
		}
		return sb.Append("</svg>\n").ToString();
		void Row(int idx, string name, Rgb[] cols, string verdict)
		{
			int num = 6 + idx * (rowPx + 6);
			StringBuilder stringBuilder2 = sb;
			StringBuilder stringBuilder3 = stringBuilder2;
			stringBuilder3.Append($"<text x=\"4\" y=\"{num + rowPx / 2 + 4}\">{name}</text>\n");
			double num2 = (double)widthPx / (double)cols.Length;
			for (int j = 0; j < cols.Length; j++)
			{
				stringBuilder2 = sb;
				StringBuilder stringBuilder4 = stringBuilder2;
				stringBuilder4.Append($"<rect x=\"{((double)label + (double)j * num2).ToString("0.##", inv)}\" y=\"{num}\" width=\"{(num2 + 0.5).ToString("0.##", inv)}\" height=\"{rowPx}\" fill=\"{cols[j].Hex}\"/>\n");
			}
			if (verdict.Length > 0)
			{
				stringBuilder2 = sb;
				StringBuilder stringBuilder5 = stringBuilder2;
				stringBuilder5.Append($"<text x=\"{label + widthPx + 4}\" y=\"{num + rowPx / 2 + 4}\" font-size=\"9\">{verdict}</text>\n");
			}
		}
	}
}
