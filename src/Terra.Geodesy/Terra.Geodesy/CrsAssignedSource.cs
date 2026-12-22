using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Geodesy;

/// <summary>
/// An elevation grid whose file states no coordinate system, given the one the person named (FixZ: the wizard's "Set the coordinate system", <c>--crs</c>). The numbers are not touched; only the system that goes with
/// them is set, and the provenance says that it was named and not read, so a report never presents it as the file's own.
/// </summary>
public sealed class CrsAssignedSource : IElevationSource
{
	private readonly IElevationSource _inner;

	public GridInfo Info { get; }

	public SourceProvenance Provenance { get; }

	/// <summary>The coordinate system that was named.</summary>
	public string NamedCrs { get; }

	public CrsAssignedSource(IElevationSource inner, string horizontal, string vertical = "")
	{
		_inner = inner;
		NamedCrs = horizontal;
		GridInfo g = inner.Info;
		Info = g with
		{
			Horizontal = horizontal,
			Vertical = (string.IsNullOrWhiteSpace(vertical) ? g.Vertical : vertical)
		};
		Dictionary<string, string> notes = new Dictionary<string, string>(Compat.Copy(inner.Provenance.Sidecar))
		{
			["crs.named"] = horizontal + " (named by the person: the file states none)"
		};
		Provenance = new SourceProvenance(inner.Provenance.Paths, inner.Provenance.Sha256, notes);
	}

	public void Read(GridWindow window, Span<float> destination)
	{
		_inner.Read(window, destination);
	}
}
