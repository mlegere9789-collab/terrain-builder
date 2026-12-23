using System;
using System.IO;
using System.Threading;
using Terra.Core;
using Terra.IO;

namespace Terra.Audit;

/// <summary>
/// The check of one file for the data list (FixZ): the status, then the facts of the line. It never throws (except for a cancellation): a file that makes a reader fail in a way nobody foresaw (a damaged index, a
/// length that overflows, an unsupported feature) becomes a line "Cannot be read: ..." instead of an exception that ended the whole batch on its worker, left the progress at "checking" and the list without a line.
/// </summary>
public static class FileCheck
{
	/// <summary>The status and the facts of a file; both are always returned.</summary>
	public static (FileStatus Status, DataFileInfo Facts) Run(string path, CancellationToken ct = default(CancellationToken))
	{
		FileStatus status;
		try
		{
			status = FileStatusAudit.Of(path, new AuditOptions(), ct);
		}
		catch (OperationCanceledException)
		{
			throw;
		}
		catch (Exception ex)
		{
			status = new FileStatus("BLOCK", "cannot be read", "", "", PlainReason.Of(ex));
		}
		DataFileInfo facts;
		try
		{
			facts = DataFileFacts.Describe(path, status);
		}
		catch (OperationCanceledException)
		{
			throw;
		}
		catch (Exception ex)
		{
			facts = new DataFileInfo
			{
				Path = path,
				Kind = DataKind.Other,
				Level = "BLOCK",
				Problem = PlainReason.CodeOf(ex).Length > 0 ? PlainReason.CodeOf(ex) : "unreadable",
				Detail = PlainReason.Of(ex),
				ReadError = PlainReason.CodeOf(ex).Length > 0 ? "" : DataProbe.OneSentence(ex)
			};
		}
		return (status, facts);
	}
}
