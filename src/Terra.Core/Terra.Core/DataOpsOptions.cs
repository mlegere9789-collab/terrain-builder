using System.Collections.Generic;

namespace Terra.Core;

public sealed class DataOpsOptions
{
	public SmoothingOptions Smoothing { get; set; } = new SmoothingOptions();


	public FillOptions Fill { get; set; } = new FillOptions();


	public SeaLevelOptions SeaLevel { get; set; } = new SeaLevelOptions();


	public MeshQualityOptions Mesh { get; set; } = new MeshQualityOptions();


	public ResampleOptions Resample { get; set; } = new ResampleOptions();


	public SeamOptions Seams { get; set; } = new SeamOptions();


	public double BufferMeters { get; set; }

	public AoiRequest AoiFrom { get; set; } = new AoiRequest();


	public List<AreaSpec> Areas { get; set; } = new List<AreaSpec>();


	public List<NamedAoi> SavedAois { get; set; } = new List<NamedAoi>();


	public string PartName { get; set; } = "Terrain";


	public double MemoryBudgetMB { get; set; }
}
