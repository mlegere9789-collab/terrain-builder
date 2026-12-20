using System;
using Terra.Core;
using Terra.Style;
using Terra.Surface;
using Terra.Verify;

namespace Terra.Pipeline;

public sealed class ModelPart
{
	public string Name { get; init; } = "";


	public string ObjectName { get; set; } = "";


	public EdgeInterpolationInfo? EdgeInterpolation { get; set; }

	public double PrecisionTolerance { get; set; }

	public double PrecisionSlack { get; set; }

	public double[] Vertices { get; init; } = Array.Empty<double>();


	public int[] Triangles { get; init; } = Array.Empty<int>();


	public int[] Colors { get; init; } = Array.Empty<int>();


	public int[]? PreviewColors { get; set; }

	public int TopTriangleCount { get; init; }

	public double[]? Uv { get; set; }

	public string? TextureImage { get; set; }

	public TextureSet? Atlas { get; set; }

	public PhotoReport? PhotoReport { get; set; }

	public double PhotoCoverage { get; set; }

	public bool IsSolid { get; init; }

	public SurfaceResult Surface { get; init; }

	public SolidResult? Solid { get; init; }

	public Aoi Aoi { get; init; }

	public VerificationReport? Verification { get; set; }

	public string LayerName { get; set; } = "";


	public PartDataOps? DataOps { get; set; }

	public double EffectiveError { get; set; }

	public string? Lod { get; set; }
}
