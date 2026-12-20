using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public sealed class ContextLayerResult
{
	public const string Label = "CONTEXT (MNS-derived: buildings and vegetation, not terrain)";

	public IReadOnlyList<ContextPart> Parts { get; init; } = Array.Empty<ContextPart>();


	public double[] Vertices => Parts.SelectMany((ContextPart p) => p.Vertices).ToArray();

	public int[] Triangles
	{
		get
		{
			List<int> list = new List<int>();
			int off = 0;
			foreach (ContextPart part in Parts)
			{
				list.AddRange(part.Triangles.Select((int i) => i + off));
				off += part.Vertices.Length / 3;
			}
			return list.ToArray();
		}
	}

	public int CellCount { get; init; }

	public double Area { get; init; }

	public double Volume { get; init; }

	public double MinHeight { get; init; }

	public double MaxHeightAboveTerrain { get; init; }

	public string Product { get; init; } = "MNS";


	public IReadOnlyList<string> SourceHashes { get; init; } = Array.Empty<string>();


	public string GeometryHash => Hashing.GeometryHash(Vertices, Triangles);
}
