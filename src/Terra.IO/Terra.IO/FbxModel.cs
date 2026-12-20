namespace Terra.IO;

public sealed record FbxModel(MeshData Mesh, int[]? ColorsArgb, FbxReport Report, FbxNode Root);
