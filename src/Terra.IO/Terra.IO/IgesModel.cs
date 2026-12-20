using System.Collections.Generic;

namespace Terra.IO;

public sealed record IgesModel(MeshData Mesh, IReadOnlyList<NurbsSurfaceData> Surfaces, IgesReport Report, double Volume);
