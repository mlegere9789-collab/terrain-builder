using System;
using System.IO;
using System.Threading;

namespace Terra.Core;

public static class ReaderGuard
{
	public static bool IsPassThrough(Exception ex)
	{
		if (ex is TerraException || ex is OperationCanceledException || ex is FileNotFoundException || ex is DirectoryNotFoundException || ex is UnauthorizedAccessException || ex is PathTooLongException || ex is DriveNotFoundException || ex is ThreadAbortException || ex is StackOverflowException || ex is AccessViolationException)
		{
			return true;
		}
		return false;
	}

	public static Msg Describe(string format, string path, Exception ex)
	{
		string text = (string.IsNullOrEmpty(path) ? "" : Path.GetFileName(path));
		string text2 = ex.GetType().Name + ": " + ex.Message;
		if (text2.Length > 240)
		{
			text2 = text2.Substring(0, 240) + "...";
		}
		return Messages.E104(format, (text.Length > 0) ? (text + " (" + text2 + ")") : text2);
	}

	public static T Run<T>(string format, string path, Func<T> body)
	{
		try
		{
			return body();
		}
		catch (Exception ex) when (!IsPassThrough(ex))
		{
			throw new TerraException(Describe(format, path, ex));
		}
	}

	public static void Run(string format, string path, Action body)
	{
		try
		{
			body();
		}
		catch (Exception ex) when (!IsPassThrough(ex))
		{
			throw new TerraException(Describe(format, path, ex));
		}
	}
}
