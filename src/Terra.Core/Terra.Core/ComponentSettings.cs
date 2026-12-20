using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Core;

public static class ComponentSettings
{
	public const string Source = "Source";

	public const string Audit = "Audit";

	public const string Area = "Area";

	public const string Surface = "Surface";

	public const string Solid = "Solid";

	public const string Style = "Style";

	public const string Build = "Build";

	public const string Verify = "Verify";

	private static readonly (string component, string[] prefixes)[] Table = new(string, string[])[8]
	{
		("Source", new string[6] { "Input.", "Points.", "Height.", "OverlapRule", "DataOps.Resample.", "DataOps.Seams." }),
		("Audit", new string[1] { "Audit." }),
		("Area", new string[5] { "SnapToNodes", "DataOps.AoiFrom.", "DataOps.BufferMeters", "Origin.", "OriginChoice." }),
		("Surface", new string[8] { "Surface.", "Tin.", "DataOps.Smoothing.", "DataOps.Fill.", "DataOps.SeaLevel.", "DataOps.Mesh.", "Extras.ControlSurface.", "Extras.QuadMesh." }),
		("Solid", new string[4] { "Solid.", "Extras.Printer.", "Extras.CutFill.", "Extras.Context." }),
		("Style", new string[6] { "Style.", "Texture.", "ColorMode", "Derived.", "Sun.", "Render." }),
		("Build", new string[8] { "Limits.", "Document.", "PrintScale", "DataOps.PartName", "DataOps.MemoryBudgetMB", "Extras.Snapshot.", "Acknowledged", "AcknowledgeAllWarnings" }),
		("Verify", new string[1] { "Verify." })
	};

	public static IEnumerable<string> Components => Table.Select(((string component, string[] prefixes) t) => t.component);

	public static string? ComponentOf(string path)
	{
		(string, string[])[] table = Table;
		for (int i = 0; i < table.Length; i++)
		{
			(string, string[]) tuple = table[i];
			string item = tuple.Item1;
			string[] item2 = tuple.Item2;
			foreach (string text in item2)
			{
				if (text.EndsWith(".", StringComparison.Ordinal) ? path.StartsWith(text, StringComparison.Ordinal) : path.Equals(text, StringComparison.Ordinal))
				{
					return item;
				}
			}
		}
		return null;
	}

	public static IReadOnlyList<JobOption> For(string component)
	{
		string component2 = component;
		return JobOptions.All.Where((JobOption o) => ComponentOf(o.Path) == component2).ToList();
	}
}
