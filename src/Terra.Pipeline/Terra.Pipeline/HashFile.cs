namespace Terra.Pipeline;

public sealed record HashFile(string Format, string Algorithm, string Part, string Layer, string GeometryHash, string CanonicalHash, int Vertices, int Triangles, string JobSha256, string Plugin, string Os, string Runtime, string Architecture, string[] SourceSha256);
