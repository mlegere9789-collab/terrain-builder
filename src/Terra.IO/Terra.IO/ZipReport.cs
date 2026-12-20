namespace Terra.IO;

public sealed record ZipReport(string Path, string Sha256, long CompressedBytes, long UncompressedBytes, int Entries, int Directories, int Unsafe, int Corrupt, int NestedArchives, string CacheDir);
