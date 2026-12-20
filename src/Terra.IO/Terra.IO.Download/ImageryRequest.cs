namespace Terra.IO.Download;

public sealed record ImageryRequest(string Url, string File, string Sha256, long Bytes, bool FromCache, bool Blank, int Width, int Height, string FetchedUtc, string ContentType);
