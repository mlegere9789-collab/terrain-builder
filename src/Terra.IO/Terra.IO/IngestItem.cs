namespace Terra.IO;

public sealed record IngestItem(string Path, InputKind Kind, string Note, string Origin, long Bytes);
