using Terra.Core;

namespace Terra.Mosaic;

public sealed record TilePlacement(IElevationSource Source, int Col0, int Row0, string Name);
