namespace Terra.IO;

public sealed record NurbsSurfaceData(int DegreeU, int DegreeV, int CountU, int CountV, double[] KnotsU, double[] KnotsV, double[] Points, double[]? Weights = null, string Name = "surface");
