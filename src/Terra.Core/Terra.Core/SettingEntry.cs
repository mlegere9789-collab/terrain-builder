using System;
using System.Collections.Generic;

namespace Terra.Core;

public sealed class SettingEntry
{
	public JobOption Option { get; }

	public string Path => Option.Path;

	public string Group => Option.Group;

	public WizardStep Step { get; }

	public ModelSection Section { get; }

	public SettingTier Tier { get; }

	public bool IsFallback { get; }

	public string LabelEn { get; }

	public string TipEn { get; }

	public string LabelFr { get; }

	public string TipFr { get; }

	public IReadOnlyList<string> KeywordsEn { get; }

	public IReadOnlyList<string> KeywordsFr { get; }

	public string StepKey
	{
		get
		{
			if (Step != WizardStep.Model)
			{
				return Step.ToString();
			}
			return "Model." + Section;
		}
	}

	public Type Type => Option.Type;

	public string TypeName => Option.TypeName;

	public string[]? Choices => Option.Choices;

	public string Default { get; }

	public OptionRange? Range { get; }

	public string RangeText { get; }

	public string Label(bool french)
	{
		if (!french)
		{
			return LabelEn;
		}
		return LabelFr;
	}

	public string Tip(bool french)
	{
		if (!french)
		{
			return TipEn;
		}
		return TipFr;
	}

	public IReadOnlyList<string> Keywords(bool french)
	{
		if (!french)
		{
			return KeywordsEn;
		}
		return KeywordsFr;
	}

	public string Label()
	{
		return Label(Localization.French);
	}

	public string Tip()
	{
		return Tip(Localization.French);
	}

	internal SettingEntry(JobOption o, WizardStep step, ModelSection section, SettingTier tier, bool fallback, string labelEn, string tipEn, string labelFr, string tipFr, IReadOnlyList<string> kwEn, IReadOnlyList<string> kwFr)
	{
		Option = o;
		Step = step;
		Section = section;
		Tier = tier;
		IsFallback = fallback;
		LabelEn = labelEn;
		TipEn = tipEn;
		LabelFr = labelFr;
		TipFr = tipFr;
		KeywordsEn = kwEn;
		KeywordsFr = kwFr;
		Default = o.GetText(new Job());
		Range = OptionRanges.For(o.Path);
		RangeText = ((Range != null) ? Range.Describe() : ((o.Choices != null) ? string.Join(", ", o.Choices) : ""));
	}
}
