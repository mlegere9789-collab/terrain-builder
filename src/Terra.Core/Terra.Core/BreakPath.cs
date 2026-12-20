using System.Collections.Generic;

namespace Terra.Core;

public sealed record BreakPath(string Name, IReadOnlyList<(int col, int row)> Nodes, bool Closed)
{
	public IEnumerable<((int col, int row) a, (int col, int row) b)> Segments()
	{
		for (int i = 0; i + 1 < Nodes.Count; i++)
		{
			yield return (a: Nodes[i], b: Nodes[i + 1]);
		}
		if (Closed && Nodes.Count > 2)
		{
			IReadOnlyList<(int col, int row)> nodes = Nodes;
			yield return (a: nodes[nodes.Count - 1], b: Nodes[0]);
		}
	}
}
