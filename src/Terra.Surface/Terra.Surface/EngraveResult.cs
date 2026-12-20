namespace Terra.Surface;

public sealed record EngraveResult(SolidResult Solid, int PocketPixels, double PixelSize, double RemovedVolume, (double x0, double y0, double x1, double y1) Window);
