using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Rhino;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;

namespace Terra.Plugin;

internal static class JobOptionPrompt
{
	internal static string SafeName(string text, ISet<string> used)
	{
		string text2 = new string(text.Where(char.IsLetterOrDigit).ToArray());
		if (text2.Length == 0 || char.IsDigit(text2[0]))
		{
			text2 = "G" + text2;
		}
		string text3 = text2;
		int num = 2;
		while (!used.Add(text3))
		{
			text3 = text2 + num++;
		}
		return text3;
	}

	public static bool EditAll(Job job, string prompt = "Settings group (Enter when done)")
	{
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Expected O, but got Unknown
		//IL_0091: Unknown result type (might be due to invalid IL or missing references)
		//IL_0096: Unknown result type (might be due to invalid IL or missing references)
		//IL_0097: Unknown result type (might be due to invalid IL or missing references)
		//IL_0099: Invalid comparison between Unknown and I4
		//IL_009d: Unknown result type (might be due to invalid IL or missing references)
		//IL_009f: Invalid comparison between Unknown and I4
		List<string> list = JobOptions.Groups.ToList();
		int num;
		do
		{
			GetOption go = new GetOption();
			((GetBaseClass)go).SetCommandPrompt(prompt);
			((GetBaseClass)go).AcceptNothing(true);
			HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			List<int> list2 = list.Select((string g) => ((GetBaseClass)go).AddOption(SafeName(g, used))).ToList();
			if (list2.Any((int i) => i <= 0))
			{
				return EditAllNumbered(job, list);
			}
			GetResult val = go.Get();
			if ((int)val == 2)
			{
				return true;
			}
			if ((int)val != 3)
			{
				return false;
			}
			num = list2.IndexOf(((GetBaseClass)go).Option().Index);
		}
		while (num < 0 || EditGroup(job, list[num]));
		return false;
	}

	private static bool EditAllNumbered(Job job, List<string> groups)
	{
		//IL_004a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0050: Expected O, but got Unknown
		//IL_0078: Unknown result type (might be due to invalid IL or missing references)
		//IL_007d: Unknown result type (might be due to invalid IL or missing references)
		//IL_007e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0080: Invalid comparison between Unknown and I4
		//IL_0084: Unknown result type (might be due to invalid IL or missing references)
		//IL_0086: Invalid comparison between Unknown and I4
		for (int i = 0; i < groups.Count; i++)
		{
			RhinoApp.WriteLine($"{i + 1}: {groups[i]}");
		}
		GetInteger val;
		do
		{
			val = new GetInteger();
			((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.JobOptionPrompt.1"));
			((GetBaseClass)val).AcceptNothing(true);
			val.SetLowerLimit(1, false);
			val.SetUpperLimit(groups.Count, false);
			GetResult val2 = val.Get();
			if ((int)val2 == 2)
			{
				return true;
			}
			if ((int)val2 != 4)
			{
				return false;
			}
		}
		while (EditGroup(job, groups[val.Number() - 1]));
		return false;
	}

	public static bool EditGroup(Job job, string group)
	{
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Expected O, but got Unknown
		//IL_0268: Unknown result type (might be due to invalid IL or missing references)
		//IL_026d: Unknown result type (might be due to invalid IL or missing references)
		//IL_026f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0272: Invalid comparison between Unknown and I4
		//IL_00e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ea: Expected O, but got Unknown
		//IL_01f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f8: Expected O, but got Unknown
		//IL_01a0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a7: Expected O, but got Unknown
		//IL_038f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0392: Invalid comparison between Unknown and I4
		//IL_0396: Unknown result type (might be due to invalid IL or missing references)
		//IL_0399: Invalid comparison between Unknown and I4
		//IL_03e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ee: Expected O, but got Unknown
		//IL_0453: Unknown result type (might be due to invalid IL or missing references)
		//IL_0458: Unknown result type (might be due to invalid IL or missing references)
		//IL_045a: Unknown result type (might be due to invalid IL or missing references)
		//IL_045e: Invalid comparison between Unknown and I4
		//IL_0474: Unknown result type (might be due to invalid IL or missing references)
		//IL_0477: Invalid comparison between Unknown and I4
		string group2 = group;
		List<JobOption> list = JobOptions.All.Where((JobOption o) => o.Group == group2).ToList();
		while (true)
		{
			GetOption val = new GetOption();
			((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.F("cmd.JobOptionPrompt.2", group2));
			((GetBaseClass)val).AcceptNothing(true);
			HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			Dictionary<int, (JobOption, OptionToggle)> dictionary = new Dictionary<int, (JobOption, OptionToggle)>();
			Dictionary<int, JobOption> dictionary2 = new Dictionary<int, JobOption>();
			Dictionary<int, (JobOption, OptionDouble)> dictionary3 = new Dictionary<int, (JobOption, OptionDouble)>();
			Dictionary<int, (JobOption, OptionInteger)> dictionary4 = new Dictionary<int, (JobOption, OptionInteger)>();
			Dictionary<int, JobOption> dictionary5 = new Dictionary<int, JobOption>();
			foreach (JobOption item4 in list)
			{
				Type type = Nullable.GetUnderlyingType(item4.Type) ?? item4.Type;
				object obj = item4.Get(job);
				if (type == typeof(bool))
				{
					OptionToggle item = new OptionToggle(obj is bool && (bool)obj, Terra.Core.Localization.T("opt.no"), Terra.Core.Localization.T("opt.yes"));
					int key = ((GetBaseClass)val).AddOptionToggle(SafeName(item4.Name, used), ref item);
					dictionary[key] = (item4, item);
				}
				else if (type.IsEnum)
				{
					int key2 = ((GetBaseClass)val).AddOptionList(SafeName(item4.Name, used), (IEnumerable<string>)item4.Choices, Math.Max(0, Array.IndexOf<string>(item4.Choices, obj?.ToString())));
					dictionary2[key2] = item4;
				}
				else if (type == typeof(double) && Nullable.GetUnderlyingType(item4.Type) == null)
				{
					OptionDouble item2 = new OptionDouble(Convert.ToDouble(obj, CultureInfo.InvariantCulture));
					int key3 = ((GetBaseClass)val).AddOptionDouble(SafeName(item4.Name, used), ref item2);
					dictionary3[key3] = (item4, item2);
				}
				else if (type == typeof(int))
				{
					OptionInteger item3 = new OptionInteger(Convert.ToInt32(obj, CultureInfo.InvariantCulture));
					int key4 = ((GetBaseClass)val).AddOptionInteger(SafeName(item4.Name, used), ref item3);
					dictionary4[key4] = (item4, item3);
				}
				else
				{
					int key5 = ((GetBaseClass)val).AddOption(SafeName(item4.Name, used), item4.GetText(job));
					dictionary5[key5] = item4;
				}
			}
			GetResult val2 = val.Get();
			if ((int)val2 == 1)
			{
				return false;
			}
			foreach (var (o2, val3) in dictionary.Values)
			{
				Apply(job, o2, val3.CurrentValue ? "true" : "false");
			}
			foreach (var (o3, val4) in dictionary3.Values)
			{
				Apply(job, o3, val4.CurrentValue.ToString("R", CultureInfo.InvariantCulture));
			}
			foreach (var (o4, val5) in dictionary4.Values)
			{
				Apply(job, o4, val5.CurrentValue.ToString(CultureInfo.InvariantCulture));
			}
			if ((int)val2 == 2)
			{
				return true;
			}
			if ((int)val2 != 3)
			{
				return false;
			}
			int index = ((GetBaseClass)val).Option().Index;
			JobOption value2;
			if (dictionary2.TryGetValue(index, out var value))
			{
				Apply(job, value, value.Choices[((GetBaseClass)val).Option().CurrentListOptionIndex]);
			}
			else if (dictionary5.TryGetValue(index, out value2))
			{
				GetString val6 = new GetString();
				((GetBaseClass)val6).SetCommandPrompt(Terra.Core.Localization.F("cmd.JobOptionPrompt.3", value2.Path, value2.TypeName, value2.GetText(job)));
				((GetBaseClass)val6).AcceptNothing(true);
				GetResult literalString = val6.GetLiteralString();
				if ((int)literalString == 13)
				{
					Apply(job, value2, ((GetBaseClass)val6).StringResult());
				}
				else if ((int)literalString == 1)
				{
					break;
				}
			}
		}
		return false;
	}

	private static void Apply(Job job, JobOption o, string text)
	{
		if (!(o.GetText(job) == text) && !JobOptions.TrySet(job, o.Path, text, out string error))
		{
			RhinoApp.WriteLine(error);
		}
	}
}
