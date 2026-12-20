using System;
using System.IO;
using System.Threading;
using Terra.Core;

namespace Terra.IO;

public abstract class ScannedPointCloud : IPointCloudSource, IDisposable
{
	protected delegate bool Sink(double x, double y, double z, int cls, int returnNumber, int numberOfReturns, int intensity);

	private PointCensus? _whole;

	private readonly object _scanLock = new object();

	protected InputFormatOptions Options { get; }

	public string Path { get; }

	public string FormatName { get; protected set; } = "";


	public long PointCount { get; private set; }

	public PointBounds Bounds { get; private set; }

	public string Crs { get; protected set; } = "";


	public string Vertical { get; protected set; } = "";


	public string CrsBasis { get; protected set; } = "";


	public bool HasClassification { get; protected set; }

	public bool HasIntensity { get; protected set; }

	public bool HasRgb { get; protected set; }

	private int Classless
	{
		get
		{
			if (Options.ClasslessAs >= 0)
			{
				return Math.Min(255, Options.ClasslessAs);
			}
			return 0;
		}
	}

	protected ScannedPointCloud(string path, InputFormatOptions? options)
	{
		Path = path;
		Options = options ?? new InputFormatOptions();
	}

	protected abstract void ScanCore(Sink sink, CancellationToken ct);

	protected void Finish()
	{
		try
		{
			_whole = CensusCore(null, default(CancellationToken));
		}
		catch (Exception ex) when (!ReaderGuard.IsPassThrough(ex))
		{
			throw new TerraException(ReaderGuard.Describe(FormatName, Path, ex));
		}
		PointCensus whole = _whole;
		PointCount = whole.Total;
		Bounds = ((whole.Total == 0L) ? default(PointBounds) : new PointBounds(whole.MinX, whole.MaxX, whole.MinY, whole.MaxY, whole.MinZ, whole.MaxZ));
		if (whole.Total == 0L)
		{
			throw new TerraException(PointMessages.E133(System.IO.Path.GetFileName(Path), "the file holds no points"));
		}
	}

	private void Scan(Sink sink, CancellationToken ct)
	{
		Sink sink2 = sink;
		long i = 0L;
		lock (_scanLock)
		{
			ScanCore(delegate(double x, double y, double z, int cls, int rn, int nr, int inten)
			{
				if ((++i & 0xFFF) == 0L)
				{
					ct.ThrowIfCancellationRequested();
				}
				cls = ((!HasClassification) ? Classless : ((cls >= 0) ? ((cls > 255) ? 255 : cls) : 0));
				rn = ((rn >= 0) ? ((rn > 15) ? 15 : rn) : 0);
				nr = ((nr >= 0) ? ((nr > 15) ? 15 : nr) : 0);
				inten = ((inten >= 0) ? ((inten > 65535) ? 65535 : inten) : 0);
				return sink2(x, y, z, cls, rn, nr, inten);
			}, ct);
		}
	}

	public PointSet Read(PointQuery? q = null, CancellationToken ct = default(CancellationToken))
	{
		PointQuery q2 = q;
		return ReaderGuard.Run(FormatName, Path, delegate
		{
			if (q2 == null)
			{
				q2 = new PointQuery();
			}
			PointSet set = new PointSet();
			bool[] want = null;
			if (q2.Classes != null)
			{
				want = new bool[256];
				foreach (int @class in q2.Classes)
				{
					if (@class >= 0 && @class < 256)
					{
						want[@class] = true;
					}
				}
			}
			Scan(delegate(double x, double y, double z, int cls, int rn, int nr, int inten)
			{
				if (set.Count >= q2.MaxPoints)
				{
					return false;
				}
				if (x < q2.XMin || x > q2.XMax || y < q2.YMin || y > q2.YMax)
				{
					return true;
				}
				if (want != null && (cls < 0 || cls > 255 || !want[cls]))
				{
					return true;
				}
				if (q2.Inside != null && !q2.Inside(x, y))
				{
					return true;
				}
				set.Add(x, y, z, (byte)cls, (byte)Math.Max(0, Math.Min(15, rn)), (byte)Math.Max(0, Math.Min(15, nr)), (ushort)Math.Max(0, Math.Min(65535, inten)));
				return true;
			}, ct);
			return set;
		});
	}

	public PointCensus Census(PointQuery? q = null, CancellationToken ct = default(CancellationToken))
	{
		PointQuery q2 = q;
		if (q2 == null && _whole != null)
		{
			return _whole;
		}
		return ReaderGuard.Run(FormatName, Path, () => CensusCore(q2, ct));
	}

	private PointCensus CensusCore(PointQuery? q, CancellationToken ct)
	{
		PointQuery q2 = q;
		PointCensus c = new PointCensus();
		Scan(delegate(double x, double y, double z, int cls, int rn, int nr, int inten)
		{
			if (q2 != null && (x < q2.XMin || x > q2.XMax || y < q2.YMin || y > q2.YMax || (q2.Inside != null && !q2.Inside(x, y))))
			{
				return true;
			}
			c.Total++;
			c.ByClass[cls & 0xFF]++;
			c.ByReturn[rn & 0xF]++;
			if (rn <= 1)
			{
				c.FirstReturns++;
			}
			if (x < c.MinX)
			{
				c.MinX = x;
			}
			if (x > c.MaxX)
			{
				c.MaxX = x;
			}
			if (y < c.MinY)
			{
				c.MinY = y;
			}
			if (y > c.MaxY)
			{
				c.MaxY = y;
			}
			if (z < c.MinZ)
			{
				c.MinZ = z;
			}
			if (z > c.MaxZ)
			{
				c.MaxZ = z;
			}
			return true;
		}, ct);
		if (q2 != null && Compat.IsFinite(q2.XMin) && Compat.IsFinite(q2.XMax) && Compat.IsFinite(q2.YMin) && Compat.IsFinite(q2.YMax))
		{
			c.AreaM2 = (q2.XMax - q2.XMin) * (q2.YMax - q2.YMin);
		}
		else
		{
			c.AreaM2 = ((c.Total == 0L) ? 0.0 : (Math.Max(0.0, c.MaxX - c.MinX) * Math.Max(0.0, c.MaxY - c.MinY)));
		}
		return c;
	}

	public virtual void Dispose()
	{
	}
}
