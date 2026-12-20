using Terra.Core;
using Terra.IO;

namespace Terra.Audit;

public sealed record TileInfo(string Path, string Name, GridInfo Grid, RasterHeader? Header, IgnName? NameInfo, Sidecar? Sidecar, string Sha256, long FileLength, TileStats? Stats, Msg? LoadError);
