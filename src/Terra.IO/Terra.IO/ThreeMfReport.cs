using System.Collections.Generic;

namespace Terra.IO;

public sealed record ThreeMfReport(string Unit, int Objects, int Items, int ColorGroups, int Colors, int Vertices, int Triangles, IReadOnlyList<string> Errors, IReadOnlyDictionary<string, string> Metadata)
{
	public bool Valid => Errors.Count == 0;
}
