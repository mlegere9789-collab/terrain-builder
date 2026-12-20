using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Terra.Core;

namespace Terra.Pipeline;

public static class BatchRunner
{
	public const int AllOk = 0;

	public const int SomeFailed = 6;

	public const int NothingToRun = 7;

	public static readonly JsonSerializerOptions Js = new JsonSerializerOptions
	{
		WriteIndented = true,
		Converters = { (JsonConverter)new JsonStringEnumConverter() }
	};

	public static List<string> Expand(IEnumerable<string> inputs, bool recursive = false)
	{
		List<string> list = new List<string>();
		foreach (string input in inputs)
		{
			string text;
			if (!input.StartsWith('@'))
			{
				text = input;
			}
			else
			{
				string text2 = input;
				text = text2.Substring(1, text2.Length - 1);
			}
			string text3 = text;
			if (Directory.Exists(text3))
			{
				list.AddRange(Directory.GetFiles(text3, "*.terrajob", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).OrderBy<string, string>((string f) => f, StringComparer.Ordinal));
				continue;
			}
			if (File.Exists(text3) && text3.EndsWith(".terrajob", StringComparison.OrdinalIgnoreCase))
			{
				list.Add(text3);
				continue;
			}
			if (File.Exists(text3))
			{
				string path = Path.GetDirectoryName(Path.GetFullPath(text3)) ?? ".";
				string[] array = File.ReadAllLines(text3);
				for (int i = 0; i < array.Length; i++)
				{
					string text4 = array[i].Trim();
					if (text4.Length != 0 && !text4.StartsWith('#'))
					{
						list.AddRange(Expand(new string[1] { Path.IsPathRooted(text4) ? text4 : Path.Combine(path, text4) }, recursive));
					}
				}
				continue;
			}
			throw new TerraException(new Msg("E100", Severity.Block, "A batch input does not exist.", text3, "Give a folder, a .terrajob file or a list file."));
		}
		return list.Select(Path.GetFullPath).Distinct().ToList();
	}

	public static BatchSummary Run(IEnumerable<string> inputs, BatchOptions opt, Action<string>? progress = null)
	{
		BatchOptions opt2 = opt;
		Action<string> progress2 = progress;
		List<string> list = Expand(inputs, opt2.Recursive);
		Directory.CreateDirectory(opt2.OutDir);
		BatchJobEntry?[] entries = new BatchJobEntry[list.Count];
		int stopAt = int.MaxValue;
		object gate = new object();
		if (opt2.Jobs <= 1)
		{
			for (int j = 0; j < list.Count; j++)
			{
				One(j);
			}
		}
		else
		{
			Parallel.For(0, list.Count, new ParallelOptions
			{
				MaxDegreeOfParallelism = opt2.Jobs,
				CancellationToken = opt2.Token
			}, One);
		}
		List<BatchJobEntry> list2 = (from e in entries
			where e != null
			select (e)).ToList();
		int num = list2.Count((BatchJobEntry e) => e.ExitCode != 0);
		int exitCode = ((list.Count == 0) ? 7 : ((num > 0 || list2.Count < list.Count) ? 6 : 0));
		string text = opt2.SummaryPath ?? Path.Combine(opt2.OutDir, "batch-summary.json");
		BatchSummary batchSummary = new BatchSummary(list.Count, list2.Count - num, num + (list.Count - list2.Count), exitCode, list2, opt2.OutDir, text);
		File.WriteAllText(text, JsonSerializer.Serialize(batchSummary, Js));
		return batchSummary;
		void One(int i)
		{
			if (!opt2.Token.IsCancellationRequested && i < stopAt)
			{
				string text2 = list[i];
				string text3 = $"{i + 1:D3}_{Path.GetFileNameWithoutExtension(text2)}";
				string text4 = Path.Combine(opt2.OutDir, text3);
				Directory.CreateDirectory(text4);
				string text5 = Path.Combine(text4, "job.log");
				StringBuilder stringBuilder = new StringBuilder();
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder3 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(4, 1, stringBuilder2);
				handler.AppendLiteral("job ");
				handler.AppendFormatted(text2);
				stringBuilder3.AppendLine(ref handler);
				JobRunSummary jobRunSummary;
				try
				{
					jobRunSummary = JobRunner.Build(Job.FromJson(File.ReadAllText(text2)), text3, text4, opt2.Exports, null, new Progress
					{
						Token = opt2.Token
					}, "build", stringBuilder);
				}
				catch (Exception ex)
				{
					jobRunSummary = JobRunner.Failure(text3, "build", ex, 0.0, text4);
				}
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder4 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(30, 4, stringBuilder2);
				handler.AppendLiteral("status ");
				handler.AppendFormatted(jobRunSummary.Status);
				handler.AppendLiteral("; exit code ");
				handler.AppendFormatted(jobRunSummary.ExitCode);
				handler.AppendLiteral("; ");
				handler.AppendFormatted(jobRunSummary.Seconds, "F2");
				handler.AppendLiteral(" s; hash ");
				handler.AppendFormatted(jobRunSummary.Hash);
				stringBuilder4.AppendLine(ref handler);
				if (jobRunSummary.Error != null)
				{
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder5 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(8, 2, stringBuilder2);
					handler.AppendLiteral("error ");
					handler.AppendFormatted(jobRunSummary.ErrorCode);
					handler.AppendLiteral(": ");
					handler.AppendFormatted(jobRunSummary.Error);
					stringBuilder5.AppendLine(ref handler);
				}
				foreach (string message in jobRunSummary.Messages)
				{
					stringBuilder.AppendLine("message " + message);
				}
				File.WriteAllText(text5, stringBuilder.ToString());
				File.WriteAllText(Path.Combine(text4, "result.json"), JsonSerializer.Serialize(jobRunSummary, Js));
				entries[i] = new BatchJobEntry(i + 1, text2, text3, jobRunSummary.ExitCode, jobRunSummary.Status, jobRunSummary.ErrorCode, jobRunSummary.Error, jobRunSummary.Seconds, jobRunSummary.Hash, jobRunSummary.Verified, text5, text4);
				progress2?.Invoke($"[{i + 1}/{list.Count}] {Path.GetFileName(text2)}: {jobRunSummary.Status}");
				if (jobRunSummary.ExitCode != 0 && opt2.StopOnError)
				{
					lock (gate)
					{
						stopAt = Math.Min(stopAt, i + 1);
					}
				}
			}
		}
	}
}
