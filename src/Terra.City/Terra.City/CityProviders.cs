using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Terra.Core;
using Terra.IO;

namespace Terra.City;

/// <summary>A rectangle in the coordinates of a CRS, the area a city is wanted for.</summary>
public sealed class CityArea
{
	public double MinX { get; set; }

	public double MinY { get; set; }

	public double MaxX { get; set; }

	public double MaxY { get; set; }

	/// <summary>The CRS the rectangle is given in (an EPSG code or definition).</summary>
	public string Crs { get; set; } = "";

	public double Width => MaxX - MinX;

	public double Height => MaxY - MinY;

	public CityArea()
	{
	}

	public CityArea(double minX, double minY, double maxX, double maxY, string crs)
	{
		MinX = minX;
		MinY = minY;
		MaxX = maxX;
		MaxY = maxY;
		Crs = crs;
	}
}

/// <summary>Settings of a fetch.</summary>
public sealed class CityFetchOptions
{
	/// <summary>The user agreed that the provider may use the network.</summary>
	public bool OnlineConsent { get; set; }

	/// <summary>Stop after about this many points (0 = no limit).</summary>
	public long MaxPoints { get; set; }

	public Action<string, int, int> Progress { get; set; }
}

/// <summary>What a provider returns: points in the source CRS with their provenance.</summary>
public sealed class CityPointBatch
{
	public PointSet Points { get; set; } = new PointSet();

	/// <summary>The CRS of the points (required: there is no default country).</summary>
	public string Crs { get; set; } = "";

	public string VerticalCrs { get; set; } = "";

	/// <summary>The credit line for exports and the report ("Source name, licence").</summary>
	public string Credit { get; set; } = "";

	public string Licence { get; set; } = "";

	/// <summary>Files or urls the points came from.</summary>
	public List<string> Sources { get; set; } = new List<string>();

	/// <summary>True when the provider says the points carry ASPRS classes.</summary>
	public bool Classified { get; set; }

	/// <summary>Messages of the provider itself (a typed coordinate system that replaced the one of a file); the runner puts them in front of the result's messages.</summary>
	public List<Msg> Messages { get; set; } = new List<Msg>();
}

/// <summary>
/// The minimal interface the city module needs from a source of LiDAR points. The place module (any place on Earth: national
/// portals, tile indexes, CRS resolution) implements it; the city module never knows which country the data is from.
/// </summary>
public interface ICityPointProvider
{
	string Id { get; }

	string Name { get; }

	/// <summary>True when fetching uses the network (the user's consent is then required).</summary>
	bool NeedsNetwork { get; }

	/// <summary>True when the provider has data for the area (a cheap check: no download).</summary>
	bool Covers(CityArea area);

	CityPointBatch Fetch(CityArea area, CityFetchOptions options, CancellationToken ct);
}

/// <summary>Optional: building outlines from elsewhere (a cadastre, a map). When present the buildings are cut to these outlines.</summary>
public interface ICityFootprintProvider
{
	string Id { get; }

	/// <summary>Outlines in the coordinates of the area's CRS.</summary>
	IList<Polygon> Fetch(CityArea area, CityFetchOptions options, CancellationToken ct);
}

/// <summary>
/// The providers the place module (or anything else) has made available. The city dialog lists them as a source when there is at least one;
/// the plug-in start-up of the place module calls <see cref="Register"/>.
/// </summary>
public static class CityProviderRegistry
{
	private static readonly object Lock = new object();

	private static readonly List<ICityPointProvider> Items = new List<ICityPointProvider>();

	public static void Register(ICityPointProvider provider)
	{
		lock (Lock)
		{
			Items.RemoveAll((ICityPointProvider p) => p.Id == provider.Id);
			Items.Add(provider);
		}
	}

	public static bool Unregister(string id)
	{
		lock (Lock)
		{
			return Items.RemoveAll((ICityPointProvider p) => p.Id == id) > 0;
		}
	}

	public static IReadOnlyList<ICityPointProvider> All()
	{
		lock (Lock)
		{
			return Items.OrderBy((ICityPointProvider p) => p.Name, StringComparer.Ordinal).ToList();
		}
	}

	public static ICityPointProvider Find(string id)
	{
		lock (Lock)
		{
			return Items.FirstOrDefault((ICityPointProvider p) => p.Id == id);
		}
	}
}

/// <summary>Points that are already in memory (a test, a document, another module).</summary>
public sealed class MemoryPointProvider : ICityPointProvider
{
	private readonly CityPointBatch _batch;

	public string Id { get; }

	public string Name { get; }

	public bool NeedsNetwork => false;

	public MemoryPointProvider(string id, CityPointBatch batch)
	{
		Id = id;
		Name = id;
		_batch = batch;
	}

	public bool Covers(CityArea area)
	{
		return _batch.Points.Count > 0;
	}

	public CityPointBatch Fetch(CityArea area, CityFetchOptions options, CancellationToken ct)
	{
		PointSet ps = new PointSet();
		PointSet src = _batch.Points;
		for (int i = 0; i < src.Count; i++)
		{
			ct.ThrowIfCancellationRequested();
			if (src.X[i] >= area.MinX && src.X[i] <= area.MaxX && src.Y[i] >= area.MinY && src.Y[i] <= area.MaxY)
			{
				ps.Add(src.X[i], src.Y[i], src.Z[i], src.Class[i], src.ReturnNumber[i], src.NumberOfReturns[i], src.Intensity[i]);
			}
		}
		return new CityPointBatch
		{
			Points = ps,
			Crs = _batch.Crs,
			VerticalCrs = _batch.VerticalCrs,
			Credit = _batch.Credit,
			Licence = _batch.Licence,
			Sources = new List<string>(_batch.Sources),
			Classified = _batch.Classified
		};
	}
}

/// <summary>
/// LAS, LAZ and COPC files on disk. The CRS comes from <see cref="CrsOverride"/> when one was typed, else from each file. A typed code is checked first (an unknown one is refused as such, E1222) and always wins:
/// it is the person's word against a record in the file that is wrong more often than people think; when the file names a different system the result says so (W1221) with both codes.
/// </summary>
public sealed class FilePointProvider : ICityPointProvider
{
	private readonly IList<string> _files;

	public string Id => "files";

	public string Name => "Point cloud files";

	public bool NeedsNetwork => false;

	/// <summary>The coordinate system that was typed (an EPSG code or a definition): it is used for every file and wins over the one inside a file; "" when none was typed. Nothing is ever assumed.</summary>
	public string CrsOverride { get; set; } = "";

	public string Credit { get; set; } = "";

	public string Licence { get; set; } = "";

	public FilePointProvider(IEnumerable<string> files)
	{
		_files = files.ToList();
	}

	public bool Covers(CityArea area)
	{
		foreach (string f in _files)
		{
			try
			{
				using (PointCloudFile p = PointCloudFile.Open(f))
				{
					if (p.Bounds.Meets(new PointQuery { XMin = area.MinX, XMax = area.MaxX, YMin = area.MinY, YMax = area.MaxY }))
					{
						return true;
					}
				}
			}
			catch (Exception ex) when (ex is IOException || ex is TerraException || ex is InvalidDataException)
			{
			}
		}
		return false;
	}

	/// <summary>True when two coordinate system texts name the same system: the same EPSG number (written EPSG:n or n), else the same text without case and spaces.</summary>
	internal static bool SameCrs(string a, string b)
	{
		string na = Terra.Geodesy.CrsRegistry.NormalizeCode(a), nb = Terra.Geodesy.CrsRegistry.NormalizeCode(b);
		if (na != null && nb != null)
		{
			return string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);
		}
		return string.Equals(string.Concat((a ?? "").Where(c => !char.IsWhiteSpace(c))), string.Concat((b ?? "").Where(c => !char.IsWhiteSpace(c))), StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>The WKT record of a LAS file ("" when it has none).</summary>
	public static string WktOf(PointCloudFile p)
	{
		foreach (LasVlr v in p.Vlrs)
		{
			if (v.UserId == "LASF_Projection" && v.RecordId == 2112)
			{
				return System.Text.Encoding.UTF8.GetString(v.Data).TrimEnd('\0');
			}
		}
		return "";
	}

	public CityPointBatch Fetch(CityArea area, CityFetchOptions options, CancellationToken ct)
	{
		CityPointBatch batch = new CityPointBatch();
		int n = 0;
		string typed = (CrsOverride ?? "").Trim();
		if (typed.Length > 0 && Terra.Geodesy.ModelCrs.TryResolve(typed) == null)
		{
			throw new TerraException(CityCrsMessages.UnknownCrs(typed));
		}
		foreach (string f in _files)
		{
			ct.ThrowIfCancellationRequested();
			options?.Progress?.Invoke("city.step.read", n++, _files.Count);
			using (PointCloudFile p = PointCloudFile.Open(f))
			{
				PointQuery q = new PointQuery
				{
					XMin = area.MinX,
					XMax = area.MaxX,
					YMin = area.MinY,
					YMax = area.MaxY,
					ExcludeWithheld = true
				};
				if (!p.Bounds.Meets(q))
				{
					continue;
				}
				PointSet ps = p.Read(q, ct);
				batch.Points.AddRange(ps);
				string crs = p.Crs;
				if (string.IsNullOrWhiteSpace(crs))
				{
					// a WKT without an EPSG code of its own is still a definition (it is resolved from its parameters)
					crs = WktOf(p);
				}
				if (typed.Length > 0)
				{
					if (!string.IsNullOrWhiteSpace(crs) && !SameCrs(crs, typed) && !batch.Messages.Any(m => m.Code == "W1221"))
					{
						batch.Messages.Add(CityCrsMessages.CrsOverridden(crs, typed));
					}
					crs = typed;
				}
				if (!string.IsNullOrWhiteSpace(batch.Crs) && !string.IsNullOrWhiteSpace(crs) && !string.Equals(batch.Crs, crs, StringComparison.OrdinalIgnoreCase))
				{
					throw new TerraException(CityMessages.BadModelFile("the files use different coordinate systems (" + batch.Crs + " and " + crs + ")"));
				}
				if (string.IsNullOrWhiteSpace(batch.Crs))
				{
					batch.Crs = crs ?? "";
				}
				if (string.IsNullOrWhiteSpace(batch.VerticalCrs))
				{
					batch.VerticalCrs = p.Vertical ?? "";
				}
				batch.Sources.Add(f);
				if (p.HasClassification)
				{
					batch.Classified = true;
				}
			}
		}
		batch.Credit = Credit;
		batch.Licence = Licence;
		return batch;
	}
}

/// <summary>One call from a provider to a finished city: fetch, preflight, build.</summary>
public static class CityRunner
{
	public static CityResult Run(ICityPointProvider provider, CityArea area, CityOptions opt, ICityFootprintProvider footprints, CityRequest template, CancellationToken ct)
	{
		if (provider.NeedsNetwork && !opt.OnlineConsent)
		{
			throw new TerraException(CityMessages.NoPoints("the provider " + provider.Id + " needs the network, which was not allowed"));
		}
		CityFetchOptions fo = new CityFetchOptions
		{
			OnlineConsent = opt.OnlineConsent,
			Progress = delegate(string s, int d, int t)
			{
				template?.Progress?.Invoke(new CityProgress(s, d, t));
			}
		};
		CityPointBatch batch = provider.Fetch(area, fo, ct);
		List<Msg> pre = new List<Msg>(batch.Messages);
		CityCloud cloud = CityPreflight.ToCloud(batch.Points, batch.Crs, batch.VerticalCrs, pre);
		CityRequest req = new CityRequest
		{
			Cloud = cloud,
			Options = opt,
			Name = template?.Name ?? "City",
			Credit = string.IsNullOrEmpty(batch.Credit) ? template?.Credit ?? "" : batch.Credit,
			Licence = string.IsNullOrEmpty(batch.Licence) ? template?.Licence ?? "" : batch.Licence,
			Progress = template?.Progress,
			Cancelled = () => ct.IsCancellationRequested || (template?.Cancelled?.Invoke() ?? false)
		};
		if (footprints != null)
		{
			req.GivenFootprints = footprints.Fetch(area, fo, ct).Select((Polygon p) => ShiftToLocal(p, cloud)).ToList();
		}
		CityResult r = CityBuilder.Build(req);
		r.Messages.InsertRange(0, pre);
		return r;
	}

	/// <summary>Moves an outline from CRS units to the local metres of a cloud.</summary>
	public static Polygon ShiftToLocal(Polygon p, CityCloud c)
	{
		Func<Pt, Pt> f = (Pt q) => new Pt(q.X * c.HorizontalToMetre - c.OriginX, q.Y * c.HorizontalToMetre - c.OriginY);
		Polygon r = new Polygon { Outer = p.Outer.Select(f).ToArray() };
		foreach (Pt[] h in p.Holes)
		{
			r.Holes.Add(h.Select(f).ToArray());
		}
		return r;
	}
}
