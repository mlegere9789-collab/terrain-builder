namespace Terra.Pipeline;

public sealed record PartCompare(string Part, string? StoredHash, string RebuiltHash, string? StoredCanonical, string RebuiltCanonical, string Status, string Detail);
