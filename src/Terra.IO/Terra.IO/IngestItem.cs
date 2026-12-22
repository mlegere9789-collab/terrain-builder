namespace Terra.IO;

/// <param name="Info">Extra facts that a kind of file carries ("layer=GISDATA.X;shapes=3" for an outline map); empty for most.</param>
public sealed record IngestItem(string Path, InputKind Kind, string Note, string Origin, long Bytes, string Info = "");
