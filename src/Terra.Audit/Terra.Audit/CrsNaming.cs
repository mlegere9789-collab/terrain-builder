using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.Audit;

/// <summary>What a person named for a file that states no coordinate system (FixZ): the system, the height system and the height unit.</summary>
public sealed record NamedChoice(string Crs, string Vertical, string VerticalUnit)
{
	/// <summary>True when nothing is named.</summary>
	public bool IsEmpty => Crs.Length == 0 && Vertical.Length == 0 && VerticalUnit.Length == 0;
}

/// <summary>
/// The naming of coordinate systems, between the chooser of the wizard and the job (FixZ): the choice is written into the job (<see cref="JobSource.Crs"/>, <see cref="JobSource.Vertical"/>,
/// <see cref="JobSource.VerticalUnit"/>), the same three values <c>terra audit --crs --vertical --vertical-unit</c> sets, so the audit, the build, the report and the provenance read the file as the person said.
/// </summary>
public static class CrsNaming
{
	/// <summary>Checks a system the person typed or picked: its id and name when the library knows it, else the sentence that says why not.</summary>
	public static bool TryCheck(string typed, out string id, out string name, out string problem)
	{
		CrsCheck check = CrsChoices.Check(typed ?? "");
		id = check.Id;
		name = check.Name;
		problem = "";
		if (check.Kind == CrsCheckKind.Valid)
		{
			return true;
		}
		problem = check.Kind == CrsCheckKind.Empty ? "" : (check.Message.Length > 0 ? check.Message : typed ?? "");
		return false;
	}

	/// <summary>Writes the choice into the sources of the job whose path is in <paramref name="paths"/>; an empty field of the choice leaves the source's value alone. Returns how many sources changed.</summary>
	public static int Apply(Job job, IEnumerable<string> paths, NamedChoice choice)
	{
		HashSet<string> set = new HashSet<string>(paths, StringComparer.Ordinal);
		int n = 0;
		foreach (JobSource s in job.Sources.Where(x => set.Contains(x.Path)))
		{
			bool changed = false;
			if (choice.Crs.Length > 0 && s.Crs != choice.Crs)
			{
				s.Crs = choice.Crs;
				changed = true;
			}
			if (s.Vertical != choice.Vertical && (choice.Vertical.Length > 0 || choice.Crs.Length > 0))
			{
				s.Vertical = choice.Vertical;
				changed = true;
			}
			string unit = VerticalUnitChoice.Normalise(choice.VerticalUnit);
			if (choice.Crs.Length > 0 && s.VerticalUnit != unit)
			{
				s.VerticalUnit = unit;
				changed = true;
			}
			n += changed ? 1 : 0;
		}
		return n;
	}

	/// <summary>Takes the naming back out of the sources of a job (a job that was saved and opened again).</summary>
	public static Dictionary<string, NamedChoice> Read(Job job)
	{
		Dictionary<string, NamedChoice> d = new Dictionary<string, NamedChoice>(StringComparer.Ordinal);
		foreach (JobSource s in job.Sources)
		{
			NamedChoice c = new NamedChoice(s.Crs, s.Vertical, s.VerticalUnit);
			if (!c.IsEmpty)
			{
				d[s.Path] = c;
			}
		}
		return d;
	}

	/// <summary>Writes a saved naming into the sources of a job that was rebuilt from the list of files (the list does not carry it).</summary>
	public static void Merge(Job job, IReadOnlyDictionary<string, NamedChoice> named)
	{
		foreach (JobSource s in job.Sources)
		{
			if (named.TryGetValue(s.Path, out NamedChoice? c))
			{
				if (c.Crs.Length > 0)
				{
					s.Crs = c.Crs;
				}
				s.Vertical = c.Vertical;
				s.VerticalUnit = VerticalUnitChoice.Normalise(c.VerticalUnit);
			}
		}
	}
}
