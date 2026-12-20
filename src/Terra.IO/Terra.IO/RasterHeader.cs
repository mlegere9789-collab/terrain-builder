using System.Collections.Generic;
using Terra.Core;

namespace Terra.IO;

public sealed record RasterHeader(int Width, int Height, int Bits, int SampleFormat, int Compression, int Predictor, int SamplesPerPixel, bool Tiled, int RowsPerStrip, int TileWidth, int TileHeight, double ScaleX, double ScaleY, double TieI, double TieJ, double TieX, double TieY, RasterType RasterType, int ProjectedCs, int VerticalCs, string GeoAscii, float? NoData, bool HasGeoref, long FileLength, long MaxByteExtent, double Scale = 1.0, double Offset = 0.0, string CrsCode = "", string CrsBasis = "", int LercExtra = 0, int Planar = 1, IReadOnlyList<string>? BandNames = null, double[]? Affine = null, JpegTiffInfo? Jpeg = null, double[]? BandScaleOffset = null);
