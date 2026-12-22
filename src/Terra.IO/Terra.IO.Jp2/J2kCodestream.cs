using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;

namespace Terra.IO.Jp2;

/// <summary>Options of a codestream reader.</summary>
public sealed class J2kOptions
{
	/// <summary>Reported while the tile-part index is built (0..1). Called on the thread that opens the file.</summary>
	public Action<double> Progress { get; set; }

	/// <summary>The number of threads for the code-block decoder (default: the number of processors, at most 4).</summary>
	public int Threads { get; set; } = Math.Min(4, Environment.ProcessorCount);

	/// <summary>Where the index of a large file is kept so that the second open is instant; null = the default folder of the user, "" = no cache.</summary>
	public string IndexCacheFolder { get; set; }

	/// <summary>Files smaller than this keep no index cache (rebuilding it is instant); default 32 MB.</summary>
	public long IndexCacheMinBytes { get; set; } = 32L << 20;

	/// <summary>The most memory one read may use for its working arrays (default: what the file size allows, see InflateBudget).</summary>
	public long WorkBytesLimit { get; set; }

	/// <summary>A tile with at most this many code-blocks keeps all its parsed packet headers in memory (and is cached); a larger tile is walked, keeping only the precincts a window needs, with checkpoints so that a window does not walk it from its start (default 400,000 blocks: about 1.6 billion samples).</summary>
	public int RetainAllBlockLimit { get; set; } = 400000;

	/// <summary>A band of a precinct with at least this many code-blocks is parsed with the compact state (3 bytes and two 16-bit tag trees per code-block, only the code-blocks of the window keep their pieces): a file written without precinct sizes has one precinct of tens of millions of code-blocks per resolution. Below it the ordinary state is used. Default 16,384.</summary>
	public int CompactPrecinctBlocks { get; set; } = 16384;

	/// <summary>The most memory (bytes) the compact parse state of one tile may hold at once; the real limit is also at most 64 MB plus 2,048 times the size of the codestream, so that a small damaged file cannot ask for much. Default 1,250 MB.</summary>
	public long IndexStateLimitBytes { get; set; } = 1250L << 20;
}

/// <summary>
/// A JPEG 2000 Part 1 codestream (ISO/IEC 15444-1), read through a seekable stream: only the tile-part index and the headers are read when it is opened; a window of a component, at full or reduced
/// resolution, decodes only the tiles, precincts and code-blocks that it needs. Pure managed code.
/// </summary>
public sealed class J2kCodestream : IDisposable
{
	private sealed class TilePartRef
	{
		public int Tile;
		public long Offset;
		public long Length;
	}

	private readonly Stream _file;
	private readonly long _start;
	private readonly long _end;
	private readonly string _name;
	private readonly J2kOptions _opt;
	private readonly J2kHeaderInfo _siz = new J2kHeaderInfo();
	private readonly HeaderSet _main = new HeaderSet();
	private byte[] _ppmAll;
	private readonly List<byte[]> _ppmByPart = new List<byte[]>();
	private TilePartRef[] _parts = Array.Empty<TilePartRef>();
	private int[][] _tileParts; // per tile: indexes into _parts (file order)
	private readonly Dictionary<int, TileData> _cache = new Dictionary<int, TileData>();
	private readonly List<int> _cacheOrder = new List<int>();
	private readonly object _lock = new object();
	private bool _truncated;

	public int OriginX => _siz.XOsiz;
	public int OriginY => _siz.YOsiz;
	public int Width => _siz.Width;
	public int Height => _siz.Height;
	public int Components => _siz.Components;
	public int TileCount => _siz.TileCount;
	public int TileWidth => _siz.XTsiz;
	public int TileHeight => _siz.YTsiz;
	public int TilePartCount => _parts.Length;
	public int QualityLayers => _main.Layers;
	public int ProgressionOrder => _main.Prog;
	public bool Reversible => _main.Cod != null && _main.Cod.Transform == 1;
	public int DecompositionLevels => _main.Cod.Levels;
	public int CodeBlockStyle => _main.Cod.Style;
	public bool UsesMultipleComponentTransform => _main.Mct == 1;
	public bool Truncated => _truncated;
	public string IndexSource { get; private set; } = "";
	public long CodeBlocksDecoded { get; private set; }
	public long BytesRead { get; private set; }

	/// <summary>The number of packet headers parsed so far (the cost of an index pass, in packets).</summary>
	public long PacketsParsed { get; private set; }

	/// <summary>Seconds spent building checkpoints of large tiles.</summary>
	public double CheckpointSeconds { get; private set; }
	public long CheckpointBytes { get; private set; }

	/// <summary>The most bytes of compact packet-header state (see <see cref="J2kOptions.CompactPrecinctBlocks"/>) that were alive at once in a read.</summary>
	public long IndexStatePeakBytes { get; private set; }

	public int BitDepth(int comp) => _siz.Prec[comp];
	public bool IsSigned(int comp) => _siz.Signed[comp];
	public int SubsamplingX(int comp) => _siz.XR[comp];
	public int SubsamplingY(int comp) => _siz.YR[comp];

	/// <summary>The most decomposition levels that can be dropped on every component (the largest reduction a window read accepts).</summary>
	public int MaxReduction
	{
		get
		{
			int m = int.MaxValue;
			for (int c = 0; c < _siz.Components; c++) m = Math.Min(m, LevelsOf(c));
			return m;
		}
	}

	private int LevelsOf(int c)
	{
		int lv = _main.Coc.TryGetValue(c, out CompCoding cc) ? cc.Levels : _main.Cod.Levels;
		return lv;
	}

	/// <summary>Size of a component at a reduced resolution: ceil(size / 2^reduce) on the component grid.</summary>
	public int ComponentWidth(int comp, int reduce) => Geo.Ceil2(Geo.CeilDiv(_siz.Xsiz, _siz.XR[comp]), reduce) - Geo.Ceil2(Geo.CeilDiv(_siz.XOsiz, _siz.XR[comp]), reduce);

	public int ComponentHeight(int comp, int reduce) => Geo.Ceil2(Geo.CeilDiv(_siz.Ysiz, _siz.YR[comp]), reduce) - Geo.Ceil2(Geo.CeilDiv(_siz.YOsiz, _siz.YR[comp]), reduce);

	public static J2kCodestream Open(Stream s, long start, long end, string name, J2kOptions options = null)
	{
		return new J2kCodestream(s, start, end, name, options ?? new J2kOptions(), true);
	}

	/// <summary>Reads only the main header (no pass over the tile-parts): enough to describe the image, not to decode it.</summary>
	public static J2kCodestream OpenHeader(Stream s, long start, long end, string name)
	{
		return new J2kCodestream(s, start, end, name, new J2kOptions(), false);
	}

	private J2kCodestream(Stream s, long start, long end, string name, J2kOptions opt, bool index)
	{
		_file = s;
		_start = start;
		_end = end;
		_name = name ?? "";
		_opt = opt;
		ParseMainHeader();
		if (index) BuildIndex();
	}

	public void Dispose()
	{
		_cache.Clear();
		_largeCache = null;
	}

	#region main header

	private byte[] ReadAt(long pos, int n)
	{
		_file.Position = pos;
		byte[] b = new byte[n];
		int got = 0;
		while (got < n)
		{
			int k = _file.Read(b, got, n - got);
			if (k <= 0) throw new EndOfStreamException("JPEG 2000: the codestream ends early");
			got += k;
		}
		return b;
	}

	private long _afterMain;

	private void ParseMainHeader()
	{
		long pos = _start;
		if (_end - _start < 4 + 40) throw J2kParse.Bad("codestream too short");
		byte[] soc = ReadAt(pos, 2);
		if (J2kParse.U16(soc, 0) != Mk.SOC) throw J2kParse.Bad("no SOC marker");
		pos += 2;
		byte[] m = ReadAt(pos, 4);
		if (J2kParse.U16(m, 0) != Mk.SIZ) throw J2kParse.Bad("SIZ must follow SOC");
		int lsiz = J2kParse.U16(m, 2);
		if (lsiz < 41 || lsiz > 41 + 3 * 16384) throw J2kParse.Bad("SIZ length out of range");
		byte[] siz = ReadAt(pos + 4, lsiz - 2);
		pos += 2 + lsiz;
		_siz.Rsiz = J2kParse.U16(siz, 0);
		if ((_siz.Rsiz & 0x4000) != 0) throw new NotSupportedException("High-Throughput JPEG 2000 (HTJ2K) is not supported");
		long xsiz = J2kParse.U32(siz, 2), ysiz = J2kParse.U32(siz, 6), xo = J2kParse.U32(siz, 10), yo = J2kParse.U32(siz, 14);
		long xt = J2kParse.U32(siz, 18), yt = J2kParse.U32(siz, 22), xto = J2kParse.U32(siz, 26), yto = J2kParse.U32(siz, 30);
		int csiz = J2kParse.U16(siz, 34);
		if (csiz < 1 || csiz > 16384 || lsiz != 38 + 3 * csiz) throw J2kParse.Bad("bad SIZ (component count)");
		if (xsiz > (1L << 30) || ysiz > (1L << 30) || xo >= xsiz || yo >= ysiz || xt < 1 || yt < 1 || xt > (1L << 30) || yt > (1L << 30)) throw J2kParse.Bad("bad SIZ (image or tile size)");
		if (xto > xo || yto > yo || xto + xt <= xo || yto + yt <= yo) throw J2kParse.Bad("bad SIZ (tile origin)");
		_siz.Xsiz = (int)xsiz; _siz.Ysiz = (int)ysiz; _siz.XOsiz = (int)xo; _siz.YOsiz = (int)yo;
		_siz.XTsiz = (int)xt; _siz.YTsiz = (int)yt; _siz.XTOsiz = (int)xto; _siz.YTOsiz = (int)yto;
		_siz.Components = csiz;
		_siz.Prec = new int[csiz]; _siz.Signed = new bool[csiz]; _siz.XR = new int[csiz]; _siz.YR = new int[csiz];
		for (int i = 0; i < csiz; i++)
		{
			int ss = siz[36 + 3 * i];
			_siz.Signed[i] = (ss & 0x80) != 0;
			_siz.Prec[i] = (ss & 0x7F) + 1;
			_siz.XR[i] = siz[37 + 3 * i];
			_siz.YR[i] = siz[38 + 3 * i];
			if (_siz.XR[i] == 0 || _siz.YR[i] == 0) throw J2kParse.Bad("bad SIZ (component subsampling)");
			if (_siz.Prec[i] > 31) throw new NotSupportedException("JPEG 2000: samples of more than 31 bits are not supported");
		}
		long tx = (xsiz - xto + xt - 1) / xt, ty = (ysiz - yto + yt - 1) / yt;
		if (tx * ty > 65535) throw J2kParse.Bad("more than 65,535 tiles");
		_siz.TilesX = (int)tx;
		_siz.TilesY = (int)ty;
		// a file cannot hold more samples than its size allows (flat images compress by a very large factor, never by more than ~2^24)
		double cells = (double)(xsiz - xo) * (ysiz - yo) * csiz;
		double allowed = Math.Max(1.0e9, (double)(_end - _start) * 16777216.0);
		if (cells > allowed) throw new InflateLimitException("JPEG 2000: the image size (" + (xsiz - xo).ToString(System.Globalization.CultureInfo.InvariantCulture) + " x " + (ysiz - yo).ToString(System.Globalization.CultureInfo.InvariantCulture) + ") is impossible for a file of " + (_end - _start).ToString(System.Globalization.CultureInfo.InvariantCulture) + " bytes; the size fields are wrong");
		SortedDictionary<int, byte[]> ppm = new SortedDictionary<int, byte[]>();
		while (true)
		{
			byte[] mm = ReadAt(pos, 2);
			int marker = J2kParse.U16(mm, 0);
			if (marker == Mk.SOT) break;
			if ((marker & 0xFF00) != 0xFF00) throw J2kParse.Bad("bad marker in the main header");
			byte[] lb = ReadAt(pos + 2, 2);
			int len = J2kParse.U16(lb, 0);
			if (len < 2) throw J2kParse.Bad("marker length");
			byte[] seg = len > 2 ? ReadAt(pos + 4, len - 2) : Array.Empty<byte>();
			pos += 2 + len;
			if (marker == Mk.CAP) throw new NotSupportedException("High-Throughput JPEG 2000 (CAP marker) is not supported");
			if (marker == Mk.PPM)
			{
				if (seg.Length < 1) throw J2kParse.Bad("PPM marker");
				ppm[seg[0]] = seg.Skip(1).ToArray();
			}
			else
			{
				J2kParse.Apply(_main, marker, seg, csiz);
			}
		}
		if (!_main.HasCod || _main.Qcd == null) throw J2kParse.Bad("missing COD or QCD in the main header");
		_afterMain = pos;
		if (ppm.Count > 0)
		{
			MemoryStream ms = new MemoryStream();
			foreach (KeyValuePair<int, byte[]> kv in ppm) ms.Write(kv.Value, 0, kv.Value.Length);
			_ppmAll = ms.ToArray();
		}
	}

	#endregion

	#region tile-part index

	private void BuildIndex()
	{
		string cacheFile = TileIndexCache.PathFor(_file, _start, _end, _opt.IndexCacheFolder, _opt.IndexCacheMinBytes);
		_indexPath = cacheFile;
		if (cacheFile != null && TileIndexCache.TryLoad(cacheFile, _end - _start, out List<(int tile, long off, long len, bool trunc)> cached))
		{
			_parts = cached.Select(c => new TilePartRef { Tile = c.tile, Offset = c.off, Length = c.len }).ToArray();
			_truncated = cached.Count > 0 && cached[0].trunc;
			IndexSource = "cache";
		}
		else
		{
			ScanTileParts();
			IndexSource = "scan";
			if (cacheFile != null && _parts.Length >= 2)
			{
				TileIndexCache.Save(cacheFile, _end - _start, _parts.Select(p => (p.Tile, p.Offset, p.Length)).ToList(), _truncated);
			}
		}
		GroupTileParts();
		if (_ppmAll != null) SplitPpm();
	}

	private void ScanTileParts()
	{
		List<TilePartRef> list = new List<TilePartRef>();
		long pos = _afterMain;
		long total = Math.Max(1, _end - _start);
		int n = 0;
		Action<double> progress = _opt.Progress;
		byte[] buf = new byte[12];
		while (pos + 12 <= _end)
		{
			_file.Position = pos;
			int got = 0;
			while (got < 12)
			{
				int k = _file.Read(buf, got, 12 - got);
				if (k <= 0) break;
				got += k;
			}
			if (got < 12) { _truncated = true; break; }
			int marker = J2kParse.U16(buf, 0);
			if (marker == Mk.EOC) break;
			if (marker != Mk.SOT) { _truncated = true; break; }
			int tile = J2kParse.U16(buf, 4);
			long psot = J2kParse.U32(buf, 6);
			if (tile >= _siz.TileCount) throw J2kParse.Bad("tile index out of range");
			long len = psot == 0 ? _end - pos : psot;
			if (len < 14) throw J2kParse.Bad("tile-part length");
			if (pos + len > _end)
			{
				len = _end - pos;
				_truncated = true;
			}
			if (psot == 0 && len >= 2)
			{
				// the last tile-part runs to the end of the codestream; a trailing EOC marker is not part of its data
				byte[] tail = ReadAt(_end - 2, 2);
				if (J2kParse.U16(tail, 0) == Mk.EOC) len -= 2;
			}
			list.Add(new TilePartRef { Tile = tile, Offset = pos, Length = len });
			pos += len;
			if ((++n & 0x3FF) == 0)
			{
				Cancel.Poll();
				progress?.Invoke(Math.Min(1.0, (double)(pos - _start) / total));
			}
		}
		progress?.Invoke(1.0);
		_parts = list.ToArray();
	}

	private void GroupTileParts()
	{
		int nt = _siz.TileCount;
		int[] count = new int[nt];
		foreach (TilePartRef p in _parts)
		{
			if (p.Tile >= nt) throw J2kParse.Bad("tile index out of range");
			count[p.Tile]++;
		}
		_tileParts = new int[nt][];
		for (int t = 0; t < nt; t++) _tileParts[t] = count[t] == 0 ? Array.Empty<int>() : new int[count[t]];
		int[] fill = new int[nt];
		for (int i = 0; i < _parts.Length; i++)
		{
			int t = _parts[i].Tile;
			_tileParts[t][fill[t]++] = i;
		}
	}

	private void SplitPpm()
	{
		// the packed packet headers of the tile-parts, in the order of the tile-parts in the file: Nppm (4 bytes) then Nppm bytes
		int pos = 0;
		for (int i = 0; i < _parts.Length; i++)
		{
			if (pos + 4 > _ppmAll.Length) { _ppmByPart.Add(Array.Empty<byte>()); continue; }
			int n = (int)J2kParse.U32(_ppmAll, pos);
			pos += 4;
			n = Math.Max(0, Math.Min(n, _ppmAll.Length - pos));
			byte[] chunk = new byte[n];
			Array.Copy(_ppmAll, pos, chunk, 0, n);
			_ppmByPart.Add(chunk);
			pos += n;
		}
	}

	#endregion

	#region tiles

	private TileData PrepareTile(int tile, InflateBudget budget)
	{
		int[] partIdx = _tileParts[tile];
		BodyStream body = new BodyStream(_file);
		HeaderSet th = new HeaderSet();
		MemoryStream ppt = null;
		SortedDictionary<int, byte[]> pptParts = null;
		List<byte[]> ppmChunks = new List<byte[]>();
		bool first = true;
		foreach (int pi in partIdx)
		{
			TilePartRef part = _parts[pi];
			long pos = part.Offset + 12;
			long end = part.Offset + part.Length;
			bool sod = false;
			while (pos + 2 <= end)
			{
				int marker = J2kParse.U16(ReadAt(pos, 2), 0);
				if (marker == Mk.SOD) { pos += 2; sod = true; break; }
				if ((marker & 0xFF00) != 0xFF00 || pos + 4 > end) throw J2kParse.Bad("bad marker in a tile-part header");
				int len = J2kParse.U16(ReadAt(pos + 2, 2), 0);
				if (len < 2 || pos + 2 + len > end) throw J2kParse.Bad("tile-part header marker length");
				if (marker == Mk.PPT)
				{
					byte[] seg = ReadAt(pos + 4, len - 2);
					if (pptParts == null) pptParts = new SortedDictionary<int, byte[]>();
					pptParts[seg[0]] = seg.Skip(1).ToArray();
				}
				else if (marker == Mk.PLT || marker == Mk.COM || marker == Mk.TLM || marker == Mk.PLM || marker == Mk.CRG)
				{
				}
				else if (first || marker == Mk.POC)
				{
					byte[] seg = ReadAt(pos + 4, len - 2);
					J2kParse.Apply(th, marker, seg, _siz.Components);
				}
				pos += 2 + len;
			}
			if (!sod) throw J2kParse.Bad("tile-part without SOD");
			body.AddPart(pos, Math.Max(0, end - pos));
			if (_ppmAll != null) ppmChunks.Add(_ppmByPart[pi]);
			first = false;
		}
		TileGeom geom = TileGeom.Build(_siz, _main, th, tile, budget);
		TileData td = new TileData { Geom = geom, Body = body, CompactMin = Math.Max(1, _opt.CompactPrecinctBlocks), StateLimit = Math.Min(Math.Max(1L << 20, _opt.IndexStateLimitBytes), (64L << 20) + 2048L * Math.Max(1, _end - _start)), OnProgress = _opt.Progress };
		if (pptParts != null)
		{
			MemoryStream ms = new MemoryStream();
			foreach (KeyValuePair<int, byte[]> kv in pptParts) ms.Write(kv.Value, 0, kv.Value.Length);
			td.PackedHeaders = ms.ToArray();
		}
		else if (_ppmAll != null)
		{
			MemoryStream ms = new MemoryStream();
			foreach (byte[] c in ppmChunks) ms.Write(c, 0, c.Length);
			td.PackedHeaders = ms.ToArray();
		}
		return td;
	}

	private TileData LoadTile(int tile, int rLimit, Func<TileGeom, Func<int, int, int, bool>> needFactory, InflateBudget budget, bool retainAllWanted)
	{
		TileData td = PrepareTile(tile, budget);
		td.RetainAll = retainAllWanted;
		if (!retainAllWanted) td.Need = needFactory(td.Geom);
		td.Parse(rLimit, budget);
		IndexStatePeakBytes = Math.Max(IndexStatePeakBytes, td.StatePeak);
		if (td.Truncated) _truncated = true;
		return td;
	}

	private static long PrecinctCount(TileGeom g)
	{
		long n = 0;
		foreach (TileComp tc in g.Comps) foreach (ResGeom rg in tc.Res) n += (long)rg.Pw * rg.Ph;
		return n;
	}

	/// <summary>The number of code-blocks of a tile (an estimate from its area), which is what a tile that is kept in memory costs.</summary>
	private static long BlockEstimate(TileGeom g)
	{
		long n = 0;
		foreach (TileComp tc in g.Comps)
		{
			long cb = 1L << Math.Min(20, tc.Cc.Xcb + tc.Cc.Ycb);
			long area = (long)(tc.X1 - tc.X0) * (tc.Y1 - tc.Y0);
			n += area / cb + PrecinctCount(g) * 3 + 1;
		}
		return n;
	}

	#endregion

	#region decoding

	/// <summary>
	/// Decodes a window of one component at a reduced resolution (0 = full). The window is in samples of that reduced component grid, counted from the origin of the component; the result holds
	/// signed or unsigned samples (the level shift of unsigned components is applied) row by row.
	/// </summary>
	public int[] Decode(int comp, int x0, int y0, int w, int h, int reduce)
	{
		lock (_lock)
		{
			return DecodeCore(comp, x0, y0, w, h, reduce);
		}
	}

	private int[] DecodeCore(int comp, int x0, int y0, int w, int h, int reduce)
	{
		if (comp < 0 || comp >= _siz.Components) throw new ArgumentOutOfRangeException(nameof(comp));
		if (reduce < 0 || reduce > MaxReduction) throw new ArgumentOutOfRangeException(nameof(reduce), "the codestream has " + MaxReduction + " decomposition levels on its components; a reduction of " + reduce + " is not possible");
		if (x0 < 0 || y0 < 0 || w < 0 || h < 0 || (long)x0 + w > ComponentWidth(comp, reduce) || (long)y0 + h > ComponentHeight(comp, reduce))
		{
			throw new ArgumentOutOfRangeException(nameof(x0), "the window is outside the image");
		}
		long cellsOut = (long)w * h;
		if (cellsOut > int.MaxValue) throw new InflateLimitException("JPEG 2000: the window has more than 2 billion samples");
		long fileBytes = Math.Max(_end - _start, 4L << 20);
		InflateBudget budget = new InflateBudget(_opt.WorkBytesLimit > 0 ? Math.Max(1, (_opt.WorkBytesLimit - InflateBudget.SlackBytes) / InflateBudget.MaxRatio) : fileBytes, _name);
		budget.Take(cellsOut * 4, "the output window");
		int[] result = new int[cellsOut];
		if (cellsOut == 0) return result;
		// the window on the reduced component grid in absolute coordinates
		int ox = Geo.Ceil2(Geo.CeilDiv(_siz.XOsiz, _siz.XR[comp]), reduce);
		int oy = Geo.Ceil2(Geo.CeilDiv(_siz.YOsiz, _siz.YR[comp]), reduce);
		Rect win = Rect.Of(ox + x0, oy + y0, ox + x0 + w, oy + y0 + h);
		// tile columns and rows that intersect the window
		List<int> cols = new List<int>(), rows = new List<int>();
		for (int tx = 0; tx < _siz.TilesX; tx++)
		{
			long tx0 = Math.Max(_siz.XTOsiz + (long)tx * _siz.XTsiz, _siz.XOsiz), tx1 = Math.Min(_siz.XTOsiz + (long)(tx + 1) * _siz.XTsiz, _siz.Xsiz);
			int a = Geo.Ceil2(Geo.CeilDiv(tx0, _siz.XR[comp]), reduce), b = Geo.Ceil2(Geo.CeilDiv(tx1, _siz.XR[comp]), reduce);
			if (b > win.X0 && a < win.X1) cols.Add(tx);
		}
		for (int ty = 0; ty < _siz.TilesY; ty++)
		{
			long ty0 = Math.Max(_siz.YTOsiz + (long)ty * _siz.YTsiz, _siz.YOsiz), ty1 = Math.Min(_siz.YTOsiz + (long)(ty + 1) * _siz.YTsiz, _siz.Ysiz);
			int a = Geo.Ceil2(Geo.CeilDiv(ty0, _siz.YR[comp]), reduce), b = Geo.Ceil2(Geo.CeilDiv(ty1, _siz.YR[comp]), reduce);
			if (b > win.Y0 && a < win.Y1) rows.Add(ty);
		}
		RegionDecoder rd = new RegionDecoder(_file, budget, _opt.Threads);
		foreach (int ty in rows)
		{
			foreach (int tx in cols)
			{
				Cancel.Poll();
				int tile = ty * _siz.TilesX + tx;
				if (_tileParts[tile].Length == 0) continue; // a missing tile reads as zero (mid-grey for unsigned data): the file is damaged
				DecodeTile(rd, budget, tile, comp, reduce, win, ox, oy, w, result);
			}
		}
		CodeBlocksDecoded += rd.CodeBlocksDecoded;
		BytesRead += rd.BytesRead;
		return result;
	}

	private void DecodeTile(RegionDecoder rd, InflateBudget budget, int tile, int comp, int reduce, Rect win, int ox, int oy, int outW, int[] result)
	{
		// which components must be reconstructed: with the component transform the first three together
		TileData td = null;
		_cache.TryGetValue(tile, out td);
		bool needAllThree = false;
		int rNeeded = 0;
		// geometry of the tile (needs the tile header: parse lazily through LoadTile)
		TileGeom g0 = td?.Geom;
		if (g0 == null)
		{
			g0 = PeekGeometry(tile, budget);
		}
		needAllThree = g0.Mct == 1 && g0.Comps.Length >= 3 && comp < 3;
		int[] comps = needAllThree ? new[] { 0, 1, 2 } : new[] { comp };
		Rect[][] needs = new Rect[comps.Length][];
		Rect[] outs = new Rect[comps.Length];
		for (int i = 0; i < comps.Length; i++)
		{
			int c = comps[i];
			TileComp tc = g0.Comps[c];
			if (reduce > tc.Cc.Levels) throw new NotSupportedException("JPEG 2000: a tile has fewer decomposition levels than the reduction asks for");
			// each component's window: the same reduced grid window of its own subsampled grid
			Rect wc = c == comp ? win : MapWindow(win, comp, c, reduce);
			needs[i] = RegionDecoder.NeedRects(tc, reduce, wc, out outs[i]);
			rNeeded = Math.Max(rNeeded, tc.Cc.Levels - reduce + 1);
		}
		bool small = BlockEstimate(g0) <= _opt.RetainAllBlockLimit;
		if (td == null || td.ParsedResolutions < rNeeded)
		{
			if (small)
			{
				td = LoadTile(tile, rNeeded, null, budget, true);
				AddToCache(tile, td);
			}
			else
			{
				td = LargeTileFor(tile, g0, comps, needs, rNeeded, budget);
			}
		}
		int[][] ints = new int[comps.Length][];
		float[][] floats = new float[comps.Length][];
		for (int i = 0; i < comps.Length; i++)
		{
			rd.ReconstructComp(td, td.Geom.Comps[comps[i]], reduce, needs[i], outs[i], out ints[i], out floats[i]);
		}
		if (needAllThree)
		{
			ApplyMct(td.Geom, ints, floats, outs);
		}
		int idx = Array.IndexOf(comps, comp);
		Rect o = outs[idx];
		if (o.Empty) return;
		int prec = _siz.Prec[comp];
		bool sgn = _siz.Signed[comp];
		int shift = sgn ? 0 : 1 << (prec - 1);
		int lo = sgn ? -(1 << (prec - 1)) : 0;
		int hi = sgn ? (1 << (prec - 1)) - 1 : (int)((1L << prec) - 1);
		int[] si = ints[idx];
		float[] sf = floats[idx];
		for (int y = o.Y0; y < o.Y1; y++)
		{
			long dst = (long)(y - win.Y0) * outW + (o.X0 - win.X0);
			long src = (long)(y - o.Y0) * o.W;
			for (int x = 0; x < o.W; x++)
			{
				long v = si != null ? si[src + x] : (long)Math.Round(sf[src + x]);
				v += shift;
				result[dst + x] = v < lo ? lo : (v > hi ? hi : (int)v);
			}
		}
	}

	private static Rect MapWindow(Rect win, int fromComp, int toComp, int reduce) => win; // components with the component transform share one grid

	private TileGeom PeekGeometry(int tile, InflateBudget budget)
	{
		return LoadTileHeaderOnly(tile, budget).Geom;
	}

	private TileData LoadTileHeaderOnly(int tile, InflateBudget budget)
	{
		int[] partIdx = _tileParts[tile];
		HeaderSet th = new HeaderSet();
		TilePartRef part = _parts[partIdx[0]];
		long pos = part.Offset + 12;
		long end = part.Offset + part.Length;
		while (pos + 2 <= end)
		{
			int marker = J2kParse.U16(ReadAt(pos, 2), 0);
			if (marker == Mk.SOD) break;
			if ((marker & 0xFF00) != 0xFF00 || pos + 4 > end) throw J2kParse.Bad("bad marker in a tile-part header");
			int len = J2kParse.U16(ReadAt(pos + 2, 2), 0);
			if (len < 2 || pos + 2 + len > end) throw J2kParse.Bad("tile-part header marker length");
			if (marker != Mk.PPT && marker != Mk.PLT && marker != Mk.COM && marker != Mk.TLM && marker != Mk.PLM && marker != Mk.CRG)
			{
				J2kParse.Apply(th, marker, ReadAt(pos + 4, len - 2), _siz.Components);
			}
			pos += 2 + len;
		}
		// POC markers of later tile-parts also count
		for (int k = 1; k < partIdx.Length; k++)
		{
			TilePartRef p2 = _parts[partIdx[k]];
			long q = p2.Offset + 12, e2 = p2.Offset + p2.Length;
			while (q + 2 <= e2)
			{
				int marker = J2kParse.U16(ReadAt(q, 2), 0);
				if (marker == Mk.SOD) break;
				int len = J2kParse.U16(ReadAt(q + 2, 2), 0);
				if (len < 2) break;
				if (marker == Mk.POC) J2kParse.Apply(th, marker, ReadAt(q + 4, len - 2), _siz.Components);
				q += 2 + len;
			}
		}
		return new TileData { Geom = TileGeom.Build(_siz, _main, th, tile, budget) };
	}

	private readonly Dictionary<int, TileData.Checkpoints> _checkpoints = new Dictionary<int, TileData.Checkpoints>();

	private sealed class LargeCacheEntry
	{
		public int Tile;
		public int[] Comps;
		public Rect[][] Needs;
		public TileData Td;
	}

	private LargeCacheEntry _largeCache;

	/// <summary>How many reads of a tile too large to keep were served from the code-blocks that an earlier read had kept (a window inside an earlier window needs no walk of the packet headers).</summary>
	public int LargeTileCacheHits { get; private set; }

	private static Action<double> Scaled(Action<double> inner, double lo, double hi) => f => inner(lo + (hi - lo) * Math.Max(0.0, Math.Min(1.0, f)));

	private static bool Contains(Rect outer, Rect inner) => !outer.Empty && outer.X0 <= inner.X0 && outer.Y0 <= inner.Y0 && outer.X1 >= inner.X1 && outer.Y1 >= inner.Y1;

	/// <summary>
	/// The kept code-blocks of the last read of a tile that is walked: a later window whose rectangles at every resolution lie inside the rectangles of that read (the estimate, the preview, the build and the
	/// strips of one area all read the same area) is served from them without a second walk, which for a file with one huge precinct per resolution is the whole cost of a read.
	/// </summary>
	private TileData LargeTileFor(int tile, TileGeom g0, int[] comps, Rect[][] needs, int rNeeded, InflateBudget budget)
	{
		if (CoveredBy(_largeCache, tile, comps, needs))
		{
			LargeTileCacheHits++;
			return _largeCache.Td;
		}
		_largeCache = null;
		string key = SharedKey(tile);
		if (key != null)
		{
			LargeCacheEntry shared = null;
			lock (SharedLarge)
			{
				foreach (KeyValuePair<string, LargeCacheEntry> kv in SharedLarge)
				{
					if (kv.Key == key) shared = kv.Value;
				}
			}
			if (CoveredBy(shared, tile, comps, needs))
			{
				// another reader of the same file (the audit, the estimate, the preview and the build each open the raster) walked these headers a moment ago
				_largeCache = shared;
				LargeTileCacheHits++;
				return shared.Td;
			}
		}
		TileData td = LoadLargeTile(tile, g0, comps, needs, rNeeded, budget);
		if (!td.Truncated)
		{
			_largeCache = new LargeCacheEntry { Tile = tile, Comps = comps, Needs = needs, Td = td };
			if (key != null)
			{
				lock (SharedLarge)
				{
					SharedLarge.RemoveAll(kv => kv.Key == key);
					SharedLarge.Add(new KeyValuePair<string, LargeCacheEntry>(key, _largeCache));
					while (SharedLarge.Count > 2) SharedLarge.RemoveAt(0);
				}
			}
		}
		return td;
	}

	private static bool CoveredBy(LargeCacheEntry c, int tile, int[] comps, Rect[][] needs)
	{
		if (c == null || c.Tile != tile || !c.Comps.SequenceEqual(comps)) return false;
		for (int i = 0; i < comps.Length; i++)
		{
			for (int r = 0; r < needs[i].Length; r++)
			{
				if (needs[i][r].Empty) continue;
				if (r >= c.Needs[i].Length || !Contains(c.Needs[i][r], needs[i][r])) return false;
			}
		}
		return true;
	}

	private static readonly List<KeyValuePair<string, LargeCacheEntry>> SharedLarge = new List<KeyValuePair<string, LargeCacheEntry>>();

	/// <summary>Forgets what readers of files kept for each other (the kept code-blocks of the last large tiles); the readers keep their own.</summary>
	public static void ClearSharedCaches()
	{
		lock (SharedLarge)
		{
			SharedLarge.Clear();
		}
	}

	/// <summary>What identifies a large tile of a file on disk for another reader of the same file: the path, size and time of the file, the tile and the options that change what is parsed; null for a stream that is not a file.</summary>
	private string SharedKey(int tile)
	{
		if (!(_file is FileStream fs)) return null;
		try
		{
			return fs.Name + "|" + fs.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + File.GetLastWriteTimeUtc(fs.Name).Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + _start + "|" + tile + "|" + _opt.CompactPrecinctBlocks + "|" + _opt.RetainAllBlockLimit;
		}
		catch (IOException) { return null; }
		catch (UnauthorizedAccessException) { return null; }
	}
	private string _indexPath;

	private static bool PrecinctNeeded(ResGeom rg, int p, Rect nr)
	{
		int pi = p % rg.Pw, pj = p / rg.Pw;
		long px0 = ((long)(rg.X0 >> rg.PPx) + pi) << rg.PPx, py0 = ((long)(rg.Y0 >> rg.PPy) + pj) << rg.PPy;
		long px1 = px0 + (1L << rg.PPx), py1 = py0 + (1L << rg.PPy);
		return px1 > nr.X0 - 1 && px0 < nr.X1 + 1 && py1 > nr.Y0 - 1 && py0 < nr.Y1 + 1;
	}

	/// <summary>A tile too large to keep in memory: its packet headers are walked, keeping only the precincts the window needs; an RPCL tile whose components share one precinct grid gets checkpoints (the walk up to the precincts of the window, kept in a cache file) so that later windows jump to their precincts.</summary>
	private TileData LoadLargeTile(int tile, TileGeom g0, int[] comps, Rect[][] needs, int rNeeded, InflateBudget budget)
	{
		if (g0.Poc.Length != 0 || g0.Prog < 2)
		{
			throw new InflateLimitException("JPEG 2000: this tile has about " + BlockEstimate(g0).ToString(System.Globalization.CultureInfo.InvariantCulture) + " code-blocks in a progression order (layers or resolutions outermost, or progression changes) that cannot be walked with bounded memory; the file must be tiled more finely or use a position-ordered progression");
		}
		TileData td = PrepareTile(tile, budget);
		bool willWalk = false;
		td.NeedRect = (c, r) =>
		{
			for (int i = 0; i < comps.Length; i++)
			{
				if (comps[i] == c) return r < needs[i].Length ? needs[i][r] : default(Rect);
			}
			return default(Rect);
		};
		long[] bases = td.UniformBase();
		if (bases != null)
		{
			int nc = g0.Comps.Length;
			List<long> ranks = new List<long>();
			for (int i = 0; i < comps.Length; i++)
			{
				TileComp tc = g0.Comps[comps[i]];
				for (int r = 0; r < needs[i].Length && r < tc.Res.Length; r++)
				{
					Rect nr = needs[i][r];
					if (nr.Empty) continue;
					ResGeom rg = tc.Res[r];
					int pi0 = (int)Math.Max(0, (((long)nr.X0 - 1) >> rg.PPx) - (rg.X0 >> rg.PPx));
					int pi1 = (int)Math.Min(rg.Pw - 1, (((long)nr.X1) >> rg.PPx) - (rg.X0 >> rg.PPx));
					int pj0 = (int)Math.Max(0, (((long)nr.Y0 - 1) >> rg.PPy) - (rg.Y0 >> rg.PPy));
					int pj1 = (int)Math.Min(rg.Ph - 1, (((long)nr.Y1) >> rg.PPy) - (rg.Y0 >> rg.PPy));
					for (int pj = pj0; pj <= pj1; pj++)
						for (int pi = pi0; pi <= pi1; pi++)
						{
							int p = pj * rg.Pw + pi;
							if (PrecinctNeeded(rg, p, nr)) ranks.Add(bases[r] + (long)p * nc + comps[i]);
						}
				}
			}
			ranks.Sort();
			long maxRank = ranks.Count > 0 ? ranks[ranks.Count - 1] : 0;
			_checkpoints.TryGetValue(tile, out TileData.Checkpoints ck);
			if (ck == null)
			{
				ck = TileIndexCache.TryLoadCheckpoints(_indexPath, tile);
				if (ck != null && ck.Visits != bases[bases.Length - 1]) ck = null;
			}
			bool covered = ck != null && (ck.Complete || (long)(ck.Body.Length - 1) * ck.Every >= maxRank);
			willWalk = !covered && maxRank >= (ck != null ? ck.Every : TileData.ChooseEvery(bases[bases.Length - 1]));
			Action<double> report = _opt.Progress;
			// one line of progress that never goes back: the walk up to the precincts of the window takes the first 92 %, the reading of those precincts the rest (all of it when the checkpoints are already known)
			Action<double> walkReport = report == null ? null : Scaled(report, 0.0, 0.92);
			Action<double> readReport = report == null ? null : (willWalk ? Scaled(report, 0.92, 1.0) : report);
			td.OnProgress = readReport;
			if (willWalk)
			{
				System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
				TileData walker = PrepareTile(tile, budget);
				walker.NeedRect = td.NeedRect;
				walker.OnProgress = walkReport;
				try
				{
					ck = walker.ExtendCheckpoints(bases, ck, maxRank, budget, walkReport);
				}
				catch (OperationCanceledException)
				{
					// Esc or Cancel: what the walk had passed is kept, so that the next reading goes on from there instead of from the start
					if (walker.Partial != null && walker.Partial.Body.Length > (ck == null ? 0 : ck.Body.Length))
					{
						_checkpoints[tile] = walker.Partial;
						TileIndexCache.SaveCheckpoints(_indexPath, tile, walker.Partial);
					}
					throw;
				}
				CheckpointSeconds += sw.Elapsed.TotalSeconds;
				CheckpointBytes += walker.Body.Position;
				PacketsParsed += walker.PacketCount;
				if (walker.Truncated) _truncated = true;
				TileIndexCache.SaveCheckpoints(_indexPath, tile, ck);
				IndexStatePeakBytes = Math.Max(IndexStatePeakBytes, walker.StatePeak);
				td = PrepareTile(tile, budget);
				td.NeedRect = walker.NeedRect;
				td.OnProgress = readReport;
			}
			if (ck != null) _checkpoints[tile] = ck;
			td.ParseRanks(bases, ranks, ck, budget);
			IndexStatePeakBytes = Math.Max(IndexStatePeakBytes, td.StatePeak);
			if (td.Truncated) _truncated = true;
			return td;
		}
		td.Need = (c, r, p) =>
		{
			for (int i = 0; i < comps.Length; i++)
			{
				if (comps[i] != c) continue;
				if (r >= needs[i].Length) return false;
				Rect nr = needs[i][r];
				return !nr.Empty && PrecinctNeeded(g0.Comps[c].Res[r], p, nr);
			}
			return false;
		};
		td.Parse(rNeeded, budget);
		IndexStatePeakBytes = Math.Max(IndexStatePeakBytes, td.StatePeak);
		if (td.Truncated) _truncated = true;
		return td;
	}

	private void AddToCache(int tile, TileData td)
	{
		if (td.BlockCount > 600000) return;
		_cache[tile] = td;
		_cacheOrder.Remove(tile);
		_cacheOrder.Add(tile);
		long blocks = 0;
		foreach (int t in _cacheOrder) blocks += _cache[t].BlockCount;
		while (_cacheOrder.Count > 1 && (_cacheOrder.Count > 6 || blocks > 1000000))
		{
			int old = _cacheOrder[0];
			blocks -= _cache[old].BlockCount;
			_cacheOrder.RemoveAt(0);
			_cache.Remove(old);
		}
	}

	private static void ApplyMct(TileGeom g, int[][] ints, float[][] floats, Rect[] outs)
	{
		if (outs[0].W != outs[1].W || outs[0].W != outs[2].W || outs[0].H != outs[1].H || outs[0].H != outs[2].H)
		{
			throw new NotSupportedException("JPEG 2000: the components of a component transform have different sizes");
		}
		int n = outs[0].W * outs[0].H;
		if (ints[0] != null && ints[1] != null && ints[2] != null)
		{
			int[] a = ints[0], b = ints[1], c = ints[2];
			for (int i = 0; i < n; i++)
			{
				int gch = a[i] - ((c[i] + b[i]) >> 2);
				int r = c[i] + gch;
				int bl = b[i] + gch;
				a[i] = r;
				b[i] = gch;
				c[i] = bl;
			}
		}
		else if (floats[0] != null && floats[1] != null && floats[2] != null)
		{
			float[] a = floats[0], b = floats[1], c = floats[2];
			for (int i = 0; i < n; i++)
			{
				float y = a[i], cb = b[i], cr = c[i];
				a[i] = y + 1.402f * cr;
				b[i] = y - 0.34413f * cb - 0.71414f * cr;
				c[i] = y + 1.772f * cb;
			}
		}
		else
		{
			throw new NotSupportedException("JPEG 2000: a component transform over components with different wavelet transforms is not supported");
		}
	}

	#endregion
}
