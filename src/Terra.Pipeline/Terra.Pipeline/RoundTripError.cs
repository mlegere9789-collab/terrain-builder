namespace Terra.Pipeline;

public sealed record RoundTripError(string Format, string File, long Bytes, int Faces, int ReimportFaces, double MaxVertexDeviation, double VertexTolerance, double ModelVolume, double ReimportVolume, double VolumeRelDiff, double VolumeTolerance, double MaxNodeDeviation, double NodeTolerance, bool UnitsStamped, string UnitsDetail, string Precision, bool Passed, string Note);
