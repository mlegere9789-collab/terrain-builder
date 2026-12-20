using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Terra.Pipeline;

namespace Terra.Cli;

public static class FuzzCli
{
	private static string? Opt(string[] a, string name)
	{
		int num = Array.IndexOf(a, name);
		if (num < 0 || num + 1 >= a.Length)
		{
			return null;
		}
		return a[num + 1];
	}

	public static int Run(string[] a)
	{
		string text = ((a.Length > 1) ? a[1] : "all");
		if (text == "list")
		{
			foreach (FuzzTarget item in FuzzTargets.All)
			{
				Console.WriteLine($"{item.Name,-12} {item.Extension}");
			}
			return 0;
		}
		string path = Opt(a, "--seeds") ?? throw new ArgumentException("give --seeds <dir> (one sub-folder of valid files per reader)");
		int iterations = int.Parse(Opt(a, "--iterations") ?? "2000", System.Globalization.CultureInfo.InvariantCulture);
		ulong seed = ulong.Parse(Opt(a, "--seed") ?? "20260101", System.Globalization.CultureInfo.InvariantCulture);
		string saveFailuresTo = Opt(a, "--save");
		TimeSpan value = TimeSpan.FromSeconds(double.Parse(Opt(a, "--timeout-seconds") ?? "20", System.Globalization.NumberStyles.Float | System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.InvariantCulture));
		IReadOnlyList<FuzzTarget> readOnlyList2;
		if (!(text == "all"))
		{
			IReadOnlyList<FuzzTarget> readOnlyList = new FuzzTarget[1] { FuzzTargets.Get(text) };
			readOnlyList2 = readOnlyList;
		}
		else
		{
			readOnlyList2 = FuzzTargets.All;
		}
		IReadOnlyList<FuzzTarget> readOnlyList3 = readOnlyList2;
		int num = 0;
		long num2 = 0L;
		foreach (FuzzTarget item2 in readOnlyList3)
		{
			string text2 = Path.Combine(path, item2.Name);
			List<(string, byte[])> list = (List<(string, byte[])>)(Directory.Exists(text2) ? ((IList)(from f in Directory.GetFiles(text2).OrderBy<string, string>((string f) => f, StringComparer.Ordinal)
				select (Path.GetFileName(f), File.ReadAllBytes(f))).ToList()) : ((IList)new List<(string, byte[])>()));
			if (list.Count == 0)
			{
				Console.WriteLine(item2.Name + ": no seed files in " + text2);
				num++;
				continue;
			}
			FuzzReport fuzzReport = Fuzzer.Run(item2.Name, list, item2.Extension, item2.Read, iterations, seed, value, 100663296L, 4096L, saveFailuresTo);
			Console.WriteLine(fuzzReport);
			foreach (FuzzFailure item3 in fuzzReport.Failures.Take(30))
			{
				Console.WriteLine($"  [{item3.Kind}] iteration {item3.Iteration}: {item3.Detail} {item3.SavedAs}");
			}
			num += fuzzReport.Failures.Count;
			num2 += fuzzReport.Iterations;
		}
		Console.WriteLine(JsonSerializer.Serialize(new
		{
			readers = readOnlyList3.Count,
			iterations = num2,
			failures = num
		}));
		if (num != 0)
		{
			return 3;
		}
		return 0;
	}
}
