using System;
using System.Collections.Generic;

namespace Terra.Core;

public sealed class BuildLog
{
	private readonly List<string> _lines = new List<string>();

	public LogLevel Level { get; set; } = LogLevel.Information;


	public IReadOnlyList<string> Lines => _lines;

	public void Add(string stage, string text)
	{
		Add(LogLevel.Information, stage, text);
	}

	public void Add(LogLevel level, string stage, string text)
	{
		if (level <= Level)
		{
			_lines.Add(stage + ": " + text);
		}
	}

	public void Error(string stage, string text)
	{
		Add(LogLevel.Error, stage, text);
	}

	public void Warn(string stage, string text)
	{
		Add(LogLevel.Warning, stage, text);
	}

	public void Debug(string stage, string text)
	{
		Add(LogLevel.Debug, stage, text);
	}

	public override string ToString()
	{
		return string.Join(Environment.NewLine, _lines);
	}
}
