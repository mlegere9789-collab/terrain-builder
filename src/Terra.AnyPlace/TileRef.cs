using System.Collections.Generic;
using Terra.Core;

namespace Terra.AnyPlace;

/// <summary>One downloadable piece of data (a tile, a project, a request) found for an area.</summary>
public sealed class TileRef
{
	public string Id { get; }

	public string Url { get; }

	public string ProviderId { get; }

	public ProviderKind Kind { get; }

	/// <summary>Footprint in longitude/latitude when known.</summary>
	public GeoBox? Box { get; }

	/// <summary>Size in bytes when the service says so, else -1.</summary>
	public long SizeBytes { get; }

	/// <summary>Published SHA-256 as lower-case hex, else "".</summary>
	public string Sha256 { get; }

	/// <summary>Acquisition date or year as published, else "".</summary>
	public string Date { get; }

	/// <summary>Horizontal coordinate system of the file when the service says so.</summary>
	public string Crs { get; }

	public TileRef(string id, string url, string providerId, ProviderKind kind, GeoBox? box, long sizeBytes = -1, string sha256 = "", string date = "", string crs = "")
	{
		Id = id ?? "";
		Url = url ?? "";
		ProviderId = providerId ?? "";
		Kind = kind;
		Box = box;
		SizeBytes = sizeBytes;
		Sha256 = sha256 ?? "";
		Date = date ?? "";
		Crs = crs ?? "";
	}

	/// <summary>File name to store the download under (last segment of the address, without query).</summary>
	public string FileName
	{
		get
		{
			string u = Url;
			int q = u.IndexOfAny(new[] { '?', '#' });
			if (q >= 0)
			{
				u = u.Substring(0, q);
			}
			int s = u.LastIndexOf('/');
			string n = s >= 0 ? u.Substring(s + 1) : u;
			return n.Length == 0 ? Id : n;
		}
	}

	public override string ToString()
	{
		return Id + " <" + Url + ">";
	}
}

/// <summary>What was found for an area from one provider.</summary>
public sealed class TileSelection
{
	public Provider Provider { get; }

	public GeoBox Area { get; }

	public IReadOnlyList<TileRef> Tiles { get; }

	public IReadOnlyList<Msg> Warnings { get; }

	/// <summary>Web requests made to find the tiles (0 for names computed offline).</summary>
	public int Requests { get; }

	/// <summary>True when a limit stopped the search before the whole area was covered; the warnings say which.</summary>
	public bool Truncated { get; }

	/// <summary>Set when the provider has no machine interface: the page to open, and the user adds the files themself.</summary>
	public string PortalUrl { get; }

	public bool NeedsKey { get; }

	public TileSelection(Provider provider, GeoBox area, IReadOnlyList<TileRef> tiles, IReadOnlyList<Msg> warnings, int requests, bool truncated, string portalUrl = "", bool needsKey = false)
	{
		Provider = provider;
		Area = area;
		Tiles = tiles;
		Warnings = warnings ?? new Msg[0];
		Requests = requests;
		Truncated = truncated;
		PortalUrl = portalUrl ?? "";
		NeedsKey = needsKey;
	}

	/// <summary>Sum of the known sizes (bytes) and how many tiles have no size.</summary>
	public (long KnownBytes, int Unknown) Size
	{
		get
		{
			long sum = 0;
			int unknown = 0;
			foreach (TileRef t in Tiles)
			{
				if (t.SizeBytes >= 0)
				{
					sum += t.SizeBytes;
				}
				else
				{
					unknown++;
				}
			}
			return (sum, unknown);
		}
	}
}
