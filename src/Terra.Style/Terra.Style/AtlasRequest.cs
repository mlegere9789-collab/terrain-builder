using System;
using Terra.Core;

namespace Terra.Style;

public sealed class AtlasRequest
{
	public double[] Verts { get; init; } = Array.Empty<double>();


	public int TopVertexCount { get; init; }

	public int[] Triangles { get; init; } = Array.Empty<int>();


	public int TopTriangleCount { get; init; }

	public int[] BaseColors { get; init; } = Array.Empty<int>();


	public double[]? Shade { get; init; }

	public IPixelPainter Painter { get; init; }

	public TextureOptions Options { get; init; } = new TextureOptions();


	public double AutoPixelSize { get; init; } = 0.5;


	public string Crs { get; init; } = "EPSG:2154";

}
