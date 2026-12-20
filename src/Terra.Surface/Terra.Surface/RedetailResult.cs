using Terra.Core;

namespace Terra.Surface;

public sealed record RedetailResult(SurfaceResult Surface, int ReplacedTriangles, int NewTriangles, int AddedVertices, int SeamEdges, GridWindow PatchWindow, double PatchResidual, bool Changed, string Note);
