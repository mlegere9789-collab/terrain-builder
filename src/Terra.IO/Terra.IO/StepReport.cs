using System.Collections.Generic;

namespace Terra.IO;

public sealed record StepReport(string Schema, string UnitName, double MetersPerUnit, int Points, int Faces, int Loops, int Solids, int Shells, int OpenShells, int Entities, int Surfaces, IReadOnlyList<string> Errors)
{
	public bool Valid => Errors.Count == 0;
}
