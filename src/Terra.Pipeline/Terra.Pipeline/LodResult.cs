namespace Terra.Pipeline;

public sealed record LodResult(string Name, string LayerName, ModelPart Part, double EffectiveError, int Faces, bool Verified);
