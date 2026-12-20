namespace Terra.IO;

public sealed record LasVlr(string UserId, int RecordId, string Description, byte[] Data, bool Extended);
