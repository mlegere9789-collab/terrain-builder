using System;
using System.Collections.Generic;
using System.IO;
using Terra.Core;

namespace Terra.Cli;

public static class PresetCli
{
	private static string Opt(string[] a, string n)
	{
		int num = Array.IndexOf(a, n);
		if (num < 0 || num + 1 >= a.Length)
		{
			return "";
		}
		return a[num + 1];
	}

	public static int Run(string[] a)
	{
		List<string> list = new List<string>();
		for (int i = 2; i < a.Length; i++)
		{
			if (a[i].StartsWith("--"))
			{
				i++;
			}
			else
			{
				list.Add(a[i]);
			}
		}
		switch ((a.Length > 1) ? a[1] : "")
		{
		case "export":
			if (list.Count >= 2)
			{
				SettingsPreset settingsPreset = SettingsPreset.FromJob(Terra.Pipeline.TerraApi.LoadJob(list[0]), (Opt(a, "--name").Length > 0) ? Opt(a, "--name") : Path.GetFileNameWithoutExtension(list[1]), Opt(a, "--description"), Opt(a, "--author"));
				settingsPreset.Save(list[1]);
				Console.WriteLine($"wrote {list[1]}: {settingsPreset.Values.Count} settings");
				return 0;
			}
			break;
		case "import":
			if (list.Count >= 2)
			{
				SettingsPreset.ImportResult importResult2 = SettingsPreset.Load(list[0]);
				Job job = Terra.Pipeline.TerraApi.LoadJob(list[1]);
				importResult2.Preset.ApplyTo(job);
				File.WriteAllText(list[1], job.ToJson());
				Console.WriteLine($"applied '{importResult2.Preset.Name}' ({importResult2.Preset.Values.Count} settings) to {list[1]}");
				if (importResult2.Warning != null)
				{
					Console.Error.WriteLine(importResult2.Warning.ToString());
				}
				return 0;
			}
			break;
		case "show":
		{
			if (list.Count < 1)
			{
				break;
			}
			SettingsPreset.ImportResult importResult = SettingsPreset.Load(list[0]);
			Console.WriteLine(importResult.Preset.Name + ": " + importResult.Preset.Description);
			foreach (KeyValuePair<string, string> value in importResult.Preset.Values)
			{
				Console.WriteLine("  " + value.Key + " = " + value.Value);
			}
			if (importResult.Warning != null)
			{
				Console.Error.WriteLine(importResult.Warning.ToString());
			}
			return 0;
		}
		}
		Console.Error.WriteLine(CliHelp.UsagePrefix + "terra preset export <job> <file.terrapreset> | import <file.terrapreset> <job> | show <file.terrapreset>");
		return 2;
	}
}
