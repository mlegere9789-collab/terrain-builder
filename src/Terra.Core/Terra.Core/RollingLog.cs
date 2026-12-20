using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Terra.Core;

public sealed class RollingLog
{
	public const long DefaultMaxBytes = 2000000L;

	public const string DefaultFileName = "terrain.log";

	public const int MinUserNameLength = 3;

	private static readonly object Gate = new object();

	private static RollingLog? _default;

	private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2.0);

	private const string Word = "[^\\\\/\\s:*?\"<>|;,]+";

	private const string Inner = "[^\\\\/\\s:*?\"<>|;,]+(?: (?!~)[^\\\\/\\s:*?\"<>|;,]+)*";

	private const string Last = "[^\\\\/\\s:*?\"<>|;,)\\]]*";

	private static readonly Regex WindowsDrive = new Regex("(?<![A-Za-z0-9])[A-Za-z]:[\\\\/](?:[^\\\\/\\s:*?\"<>|;,]+(?: (?!~)[^\\\\/\\s:*?\"<>|;,]+)*[\\\\/])*[^\\\\/\\s:*?\"<>|;,)\\]]*", RegexOptions.CultureInvariant, Timeout);

	private static readonly Regex Unc = new Regex("\\\\\\\\[^\\\\/\\s:*?\"<>|;,]+(?:[\\\\/](?:[^\\\\/\\s:*?\"<>|;,]+(?: (?!~)[^\\\\/\\s:*?\"<>|;,]+)*[\\\\/])*[^\\\\/\\s:*?\"<>|;,)\\]]*)?", RegexOptions.CultureInvariant, Timeout);

	private static readonly Regex Unix = new Regex("(?<![A-Za-z0-9_.~:])(?:/(?:home|Users|root)(?:/(?:[^\\\\/\\s:*?\"<>|;,]+(?: (?!~)[^\\\\/\\s:*?\"<>|;,]+)*/)*[^\\\\/\\s:*?\"<>|;,)\\]]*)?|~/(?:[^\\\\/\\s:*?\"<>|;,]+(?: (?!~)[^\\\\/\\s:*?\"<>|;,]+)*/)*[^\\\\/\\s:*?\"<>|;,)\\]]*)", RegexOptions.CultureInvariant, Timeout);

	public static string DefaultDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TerrainBuilder", "logs");

	public static RollingLog Default
	{
		get
		{
			lock (Gate)
			{
				return _default ?? (_default = new RollingLog(DefaultDirectory, "terrain.log", 2000000L));
			}
		}
	}

	public string Directory { get; }

	public string FileName { get; }

	public string FilePath => Path.Combine(Directory, FileName);

	public string RotatedPath => FilePath + ".1";

	public long MaxBytes { get; }

	public LogLevel Level { get; set; }

	public bool RedactPaths { get; set; }

	public IReadOnlyList<string>? UserNames { get; set; }

	public string LastError { get; private set; } = "";


	public RollingLog(string directory, string fileName = "terrain.log", long maxBytes = 2000000L, LogLevel level = LogLevel.Information, bool redactPaths = false)
	{
		Directory = directory;
		FileName = fileName;
		MaxBytes = Math.Max(1L, maxBytes);
		Level = level;
		RedactPaths = redactPaths;
	}

	public bool IsEnabled(LogLevel level)
	{
		return level <= Level;
	}

	public bool Write(string line, LogLevel level = LogLevel.Error, bool? redact = null)
	{
		if (!IsEnabled(level))
		{
			return false;
		}
		try
		{
			string text = line ?? "";
			if (redact ?? RedactPaths)
			{
				text = Redact(text, UserNames);
			}
			text = text.Replace("\r\n", " | ").Replace('\n', ' ').Replace('\r', ' ');
			string s = $"{DateTime.UtcNow:u} [{level}] {text}{Environment.NewLine}";
			byte[] bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(s);
			lock (Gate)
			{
				System.IO.Directory.CreateDirectory(Directory);
				string filePath = FilePath;
				if (File.Exists(filePath))
				{
					long length = new FileInfo(filePath).Length;
					if (length > 0 && length + bytes.Length > MaxBytes)
					{
						Compat.MoveFile(filePath, RotatedPath, overwrite: true);
					}
				}
				using FileStream fileStream = new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
				fileStream.Write(bytes, 0, bytes.Length);
			}
			LastError = "";
			return true;
		}
		catch (Exception ex)
		{
			LastError = ex.GetType().Name + ": " + ex.Message;
			return false;
		}
	}

	public static string Redact(string text)
	{
		return Redact(text, null);
	}

	public static string Redact(string text, IEnumerable<string>? userNames)
	{
		if (string.IsNullOrEmpty(text))
		{
			return text ?? "";
		}
		try
		{
			string input = Unc.Replace(text, "<path>");
			input = WindowsDrive.Replace(input, "<path>");
			input = Unix.Replace(input, "<path>");
			foreach (string item in (from n in userNames ?? CurrentUserNames()
				where n != null && n.Trim().Length >= 3
				select n.Trim()).Distinct<string>(StringComparer.OrdinalIgnoreCase))
			{
				input = Regex.Replace(input, "(?<![\\p{L}\\p{N}])" + Regex.Escape(item) + "(?![\\p{L}\\p{N}])", "<user>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Timeout);
			}
			return input;
		}
		catch (RegexMatchTimeoutException)
		{
			return "<redacted: line too complex to scan>";
		}
	}

	private static IEnumerable<string> CurrentUserNames()
	{
		List<string> list = new List<string>();
		try
		{
			list.Add(Environment.UserName);
		}
		catch (Exception)
		{
		}
		try
		{
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			if (!string.IsNullOrEmpty(folderPath))
			{
				list.Add(Path.GetFileName(folderPath.TrimEnd('\\', '/')));
			}
		}
		catch (Exception)
		{
		}
		return list;
	}
}
