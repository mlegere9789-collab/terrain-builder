namespace Terra.Audit;

public sealed record RhinoEnv(string Version, string Runtime, string Platform, string Units, double AbsoluteTolerance, double OriginDistanceKm = 0.0);
