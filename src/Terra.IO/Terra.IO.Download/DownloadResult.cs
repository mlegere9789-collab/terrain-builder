using Terra.Core;

namespace Terra.IO.Download;

public sealed record DownloadResult(IgnTile Tile, DownloadStatus Status, string? Path, string? Sha256, long Bytes, bool ChecksumVerified, int Attempts, Msg? Message);
