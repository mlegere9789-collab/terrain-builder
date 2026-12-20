using System;
using System.Collections.Generic;
using System.IO;

namespace Terra.Core;

public sealed record FileFilterSpec(string NameKey, IReadOnlyList<string> Extensions)
{
	public bool Matches(string fileName)
	{
		string fileName2 = Path.GetFileName(fileName ?? "");
		foreach (string extension in Extensions)
		{
			if (extension == ".*")
			{
				return true;
			}
			if (extension.Length > 1 && fileName2.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}
}
