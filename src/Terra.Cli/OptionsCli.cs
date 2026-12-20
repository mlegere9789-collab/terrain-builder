using System;
using System.IO;
using Terra.Core;

internal static class OptionsCli
{
	public static void Apply(Job job, string[] a)
	{
		for (int i = 0; i < a.Length - 1; i++)
		{
			if (a[i] == "--set")
			{
				if (!JobOptions.TryApply(job, new string[1] { a[i + 1] }, out string error))
				{
					throw new TerraException(new Msg("E198", Severity.Block, "A setting could not be applied.", error, "Run 'terra options' to list every setting and its allowed values."));
				}
				i++;
			}
			else if (a[i] == "--reverify")
			{
				job.Verify.ReverifyExports = a[i + 1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
				job.Verify.ReverifyAllBuiltIn = false;
				i++;
			}
		}
	}

	public static int List(string[] a)
	{
		Console.WriteLine(JobOptions.Describe((a.Length > 1 && File.Exists(a[1])) ? Terra.Pipeline.TerraApi.LoadJob(a[1]) : new Job()));
		return 0;
	}

	public static int Manual(string[] a)
	{
		string lang = "en";
		string text = "";
		for (int i = 1; i < a.Length - 1; i++)
		{
			if (a[i] == "--lang")
			{
				lang = a[i + 1];
			}
			else if (a[i] == "--out")
			{
				text = a[i + 1];
			}
		}
		string text2 = Terra.Core.Manual.BuildHtml(lang, typeof(Job).Assembly.GetName().Version?.ToString(3) ?? "1.0.0");
		if (text.Length == 0)
		{
			Console.Write(text2);
		}
		else
		{
			File.WriteAllText(text, text2);
			Console.WriteLine(text);
		}
		return 0;
	}
}
