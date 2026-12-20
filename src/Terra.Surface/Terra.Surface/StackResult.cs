using System.Collections.Generic;

namespace Terra.Surface;

public sealed record StackResult(IReadOnlyList<StackLayer> Layers, double Sheet, double BaseZ, double StackVolume, double CapVolume, string Documentation);
