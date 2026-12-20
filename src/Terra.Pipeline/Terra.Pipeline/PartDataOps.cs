using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Surface;

namespace Terra.Pipeline;

public sealed class PartDataOps
{
	public bool[]? FilledVertex { get; set; }

	public bool[]? FilledFace { get; set; }

	public bool[]? WaterVertex { get; set; }

	public bool[]? WaterFace { get; set; }

	public bool[]? FilledNode { get; set; }

	public bool[]? WaterNode { get; set; }

	public GridWindow NodeWindow { get; set; }

	public List<string> Stamps { get; } = new List<string>();


	public MeshQualityReport? MeshQuality { get; set; }

	public long FilledNodeCount => FilledNode?.Count((bool b) => b) ?? 0;

	public long WaterNodeCount => WaterNode?.Count((bool b) => b) ?? 0;

	public string FilledLayer { get; set; } = "";


	public bool FilledLayerOn { get; set; } = true;


	public string WaterLayer { get; set; } = "";

}
