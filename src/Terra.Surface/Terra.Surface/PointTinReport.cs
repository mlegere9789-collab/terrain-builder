using Terra.Core;

namespace Terra.Surface;

public sealed record PointTinReport(long InputPoints, long Duplicates, long WorkPoints, long KeptVertices, double LatticeMetres, double SnapMaxXY, double SnapRmsXY, PointThinning Thinning, double ThinningParameter, double ErrorBound, double ResidualError, double OriginX, double OriginY);
