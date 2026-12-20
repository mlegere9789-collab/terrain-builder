using Terra.Core;

namespace Terra.IO;

public sealed record RasterOpened(IElevationSource Source, string Format, bool CrsAssumed, string CrsBasis, string? Regrid, string FileCrs);
