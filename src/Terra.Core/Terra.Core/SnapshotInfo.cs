namespace Terra.Core;

public sealed record SnapshotInfo(int Cols, int Rows, long RawBytes, long CompressedBytes, double Ratio, string Sha256, int Base64Length, int Chunks);
