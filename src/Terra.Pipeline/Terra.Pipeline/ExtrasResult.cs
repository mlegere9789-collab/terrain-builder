using System.Collections.Generic;
using Terra.Surface;
using Terra.Verify;

namespace Terra.Pipeline;

public sealed class ExtrasResult
{
	public Dictionary<string, LabelSet> Labels { get; } = new Dictionary<string, LabelSet>();


	public Dictionary<string, EngraveSummary> Engraved { get; } = new Dictionary<string, EngraveSummary>();


	public Dictionary<string, StackResult> Stacks { get; } = new Dictionary<string, StackResult>();


	public Dictionary<string, ReadinessReport> Printer { get; } = new Dictionary<string, ReadinessReport>();


	public Dictionary<string, CutFillResult> CutFill { get; } = new Dictionary<string, CutFillResult>();


	public CutFillResult? CutFillTotal { get; set; }

	public List<ContextModelPart> Context { get; } = new List<ContextModelPart>();


	public ContextLayerResult? ContextRaw { get; set; }

	public TerrainOnlyReport? TerrainOnly { get; set; }

	public Dictionary<string, ControlSurface> ControlSurfaces { get; } = new Dictionary<string, ControlSurface>();


	public Dictionary<string, QuadMesh> Quads { get; } = new Dictionary<string, QuadMesh>();


	public SnapshotResult? Snapshot { get; set; }

	public Dictionary<string, IReadOnlyList<KeySpec>> TileKeys { get; } = new Dictionary<string, IReadOnlyList<KeySpec>>();

}
