using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Terra.Core;

public static class SettingsCatalog
{
	private sealed record Raw(string Path, WizardStep Step, ModelSection Section, SettingTier Tier, string LabelEn, string TipEn, string LabelFr, string TipFr, string[] KwEn, string[] KwFr);

	private static readonly Lazy<IReadOnlyList<Raw>> RawList = new Lazy<IReadOnlyList<Raw>>(LoadRaw);

	private static readonly Lazy<IReadOnlyList<SettingEntry>> Table = new Lazy<IReadOnlyList<SettingEntry>>(Build);

	public static IReadOnlyList<SettingEntry> All => Table.Value;

	internal static int RawCount => RawList.Value.Count;

	public static IReadOnlyList<string> Orphans => (from r in RawList.Value.Where(delegate(Raw r)
		{
			JobOption jobOption = JobOptions.Find(r.Path);
			return jobOption == null || !jobOption.Path.Equals(r.Path, StringComparison.Ordinal);
		})
		select r.Path).ToList();

	public static IReadOnlyList<string> Missing => (from e in All
		where e.IsFallback
		select e.Path).ToList();

	public static IEnumerable<SettingEntry> Common => All.Where((SettingEntry e) => e.Tier == SettingTier.Common);

	public static SettingEntry? Find(string path)
	{
		foreach (SettingEntry item in All)
		{
			if (item.Path.Equals(path.Trim(), StringComparison.OrdinalIgnoreCase))
			{
				return item;
			}
		}
		return null;
	}

	public static IEnumerable<SettingEntry> ForStep(WizardStep step)
	{
		return All.Where((SettingEntry e) => e.Step == step);
	}

	public static IEnumerable<SettingEntry> ForSection(ModelSection section)
	{
		return All.Where((SettingEntry e) => e.Section == section);
	}

	private static IReadOnlyList<Raw> LoadRaw()
	{
		using (Stream utf8Json = typeof(SettingsCatalog).Assembly.GetManifestResourceStream("Terra.SettingsCatalog.json") ?? throw new InvalidOperationException("Missing resource SettingsCatalog.json"))
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(utf8Json);
			List<Raw> list = new List<Raw>();
			foreach (JsonElement item in jsonDocument.RootElement.GetProperty("settings").EnumerateArray())
			{
				ParseStep(item.GetProperty("step").GetString(), out var step, out var section);
				JsonElement property = item.GetProperty("en");
				JsonElement property2 = item.GetProperty("fr");
				list.Add(new Raw(item.GetProperty("path").GetString(), step, section, (!(item.GetProperty("tier").GetString() == "common")) ? SettingTier.More : SettingTier.Common, property.GetProperty("label").GetString(), property.GetProperty("tip").GetString(), property2.GetProperty("label").GetString(), property2.GetProperty("tip").GetString(), Kw(property), Kw(property2)));
			}
			return list;
		}
		static string[] Kw(JsonElement x)
		{
			return (from k in x.GetProperty("keywords").EnumerateArray()
				select k.GetString()).ToArray();
		}
	}

	private static void ParseStep(string key, out WizardStep step, out ModelSection section)
	{
		section = ModelSection.None;
		if (key.StartsWith("Model.", StringComparison.Ordinal))
		{
			step = WizardStep.Model;
			section = (ModelSection)Enum.Parse(typeof(ModelSection), key.Substring(6));
		}
		else
		{
			step = (WizardStep)Enum.Parse(typeof(WizardStep), key);
		}
	}

	private static IReadOnlyList<SettingEntry> Build()
	{
		Dictionary<string, Raw> dictionary = new Dictionary<string, Raw>(StringComparer.Ordinal);
		foreach (Raw item in RawList.Value)
		{
			dictionary[item.Path] = item;
		}
		List<SettingEntry> list = new List<SettingEntry>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
		foreach (Raw item2 in RawList.Value)
		{
			JobOption jobOption = JobOptions.Find(item2.Path);
			if (jobOption != null && jobOption.Path.Equals(item2.Path, StringComparison.Ordinal) && hashSet.Add(jobOption.Path))
			{
				list.Add(new SettingEntry(jobOption, item2.Step, item2.Section, item2.Tier, fallback: false, item2.LabelEn, item2.TipEn, item2.LabelFr, item2.TipFr, item2.KwEn, item2.KwFr));
			}
		}
		foreach (JobOption item3 in JobOptions.All)
		{
			if (!hashSet.Contains(item3.Path))
			{
				string text = OptionNames.Humanize(item3.Name);
				list.Add(new SettingEntry(item3, WizardStep.Model, ModelSection.Surface, SettingTier.More, fallback: true, text, item3.Path + " (" + item3.TypeName + ")", text, item3.Path + " (" + item3.TypeName + ")", Array.Empty<string>(), Array.Empty<string>()));
			}
		}
		return list;
	}
}
