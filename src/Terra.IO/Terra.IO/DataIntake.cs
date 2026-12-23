using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Terra.Core;

namespace Terra.IO;

/// <summary>One notice about what was added: names the file or folder, says in plain English what happened, and one next step (fix round AF).</summary>
public sealed record IntakeNote(string Kind, string Subject, string Text, string NextStep);

/// <summary>What reading the inputs produced, also when the person stopped it half way: the items read so far, whether it was stopped, and how many files the folders held.</summary>
public sealed record PartialIngest(IngestResult Result, bool Cancelled, int Expected);

/// <summary>What the wizard does with a read input: which files are new data to check, which are new photos, which are other files to show, and the notices (fix round AF).</summary>
public sealed class IntakePlan
{
	public List<IngestItem> Data { get; } = new List<IngestItem>();

	public List<IngestItem> Photos { get; } = new List<IngestItem>();

	public List<IngestItem> Others { get; } = new List<IngestItem>();

	public List<IntakeNote> Notes { get; } = new List<IntakeNote>();
}

/// <summary>
/// The decisions of "Add files" and "Add folder" that do not need Rhino (fix round AF). The wizard read an input, dropped what was already in the list without a word, dropped everything when the person pressed Esc
/// in the middle of a folder, showed nothing for an empty folder, and showed only the first refusal of the reading. Now every one of these says what happened to which file or folder.
/// </summary>
public static class DataIntake
{
	private sealed class FoundCounter : IProgress<IngestProgress>
	{
		private readonly IProgress<IngestProgress>? _inner;

		public int Expected;

		public FoundCounter(IProgress<IngestProgress>? inner)
		{
			_inner = inner;
		}

		public void Report(IngestProgress p)
		{
			if (p.Stage == "found" && int.TryParse(p.Item, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
			{
				Expected += n;
			}
			_inner?.Report(p);
		}
	}

	/// <summary>Reads the inputs like <see cref="Ingest.Expand"/>, but when the token is cancelled the items read so far are returned, marked as cancelled, instead of an exception that loses them.</summary>
	public static PartialIngest ExpandKeepingPartial(IReadOnlyList<string> inputs, string? cacheRoot, IProgress<IngestProgress>? progress, CancellationToken ct)
	{
		IngestResult result = new IngestResult();
		FoundCounter counter = new FoundCounter(progress);
		bool cancelled = false;
		try
		{
			Ingest.ExpandInto(inputs, cacheRoot, counter, ct, result);
		}
		catch (OperationCanceledException)
		{
			cancelled = true;
		}
		return new PartialIngest(result, cancelled, Math.Max(counter.Expected, result.Items.Count));
	}

	public static bool SamePath(string a, string b)
	{
		return PathKey.Same(a, b);
	}

	private static string S(bool fr, string key, params object[] args)
	{
		string text = Localization.Table(fr ? "fr" : "en").TryGetValue(key, out string v) && v.Length > 0 ? v : (Localization.Table("en").TryGetValue(key, out string en) ? en : key);
		return args.Length == 0 ? text : string.Format(CultureInfo.InvariantCulture, text, args);
	}

	private static string Files(int n, bool fr)
	{
		return n == 1 ? S(fr, "intake.files.one") : S(fr, "intake.files.many", n);
	}

	private static string SubFolders(int n, bool fr)
	{
		return n == 1 ? S(fr, "intake.subs.one") : S(fr, "intake.subs.many", n);
	}

	private static string NameOf(string path)
	{
		string name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
		return name.Length > 0 ? name : path;
	}

	/// <summary>Sorts the items of a read input into what is new data, new photos and other files, and writes the notices.</summary>
	/// <param name="inputs">What the person chose (files or folders).</param>
	/// <param name="read">What reading them gave.</param>
	/// <param name="dataListed">True when the path is already in the data list.</param>
	/// <param name="photoListed">True when the path is already in the photo list.</param>
	/// <param name="forcePhoto">The input was added as photos.</param>
	/// <param name="fr">Language of the notices.</param>
	public static IntakePlan Plan(IReadOnlyList<string> inputs, PartialIngest read, Func<string, bool> dataListed, Func<string, bool> photoListed, bool forcePhoto, bool fr)
	{
		IntakePlan plan = new IntakePlan();
		HashSet<string> seenData = new HashSet<string>(StringComparer.Ordinal);
		HashSet<string> seenPhotos = new HashSet<string>(StringComparer.Ordinal);
		List<string> duplicates = new List<string>();
		foreach (IngestItem it in read.Result.Items)
		{
			bool photo = it.Kind == InputKind.Photo || (forcePhoto && it.Kind != InputKind.Elevation);
			if ((it.Kind == InputKind.Elevation || it.Kind == InputKind.PointCloud) && !forcePhoto)
			{
				if (dataListed(it.Path) || !seenData.Add(PathKey.Normalize(it.Path)))
				{
					duplicates.Add(it.Path);
				}
				else
				{
					plan.Data.Add(it);
				}
			}
			else if (photo)
			{
				if (photoListed(it.Path) || !seenPhotos.Add(PathKey.Normalize(it.Path)))
				{
					duplicates.Add(it.Path);
				}
				else
				{
					plan.Photos.Add(it);
				}
			}
		}
		plan.Others.AddRange(read.Result.Items.Where(x => x.Kind != InputKind.Elevation && x.Kind != InputKind.PointCloud && x.Kind != InputKind.Photo));
		// what the reading itself refused: every message, not only the first
		HashSet<string> said = new HashSet<string>(StringComparer.Ordinal);
		foreach (Msg m in read.Result.Messages)
		{
			if (!said.Add(m.Code + "|" + m.Evidence))
			{
				continue;
			}
			const string notFound = "not found: ";
			if (m.Evidence.StartsWith(notFound, StringComparison.Ordinal))
			{
				string missing = m.Evidence.Substring(notFound.Length);
				plan.Notes.Add(new IntakeNote("input.notfound", missing, S(fr, "intake.notfound", NameOf(missing)), S(fr, "intake.notfound.next")));
			}
			else
			{
				string subject = m.Evidence.Length > 0 ? m.Evidence : (inputs.Count > 0 ? inputs[0] : "");
				string fix = m.Fix.Length > 0 ? m.Fix : S(fr, "intake.failed.next");
				plan.Notes.Add(new IntakeNote("message", subject, S(fr, "intake.failed", subject.Length > 0 ? NameOf(subject) : "?", m.Text), fix));
			}
		}
		// folders: empty, and the sub-folder rule
		foreach (string input in inputs.Where(Directory.Exists))
		{
			List<IngestItem> mine = read.Result.Items.Where(i => string.Equals(i.Origin, input, StringComparison.Ordinal)).ToList();
			if (mine.Count == 0)
			{
				if (!read.Cancelled)
				{
					plan.Notes.Add(new IntakeNote("folder.empty", input, S(fr, "intake.empty", NameOf(input)), S(fr, "intake.empty.next")));
				}
				continue;
			}
			string root = PathKey.Normalize(input);
			HashSet<string> subs = new HashSet<string>(StringComparer.Ordinal);
			int direct = 0;
			foreach (IngestItem i in mine)
			{
				string dir = PathKey.Normalize(Path.GetDirectoryName(i.Path) ?? root);
				if (string.Equals(dir, root, StringComparison.Ordinal))
				{
					direct++;
					continue;
				}
				while (dir.Length > root.Length && dir.StartsWith(root, StringComparison.Ordinal) && subs.Add(dir))
				{
					dir = PathKey.Normalize(Path.GetDirectoryName(dir) ?? root);
				}
			}
			if (subs.Count > 0 && !read.Cancelled)
			{
				plan.Notes.Add(new IntakeNote("subfolders", input, S(fr, "intake.subfolders", Files(mine.Count, fr), NameOf(input), direct, mine.Count - direct, SubFolders(subs.Count, fr)), ""));
			}
		}
		if (duplicates.Count == 1)
		{
			plan.Notes.Add(new IntakeNote("duplicate", duplicates[0], S(fr, "intake.duplicate", NameOf(duplicates[0])), S(fr, "intake.duplicate.next")));
		}
		else if (duplicates.Count > 1)
		{
			plan.Notes.Add(new IntakeNote("duplicate", duplicates[0], S(fr, "intake.duplicate.many", duplicates.Count, NameOf(duplicates[0])), S(fr, "intake.duplicate.next")));
		}
		if (read.Cancelled)
		{
			string first = inputs.Count > 0 ? inputs[0] : "";
			plan.Notes.Add(new IntakeNote("stopped", first, S(fr, "intake.stopped", read.Result.Items.Count, read.Expected, NameOf(first)), S(fr, "intake.stopped.next")));
		}
		foreach (IntakeNote n in plan.Notes)
		{
			if (n.Subject.Length == 0 || (n.NextStep.Length == 0 && n.Kind != "subfolders"))
			{
				throw new InvalidOperationException("an intake notice without a subject or a next step: " + n.Kind);
			}
		}
		return plan;
	}

	/// <summary>The line of the data list for a notice.</summary>
	public static DataLine NoteLine(IntakeNote n)
	{
		return new DataLine(n.Subject, NameOf(n.Subject), DataLineStatus.Notice, n.Text, n.NextStep, false);
	}

	/// <summary>The kind a file will be shown as before it is checked (a point cloud or a grid), from its extension.</summary>
	public static DataKind GuessKind(string path)
	{
		string e = Path.GetExtension(path).ToLowerInvariant();
		return e == ".las" || e == ".laz" || e == ".copc" || e == ".ply" || e == ".pcd" || e == ".e57" ? DataKind.PointCloud : DataKind.Elevation;
	}
}

/// <summary>A sentence for the person from an exception of the file system or of a reader (fix round AF): never the text of the exception, a type name or a path.</summary>
public static class PlainReason
{
	/// <summary>"locked", "denied", "toolong" or "missing" when the cause has its own message and next step, "" otherwise.</summary>
	public static string CodeOf(Exception ex)
	{
		switch (ex)
		{
		case FileNotFoundException _:
		case DirectoryNotFoundException _:
			return "missing";
		case UnauthorizedAccessException _:
			return "denied";
		case PathTooLongException _:
			return "toolong";
		case IOException io when IsSharing(io):
			return "locked";
		default:
			return "";
		}
	}

	private static bool IsSharing(IOException io)
	{
		int code = io.HResult & 0xFFFF;
		string m = io.Message ?? "";
		return code == 32 || code == 33 || m.IndexOf("used by another process", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("being used", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("sharing violation", StringComparison.OrdinalIgnoreCase) >= 0;
	}

	/// <summary>One plain sentence without a capital or a full stop at the ends: "the file is open in another program".</summary>
	public static string Of(Exception ex)
	{
		if (ex is TerraException te)
		{
			return te.Msg.Text;
		}
		switch (ex)
		{
		case FileNotFoundException _:
		case DirectoryNotFoundException _:
			return "the file is no longer there";
		case UnauthorizedAccessException _:
			return "you are not allowed to open it";
		case PathTooLongException _:
			return "the path is too long";
		case EndOfStreamException _:
			return "the file ends too soon: it is cut short";
		case InvalidDataException _:
		case FormatException _:
			return "the file is damaged or incomplete";
		case IOException io when IsSharing(io):
			return "the file is open in another program";
		default:
			return "the file could not be read";
		}
	}
}
