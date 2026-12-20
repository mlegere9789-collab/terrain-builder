namespace Terra.Core;

public sealed class ExtrasOptions
{
	public ContextLayerOptions Context { get; set; } = new ContextLayerOptions();


	public CutFillOptions CutFill { get; set; } = new CutFillOptions();


	public PrinterOptions Printer { get; set; } = new PrinterOptions();


	public ControlSurfaceOptions ControlSurface { get; set; } = new ControlSurfaceOptions();


	public QuadMeshOptions QuadMesh { get; set; } = new QuadMeshOptions();


	public SnapshotOptions Snapshot { get; set; } = new SnapshotOptions();

}
