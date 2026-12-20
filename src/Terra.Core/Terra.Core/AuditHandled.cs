using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Core;

public sealed class AuditHandled
{
	private readonly Dictionary<string, string> _label = new Dictionary<string, string>(StringComparer.Ordinal);

	public int Count => _label.Count;

	public bool IsHandled(string id)
	{
		return _label.ContainsKey(id);
	}

	public string? LabelKey(string id)
	{
		if (!_label.TryGetValue(id, out string value))
		{
			return null;
		}
		return value;
	}

	public void Clear()
	{
		_label.Clear();
	}

	public bool Mark(string id)
	{
		if (!AuditFixes.TryGet(id, out (string, string[]) fix))
		{
			return false;
		}
		_label[id] = fix.Item1;
		return true;
	}

	public IReadOnlyList<string> ReportLines(bool french = false)
	{
		return _label.Keys.OrderBy<string, string>((string k) => k, StringComparer.Ordinal).Select(delegate(string id)
		{
			AuditFixes.TryGet(id, out (string, string[]) fix);
			return string.Format(CultureInfo.InvariantCulture, T(french, "audit.handled.report"), id, T(french, fix.Item1), string.Join(", ", fix.Item2));
		}).ToList();
	}

	private static string T(bool fr, string key)
	{
		if (!Localization.Table(fr ? "fr" : "en").TryGetValue(key, out string value) || value.Length <= 0)
		{
			return Localization.Table("en")[key];
		}
		return value;
	}
}
