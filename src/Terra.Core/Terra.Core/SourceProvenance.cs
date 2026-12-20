using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Terra.Core;

public sealed record SourceProvenance(IReadOnlyList<string> Paths, IReadOnlyList<string> Sha256, IReadOnlyDictionary<string, string> Sidecar)
{
	public static SourceProvenance Empty { get; } = new SourceProvenance(Array.Empty<string>(), Array.Empty<string>(), new Dictionary<string, string>());


	[CompilerGenerated]
	private SourceProvenance(SourceProvenance original)
	{
		Paths = original.Paths;
		Sha256 = original.Sha256;
		Sidecar = original.Sidecar;
	}
}
