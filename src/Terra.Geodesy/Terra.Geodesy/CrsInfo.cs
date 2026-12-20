namespace Terra.Geodesy;

public sealed record CrsInfo(string Id, string Name, CrsKind Kind, string Method, double[]? AreaOfUse);
