using System.Collections.Generic;

namespace Terra.Style;

public sealed record StyleBake(TextureSet Atlas, double[]? Uv, AtlasResult Stats, IReadOnlyList<string> Notes);
