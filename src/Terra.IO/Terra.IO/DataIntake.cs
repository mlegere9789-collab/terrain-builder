using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Terra.Core;

namespace Terra.IO;

/// <summary>One notice about what was added: names the file or folder, says in plain English what happened, and one next step (fix round AF).</summary>
public sealed record IntakeNote(string Kind, string Subject, string Text, string NextStep);

/// <summary>What reading the inputs produced, also when the person stopped it half way.</summary>
public sealed record PartialIngest(IngestResult Result, bool Cancelled, int Expected);

/// <summary>What the wizard does with a read input: which files are new data to check, which are new photos, which are other files to show, and the notices.</summary>
public sealed class IntakePlan
{
	public List<IngestItem> Data { get; } = new List<IngestItem>();

	public List<IngestItem> Photos { get; } = new List<IngestItem>();

	public List<IngestItem> Others { get; } = new List<IngestItem>();

	public List<IntakeNote> Notes { get; } = new List<IntakeNote>();
}

/// <summary>The decisions of "Add files" and "Add folder" that do not need Rhino (fix round AF).</summary>
public static class DataIntake
{
	public static PartialIngest ExpandKeepingPartial(IReadOnlyList<string> inputs, string? cacheRoot, IProgress<IngestProgress>? progress, CancellationToken ct)
	{
		return new PartialIngest(Ingest.Expand(inputs, cacheRoot, progress, ct), false, 0);
	}

	public static bool SamePath(string a, string b)
	{
		return string.Equals(a, b, StringComparison.Ordinal);
	}

	public static IntakePlan Plan(IReadOnlyList<string> inputs, PartialIngest read, Func<string, bool> dataListed, Func<string, bool> photoListed, bool forcePhoto, bool fr)
	{
		IntakePlan plan = new IntakePlan();
		foreach (IngestItem it in read.Result.Items)
		{
			bool photo = it.Kind == InputKind.Photo || (forcePhoto && it.Kind != InputKind.Elevation);
			if ((it.Kind == InputKind.Elevation || it.Kind == InputKind.PointCloud) && !forcePhoto)
			{
				if (!dataListed(it.Path))
				{
					plan.Data.Add(it);
				}
			}
			else if (photo)
			{
				if (!photoListed(it.Path))
				{
					plan.Photos.Add(it);
				}
			}
		}
		plan.Others.AddRange(read.Result.Items.Where(x => x.Kind != InputKind.Elevation && x.Kind != InputKind.PointCloud && x.Kind != InputKind.Photo));
		return plan;
	}

	public static DataLine NoteLine(IntakeNote n)
	{
		return new DataLine(n.Subject, Path.GetFileName(n.Subject.TrimEnd(Path.DirectorySeparatorChar)), DataLineStatus.Notice, n.Text, n.NextStep, false);
	}
}

/// <summary>A sentence for the person from an exception of the file system or a reader (fix round AF). Stub of the behaviour before the fix: the text of the exception.</summary>
public static class PlainReason
{
	public static string Of(Exception ex)
	{
		return ex.Message;
	}
}
