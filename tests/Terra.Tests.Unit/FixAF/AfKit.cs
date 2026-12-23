using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Terra.Audit;
using Terra.Core;
using Terra.IO;

namespace Terra.Tests.FixAF;

/// <summary>One file as the data step shows it: what was classified, the facts, the line of the list and the line of "Details of the check".</summary>
internal sealed record AfRow(string Path, IngestItem Item, DataFileInfo Facts, DataLine Line, string CheckText);

/// <summary>
/// Headless equivalent of pressing "Add files..." or "Add folder..." (fix round AF): expand the input, check every elevation or point-cloud file as the wizard's worker does (FileCheck.Run),
/// describe every other file as ApplyIngest does, then build the lines of the list and the lines of "Details of the check". No Rhino, no UI.
/// </summary>
internal static class AfKit
{
	public static List<AfRow> Add(IEnumerable<string> inputs, bool fr = false, CancellationToken ct = default(CancellationToken))
	{
		IngestResult r = Ingest.Expand(inputs, Path.Combine(TempDir(), "cache"), null, ct);
		return Rows(r, fr, ct);
	}

	public static List<AfRow> Rows(IngestResult r, bool fr = false, CancellationToken ct = default(CancellationToken))
	{
		List<DataFileInfo> facts = new List<DataFileInfo>();
		foreach (IngestItem it in r.Items)
		{
			if (it.Kind == InputKind.Elevation || it.Kind == InputKind.PointCloud)
			{
				facts.Add(FileCheck.Run(it.Path, ct).Facts);
			}
			else
			{
				facts.Add(DataFileFacts.Describe(it, null));
			}
		}
		IReadOnlyList<DataLine> lines = DataLines.Build(facts, fr);
		var check = DataLines.CheckLines(lines, fr);
		List<AfRow> rows = new List<AfRow>();
		for (int i = 0; i < lines.Count; i++)
		{
			rows.Add(new AfRow(r.Items[i].Path, r.Items[i], facts[i], lines[i], check[i].Text));
		}
		return rows;
	}

	/// <summary>The text of the table that AF-1 records: one block per file.</summary>
	public static string Table(string title, IReadOnlyList<AfRow> rows, string? root = null)
	{
		StringBuilder sb = new StringBuilder();
		sb.AppendLine("## " + title);
		foreach (AfRow row in rows)
		{
			string p = (root != null && row.Path.StartsWith(root, StringComparison.Ordinal)) ? row.Path.Substring(root.Length).TrimStart('/', '\\') : row.Path;
			sb.AppendLine("FILE    " + p);
			sb.AppendLine("  status   " + row.Line.Status);
			sb.AppendLine("  reason   " + row.Line.Text);
			sb.AppendLine("  next     " + (row.Line.NextStep.Length > 0 ? row.Line.NextStep : "(none)"));
			sb.AppendLine("  details  " + row.CheckText);
		}
		return sb.ToString();
	}

	public static string Dump(string name, string text)
	{
		string dir = Environment.GetEnvironmentVariable("TERRA_AF_DUMP") ?? "";
		if (dir.Length == 0)
		{
			return "";
		}
		Directory.CreateDirectory(dir);
		string file = System.IO.Path.Combine(dir, name + ".txt");
		File.WriteAllText(file, text);
		return file;
	}

	public static string TempDir()
	{
		string d = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "terra-fixaf-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		Directory.CreateDirectory(d);
		return d;
	}
}

internal static class AfPlan
{
	public static (PartialIngest Read, IntakePlan Plan) Run(IReadOnlyList<string> inputs, ISet<string>? listed = null, bool forcePhoto = false, bool fr = false, CancellationToken ct = default(CancellationToken), IProgress<IngestProgress>? progress = null)
	{
		PartialIngest read = DataIntake.ExpandKeepingPartial(inputs, Path.Combine(AfKit.TempDir(), "cache"), progress, ct);
		HashSet<string> have = new HashSet<string>(listed ?? new HashSet<string>(), StringComparer.Ordinal);
		IntakePlan plan = DataIntake.Plan(inputs, read, p => have.Any(h => DataIntake.SamePath(h, p)) , p => false, forcePhoto, fr);
		return (read, plan);
	}
}

internal sealed class SyncProgress : IProgress<IngestProgress>
{
	private readonly Action<IngestProgress> _a;

	public SyncProgress(Action<IngestProgress> a) { _a = a; }

	public void Report(IngestProgress value) { _a(value); }
}
