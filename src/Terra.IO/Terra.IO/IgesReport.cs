using System.Collections.Generic;

namespace Terra.IO;

public sealed record IgesReport(int StartLines, int GlobalLines, int DirectoryLines, int ParameterLines, int Entities, string UnitName, int UnitFlag, double Scale, IReadOnlyDictionary<int, int> EntityCounts, int Faces, int Solids, int Surfaces128, IReadOnlyList<string> Errors)
{
	public bool Valid => Errors.Count == 0;
}
