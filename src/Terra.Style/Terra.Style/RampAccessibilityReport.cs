using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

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
		StringBuilder stringBuilder = new StringBuilder();
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(83, 4, stringBuilder2);
		handler.AppendLiteral("Ramp '");
		handler.AppendFormatted(RampName);
		handler.AppendLiteral("', ");
		handler.AppendFormatted(Classes);
		handler.AppendLiteral(" classes; minimum CIEDE2000 between adjacent classes (pass >= ");
		handler.AppendFormatted(PassDeltaE.ToString("0.#", invariantCulture));
		handler.AppendLiteral(", warn >= ");
		handler.AppendFormatted(WarnDeltaE.ToString("0.#", invariantCulture));
		handler.AppendLiteral("):");
		stringBuilder3.AppendLine(ref handler);
		foreach (RampConditionResult result in Results)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(41, 7, stringBuilder2);
			handler.AppendLiteral("  ");
			handler.AppendFormatted<string>(result.Condition, -14);
			handler.AppendLiteral(" min ");
			handler.AppendFormatted<string>(result.MinDeltaE.ToString("0.00", invariantCulture), 6);
			handler.AppendLiteral("  mean ");
			handler.AppendFormatted<string>(result.MeanDeltaE.ToString("0.00", invariantCulture), 6);
			handler.AppendLiteral("  worst pair at ");
			handler.AppendFormatted(result.WorstFromZ.ToString("0.###", invariantCulture));
			handler.AppendLiteral(" and ");
			handler.AppendFormatted(result.WorstToZ.ToString("0.###", invariantCulture));
			handler.AppendLiteral(" m  ");
			handler.AppendFormatted(result.LightnessMonotone ? "lightness monotone" : "lightness NOT monotone");
			handler.AppendLiteral("  ");
			handler.AppendFormatted(result.Verdict);
			stringBuilder4.AppendLine(ref handler);
		}
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(27, 2, stringBuilder2);
		handler.AppendLiteral("Score (worst condition): ");
		handler.AppendFormatted(Score.ToString("0.00", invariantCulture));
		handler.AppendLiteral("  ");
		handler.AppendFormatted(Passed ? "PASS" : "FAIL");
		stringBuilder5.AppendLine(ref handler);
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
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(100, 2, stringBuilder);
		handler.AppendLiteral("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"");
		handler.AppendFormatted(widthPx + label + 12);
		handler.AppendLiteral("\" height=\"");
		handler.AppendFormatted(value);
		handler.AppendLiteral("\" font-family=\"sans-serif\" font-size=\"12\">\n");
		stringBuilder.Append(ref handler);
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
			StringBuilder.AppendInterpolatedStringHandler handler2 = new StringBuilder.AppendInterpolatedStringHandler(25, 2, stringBuilder2);
			handler2.AppendLiteral("<text x=\"4\" y=\"");
			handler2.AppendFormatted(num + rowPx / 2 + 4);
			handler2.AppendLiteral("\">");
			handler2.AppendFormatted(name);
			handler2.AppendLiteral("</text>\n");
			stringBuilder3.Append(ref handler2);
			double num2 = (double)widthPx / (double)cols.Length;
			for (int j = 0; j < cols.Length; j++)
			{
				stringBuilder2 = sb;
				StringBuilder stringBuilder4 = stringBuilder2;
				handler2 = new StringBuilder.AppendInterpolatedStringHandler(45, 5, stringBuilder2);
				handler2.AppendLiteral("<rect x=\"");
				handler2.AppendFormatted(((double)label + (double)j * num2).ToString("0.##", inv));
				handler2.AppendLiteral("\" y=\"");
				handler2.AppendFormatted(num);
				handler2.AppendLiteral("\" width=\"");
				handler2.AppendFormatted((num2 + 0.5).ToString("0.##", inv));
				handler2.AppendLiteral("\" height=\"");
				handler2.AppendFormatted(rowPx);
				handler2.AppendLiteral("\" fill=\"");
				handler2.AppendFormatted(cols[j].Hex);
				handler2.AppendLiteral("\"/>\n");
				stringBuilder4.Append(ref handler2);
			}
			if (verdict.Length > 0)
			{
				stringBuilder2 = sb;
				StringBuilder stringBuilder5 = stringBuilder2;
				handler2 = new StringBuilder.AppendInterpolatedStringHandler(38, 3, stringBuilder2);
				handler2.AppendLiteral("<text x=\"");
				handler2.AppendFormatted(label + widthPx + 4);
				handler2.AppendLiteral("\" y=\"");
				handler2.AppendFormatted(num + rowPx / 2 + 4);
				handler2.AppendLiteral("\" font-size=\"9\">");
				handler2.AppendFormatted(verdict);
				handler2.AppendLiteral("</text>\n");
				stringBuilder5.Append(ref handler2);
			}
		}
	}
}
