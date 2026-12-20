using System.Collections.Generic;

namespace Terra.IO.Download;

public sealed record ImageryImage(string Path, string WorldFile, string Sha256, int Width, int Height, double XMin, double YMin, double XMax, double YMax, double Resolution, bool Assembled, IReadOnlyList<string> RequestUrls);
