namespace Terra.IO.Download;

public sealed record DownloadProgress(string Name, long Bytes, long? Total, int Attempt, string Phase);
