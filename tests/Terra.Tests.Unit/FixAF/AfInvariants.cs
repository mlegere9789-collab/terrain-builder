using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixAF;

/// <summary>What every line of the data step must satisfy (AF-1, AF-3): a status that is not "checking", a reason, details, and for a file that cannot be used one next step; no raw exception text.</summary>
internal static class AfInvariants
{
	private static readonly string[] RawMarkers = { "System.", "Exception", "   at ", "HRESULT", "Object reference", "Index was outside", "Parameter name", "Could not find", "Access to the path", "The process cannot access", "Unexpected end", "{0}", "{1}", "null" };

	/// <summary>Returns the problems of one row ("" when none).</summary>
	public static List<string> Problems(AfRow row)
	{
		List<string> p = new List<string>();
		string name = System.IO.Path.GetFileName(row.Path);
		DataLine l = row.Line;
		if (l.Status == DataLineStatus.Checking)
		{
			p.Add("no status (still 'checking')");
		}
		if (string.IsNullOrWhiteSpace(l.Text))
		{
			p.Add("empty reason");
		}
		if (string.IsNullOrWhiteSpace(row.CheckText))
		{
			p.Add("empty details");
		}
		if (string.IsNullOrWhiteSpace(l.FileName) || (name.Length > 0 && !l.FileName.Contains(name, StringComparison.Ordinal) && !l.Path.EndsWith(l.FileName, StringComparison.Ordinal)))
		{
			p.Add("the line does not name the file");
		}
		if ((l.Status == DataLineStatus.Cannot || l.Status == DataLineStatus.NeedsCrs) && string.IsNullOrWhiteSpace(l.NextStep))
		{
			p.Add("a file that cannot be used has no next step");
		}
		foreach (string m in RawMarkers)
		{
			if ((l.Text + " " + l.NextStep + " " + row.CheckText).Contains(m, StringComparison.Ordinal))
			{
				p.Add("raw text '" + m + "' in the line");
			}
		}
		return p;
	}

	public static void AssertClean(IReadOnlyList<AfRow> rows)
	{
		List<string> all = new List<string>();
		foreach (AfRow r in rows)
		{
			foreach (string s in Problems(r))
			{
				all.Add(System.IO.Path.GetFileName(r.Path) + ": " + s + " [" + r.Line.Text + "]");
			}
		}
		Assert.True(all.Count == 0, string.Join("\n", all));
	}
}
