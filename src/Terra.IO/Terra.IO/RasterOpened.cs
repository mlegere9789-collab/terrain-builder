using Terra.Core;

namespace Terra.IO;

public sealed record RasterOpened(IElevationSource Source, string Format, bool CrsAssumed, string CrsBasis, string? Regrid, string FileCrs)
{
	/// <summary>What was found out about a JPEG 2000 raster (FixAA); null for the other formats.</summary>
	public Jp2Facts? Jp2 { get; init; }

	/// <summary>True when the raster does not touch the area that was asked for: it is left out of the job (the reason is in <see cref="Jp2"/>).</summary>
	public bool OutsideArea { get; init; }
}
