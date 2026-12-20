using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using Terra.Core;

namespace Terra.IO.Download;

public sealed class ImageryResult
{
	public IReadOnlyList<ImageryImage> Images { get; init; } = Array.Empty<ImageryImage>();


	public IReadOnlyList<ImageryRequest> Requests { get; init; } = Array.Empty<ImageryRequest>();


	public string Service { get; init; } = "";


	public string Layer { get; init; } = "";


	public string Crs { get; init; } = "";


	public string Format { get; init; } = "";


	public double Resolution { get; init; }

	public string Attribution { get; init; } = "";


	public string Licence { get; init; } = "";


	public string ServiceTerms { get; init; } = "";


	public long Pixels { get; init; }

	public bool AllBlank { get; init; }

	public bool Offline { get; init; }

	[JsonIgnore]
	public List<Msg> Messages { get; } = new List<Msg>();


	public int FromCache => Requests.Count((ImageryRequest r) => r.FromCache);

	public string CreditLine => Attribution + ", " + Licence;
}
