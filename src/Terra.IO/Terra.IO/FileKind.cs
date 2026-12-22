namespace Terra.IO;

public enum FileKind
{
	Unknown,
	TiffLittle,
	TiffBig,
	BigTiffLittle,
	BigTiffBig,
	Las,
	EsriAscii,
	Xyz,
	XyzPoints,
	Ply,
	Pcd,
	E57,
	Surfer,
	Hfa,
	Hgt,
	HdrRaster,
	HdrHeader,
	/// <summary>A JPEG 2000 file (JP2 box signature or a raw codestream), recognised by its content (FixAA).</summary>
	Jp2
}
