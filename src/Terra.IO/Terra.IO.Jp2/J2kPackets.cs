using System;
using System.Collections.Generic;
using System.IO;
using Terra.Core;

namespace Terra.IO.Jp2;

/// <summary>The SIZ marker of a codestream.</summary>
internal sealed class J2kHeaderInfo
{
	public int Rsiz;
	public int Xsiz, Ysiz, XOsiz, YOsiz, XTsiz, YTsiz, XTOsiz, YTOsiz;
	public int Components;
	public int[] Prec = Array.Empty<int>();
	public bool[] Signed = Array.Empty<bool>();
	public int[] XR = Array.Empty<int>();
	public int[] YR = Array.Empty<int>();
	public int TilesX, TilesY;

	public int Width => Xsiz - XOsiz;
	public int Height => Ysiz - YOsiz;
	public int TileCount => TilesX * TilesY;
}

internal struct PacketId
{
	public int L, R, C, P;
}

/// <summary>
/// The tile body as one logical byte stream over the tile-part bodies of a file (the packets of a tile may continue from one tile-part to the next). Reads are buffered;
/// skipping a packet body is arithmetic on the position, not a read.
/// </summary>
internal sealed class BodyStream : ByteSource
{
	private readonly Stream _file;
	private readonly List<long> _fileStart = new List<long>();
	private readonly List<long> _len = new List<long>();
	private readonly List<long> _cum = new List<long>();
	private readonly byte[] _buf = new byte[16384];
	private long _bufStart = -1;
	private int _bufLen;
	public long Length { get; private set; }
	public long Position;

	public BodyStream(Stream file)
	{
		_file = file;
	}

	public void AddPart(long fileStart, long len)
	{
		if (len <= 0) return;
		_fileStart.Add(fileStart);
		_len.Add(len);
		_cum.Add(Length);
		Length += len;
	}

	private int PartOf(long logical)
	{
		int lo = 0, hi = _cum.Count - 1;
		while (lo < hi)
		{
			int mid = (lo + hi + 1) >> 1;
			if (_cum[mid] <= logical) lo = mid; else hi = mid - 1;
		}
		return lo;
	}

	public long FileOffset(long logical)
	{
		int i = PartOf(logical);
		return _fileStart[i] + (logical - _cum[i]);
	}

	/// <summary>The number of bytes from <paramref name="logical"/> to the end of the tile-part that holds it.</summary>
	public long RunLength(long logical)
	{
		int i = PartOf(logical);
		return _cum[i] + _len[i] - logical;
	}

	public override int ReadByte()
	{
		if (Position >= Length) return -1;
		if (_bufStart < 0 || Position < _bufStart || Position >= _bufStart + _bufLen)
		{
			int i = PartOf(Position);
			long run = _cum[i] + _len[i] - Position;
			int want = (int)Math.Min(_buf.Length, run);
			_file.Position = _fileStart[i] + (Position - _cum[i]);
			int got = 0;
			while (got < want)
			{
				int n = _file.Read(_buf, got, want - got);
				if (n <= 0) break;
				got += n;
			}
			_bufStart = Position;
			_bufLen = got;
			if (got == 0) return -1;
		}
		return _buf[(int)(Position++ - _bufStart)];
	}
}

internal static class J2kSequence
{
	private sealed class Stream2
	{
		public int C, R;
		public ResGeom Rg;
		public int Pi, Pj;
		public long XR, YR, Tx0, Ty0, Sx, Sy;
		public bool Done => Rg.Pw == 0 || Rg.Ph == 0 || Pj >= Rg.Ph;

		public long X() => Math.Max(Tx0, (((long)(Rg.X0 >> Rg.PPx) + Pi) << (Rg.PPx + (int)Sx)) * XR);
		public long Y() => Math.Max(Ty0, (((long)(Rg.Y0 >> Rg.PPy) + Pj) << (Rg.PPy + (int)Sy)) * YR);
		public int P => Pj * Rg.Pw + Pi;

		public void Advance()
		{
			if (++Pi >= Rg.Pw)
			{
				Pi = 0;
				Pj++;
			}
		}
	}

	private static Stream2 MakeStream(TileGeom t, int c, int r)
	{
		TileComp tc = t.Comps[c];
		ResGeom rg = tc.Res[r];
		return new Stream2 { C = c, R = r, Rg = rg, XR = tc.XR, YR = tc.YR, Tx0 = t.X0, Ty0 = t.Y0, Sx = tc.Cc.Levels - r, Sy = tc.Cc.Levels - r };
	}

	private static IEnumerable<(int r, int c, int p)> Merge(List<Stream2> streams)
	{
		while (true)
		{
			int best = -1;
			long by = 0, bx = 0;
			for (int i = 0; i < streams.Count; i++)
			{
				Stream2 s = streams[i];
				if (s.Done) continue;
				long y = s.Y(), x = s.X();
				if (best < 0 || y < by || (y == by && x < bx))
				{
					best = i;
					by = y;
					bx = x;
				}
			}
			if (best < 0) yield break;
			Stream2 b = streams[best];
			yield return (b.R, b.C, b.P);
			b.Advance();
		}
	}

	/// <summary>The packets of a tile in the order of its progression (and POC) markers. Resolutions at or above <paramref name="rLimit"/> are not produced when the order has the resolution outermost and there is no POC.</summary>
	public static IEnumerable<PacketId> Packets(TileGeom t, int rLimit)
	{
		if (t.Poc.Length == 0)
		{
			foreach (PacketId id in Volume(t, t.Prog, 0, t.MaxRes, 0, t.Comps.Length, t.Layers, null, rLimit))
			{
				yield return id;
			}
			yield break;
		}
		Dictionary<long, int> done = new Dictionary<long, int>();
		foreach (PocEntry e in t.Poc)
		{
			int re = Math.Min(e.Re, t.MaxRes);
			int ce = Math.Min(e.Ce, t.Comps.Length);
			int le = Math.Min(e.Lye, t.Layers);
			foreach (PacketId id in Volume(t, e.Prog, e.Rs, re, e.Cs, ce, le, done, int.MaxValue))
			{
				yield return id;
			}
		}
	}

	public static long Key(int c, int r, int p) => ((long)c << 40) | ((long)r << 32) | (uint)p;

	private static bool Take(Dictionary<long, int> done, int l, int r, int c, int p)
	{
		if (done == null) return true;
		long k = Key(c, r, p);
		done.TryGetValue(k, out int d);
		if (l != d) return false;
		done[k] = d + 1;
		return true;
	}

	private static IEnumerable<PacketId> Volume(TileGeom t, int prog, int rs, int re, int cs, int ce, int le, Dictionary<long, int> done, int rLimit)
	{
		int nc = t.Comps.Length;
		switch (prog)
		{
			case 0:
				for (int l = 0; l < le; l++)
					for (int r = rs; r < re; r++)
						for (int c = cs; c < ce; c++)
						{
							if (r >= t.Comps[c].Res.Length) continue;
							int np = t.Comps[c].Res[r].Precincts;
							for (int p = 0; p < np; p++)
								if (Take(done, l, r, c, p)) yield return new PacketId { L = l, R = r, C = c, P = p };
						}
				yield break;
			case 1:
				for (int r = rs; r < re && r < rLimit; r++)
					for (int l = 0; l < le; l++)
						for (int c = cs; c < ce; c++)
						{
							if (r >= t.Comps[c].Res.Length) continue;
							int np = t.Comps[c].Res[r].Precincts;
							for (int p = 0; p < np; p++)
								if (Take(done, l, r, c, p)) yield return new PacketId { L = l, R = r, C = c, P = p };
						}
				yield break;
			case 2:
				for (int r = rs; r < re && r < rLimit; r++)
				{
					List<Stream2> streams = new List<Stream2>();
					for (int c = cs; c < ce; c++)
						if (r < t.Comps[c].Res.Length) streams.Add(MakeStream(t, c, r));
					foreach ((int rr, int c, int p) in Merge(streams))
						for (int l = 0; l < le; l++)
							if (Take(done, l, rr, c, p)) yield return new PacketId { L = l, R = rr, C = c, P = p };
				}
				yield break;
			case 3:
			{
				List<Stream2> streams = new List<Stream2>();
				for (int c = cs; c < ce; c++)
					for (int r = rs; r < re; r++)
						if (r < t.Comps[c].Res.Length) streams.Add(MakeStream(t, c, r));
				foreach ((int rr, int c, int p) in Merge(streams))
					for (int l = 0; l < le; l++)
						if (Take(done, l, rr, c, p)) yield return new PacketId { L = l, R = rr, C = c, P = p };
				yield break;
			}
			default:
				for (int c = cs; c < ce; c++)
				{
					List<Stream2> streams = new List<Stream2>();
					for (int r = rs; r < re; r++)
						if (r < t.Comps[c].Res.Length) streams.Add(MakeStream(t, c, r));
					foreach ((int rr, int cc, int p) in Merge(streams))
						for (int l = 0; l < le; l++)
							if (Take(done, l, rr, cc, p)) yield return new PacketId { L = l, R = rr, C = cc, P = p };
				}
				yield break;
		}
	}
}

/// <summary>Parses the packets (headers) of one tile and keeps what a decode needs: for every precinct the code-blocks with the file position of each piece of their codeword segments.</summary>
internal sealed class TileData
{
	public TileGeom Geom;
	public BodyStream Body;
	public byte[] PackedHeaders; // PPM / PPT, or null
	public readonly Dictionary<long, PrecinctState> States = new Dictionary<long, PrecinctState>();
	public bool Truncated;
	public bool RetainAll;
	public int ParsedResolutions; // all packets of the resolutions below this are parsed (for a cached tile)
	public long BlockCount;
	public long PacketCount;
	public Func<int, int, int, bool> Need; // (c, r, p) -> keep the pieces of this precinct
	/// <summary>(component, resolution) -> the rectangle (resolution coordinates) that the decode needs; with it a compact band keeps only the code-blocks that touch the rectangle.</summary>
	public Func<int, int, Rect> NeedRect;
	/// <summary>A band with at least this many code-blocks per precinct uses the compact parse state.</summary>
	public int CompactMin = 16384;
	/// <summary>The most bytes of compact parse state alive at once.</summary>
	public long StateLimit = 1250L << 20;
	public long StateUsed;
	public long StatePeak;
	/// <summary>Called about every million code-blocks of a packet header with the fraction of the tile body passed (0..1).</summary>
	public Action<double> OnProgress;
	private int _tick;
	private const int TickBlocks = 1 << 20;

	public void TakeState(long bytes, long blocks, int resolution)
	{
		if (bytes > StateLimit - StateUsed)
		{
			throw new InflateLimitException("JPEG 2000: one precinct of resolution level " + resolution.ToString(System.Globalization.CultureInfo.InvariantCulture) + " holds " + blocks.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " code-blocks in one band (the file has no precinct sizes, or very large ones), which needs about " + ((StateUsed + bytes) >> 20).ToString(System.Globalization.CultureInfo.InvariantCulture) + " MB of memory to read its packet headers; at most " + (StateLimit >> 20).ToString(System.Globalization.CultureInfo.InvariantCulture) + " MB is allowed here: the file has to be written again with precincts (for example 256 x 256) or in tiles");
		}
		StateUsed += bytes;
		if (StateUsed > StatePeak) StatePeak = StateUsed;
	}

	private void GiveState(long bytes)
	{
		StateUsed -= bytes;
		if (StateUsed < 0) StateUsed = 0;
	}

	/// <summary>The visits that a walk or a read of ranks has done and will do (see <see cref="ExtendCheckpoints"/> and <see cref="ParseRanks"/>); 0 total = progress is the part of the tile body passed.</summary>
	public long ProgressDone, ProgressTotal;

	private void Tick(int layer, int band, int bands, int row, int rows)
	{
		_tick = 0;
		Cancel.Poll();
		if (OnProgress == null) return;
		double f;
		if (ProgressTotal > 0)
		{
			double inVisit = (layer + (band + (double)row / Math.Max(1, rows)) / Math.Max(1, bands)) / Math.Max(1, Geom.Layers);
			f = (ProgressDone + inVisit) / ProgressTotal;
		}
		else f = Body.Length > 0 ? (double)Body.Position / Body.Length : 0.0;
		OnProgress(Math.Max(0.0, Math.Min(1.0, f)));
	}

	public bool LayerInnermost => Geom.Poc.Length == 0 && Geom.Prog >= 2;

	private readonly Dictionary<long, Stack<PrecinctState>> _pool = new Dictionary<long, Stack<PrecinctState>>();
	private readonly List<(CodeBlock cb, int seg, long len)> _pieces = new List<(CodeBlock, int, long)>();
	private PacketBits _bits;
	private MemoryByteSource _packedSrc;
	private ByteSource _hdrSrc;

	private void InitSources()
	{
		_packedSrc = PackedHeaders != null ? new MemoryByteSource(PackedHeaders, 0) : null;
		_hdrSrc = _packedSrc != null ? (ByteSource)_packedSrc : Body;
		_bits = new PacketBits(_hdrSrc);
	}

	/// <summary>Walks the packet sequence, parsing every header. Resolutions from <paramref name="rLimit"/> on are not parsed when the order allows to stop there.</summary>
	public void Parse(int rLimit, InflateBudget budget)
	{
		InitSources();
		bool resOuter = Geom.Poc.Length == 0 && (Geom.Prog == 1 || Geom.Prog == 2);
		int count = 0;
		foreach (PacketId id in J2kSequence.Packets(Geom, resOuter ? rLimit : int.MaxValue))
		{
			if ((++count & 0x3FF) == 0)
			{
				Cancel.Poll();
			}
			bool record = RetainAll || (Need == null || Need(id.C, id.R, id.P));
			if (!ParseOne(id, record, budget)) break;
			if (!(RetainAll || !LayerInnermost) && id.L == Geom.Layers - 1 && !record)
			{
				Release(id);
			}
			else if (id.L == Geom.Layers - 1)
			{
				DropCompact(id);
			}
		}
		ParsedResolutions = resOuter ? rLimit : int.MaxValue;
	}

	private void Release(PacketId id)
	{
		long key = J2kSequence.Key(id.C, id.R, id.P);
		if (States.TryGetValue(key, out PrecinctState ps))
		{
			States.Remove(key);
			long held = ps.CompactBytes;
			if (held > (32L << 20))
			{
				// a huge precinct is not worth keeping for another of its shape: its arrays go back to the collector
				GiveState(held);
				ps.DropCompact();
				CollectAfter(held);
				return;
			}
			ps.Reset();
			long shape = TileGeom.ShapeKey(id.C, id.R, ps);
			if (!_pool.TryGetValue(shape, out Stack<PrecinctState> st)) _pool[shape] = st = new Stack<PrecinctState>();
			if (st.Count < 4) st.Push(ps);
			else GiveState(held);
		}
	}

	/// <summary>The precinct has had its last layer: its compact parse state is freed, the code-blocks that were kept stay.</summary>
	private void DropCompact(PacketId id)
	{
		if (!States.TryGetValue(J2kSequence.Key(id.C, id.R, id.P), out PrecinctState ps) || !ps.HasCompact) return;
		long freed = ps.DropCompact();
		GiveState(freed);
		CollectAfter(freed);
	}

	private static void CollectAfter(long freed)
	{
		// the arrays of a huge precinct live in the large-object heap, which is only collected with the oldest generation: do it now instead of letting the process grow to twice its need
		if (freed >= (64L << 20)) GC.Collect(2, GCCollectionMode.Forced, true, true);
	}

	/// <summary>Parses one packet; false when the data ends (the tile is then marked truncated).</summary>
	private bool ParseOne(PacketId id, bool record, InflateBudget budget)
	{
		if (Body.Position >= Body.Length && _packedSrc == null)
		{
			Truncated = true;
			return false;
		}
		if (_packedSrc != null && _packedSrc.Pos >= PackedHeaders.Length)
		{
			Truncated = true;
			return false;
		}
		PacketCount++;
		long save = Body.Position;
		if (Body.Length - save >= 6)
		{
			int b0 = Body.ReadByte();
			int b1 = Body.ReadByte();
			if (b0 == 0xFF && b1 == 0x91) Body.Position = save + 6; else Body.Position = save;
		}
		TileComp tc = Geom.Comps[id.C];
		long key = J2kSequence.Key(id.C, id.R, id.P);
		if (!States.TryGetValue(key, out PrecinctState ps))
		{
			if (!record && !RetainAll && LayerInnermost)
			{
				// a precinct that is only walked past: its state object is taken from the pool when one of the same shape is free
				ps = TileGeom.CreatePrecinctShape(tc, id.R, id.P, _pool, budget, this);
			}
			else
			{
				ps = TileGeom.CreatePrecinct(tc, id.R, id.P, budget, this, record);
			}
			States[key] = ps;
			foreach (PrecBand pb0 in ps.Bands) BlockCount += (long)pb0.Cw * pb0.Ch;
		}
		try
		{
			ReadPacket(tc, id, ps, _bits, _hdrSrc, _packedSrc, record);
		}
		catch (EndOfStreamException)
		{
			Truncated = true;
			return false;
		}
		return !Truncated;
	}

	// ---- random access into a tile that is walked rather than kept (a huge single tile in RPCL order) ----

	public const int CheckpointEvery = 128;

	/// <summary>
	/// The spacing of the checkpoints of a tile with <paramref name="visits"/> precinct visits: every visit up to 262,144 visits (a visit can hold millions of code-blocks, so a jump of 128 visits is minutes of
	/// walking when the precincts are large), then wider so that a tile has at most 262,144 checkpoints (4 MB in the cache file), never wider than <see cref="CheckpointEvery"/>.
	/// </summary>
	public static int ChooseEvery(long visits) => visits <= 262144 ? 1 : (int)Math.Min(CheckpointEvery, (visits + 262143) / 262144);

	/// <summary>
	/// The positions in the tile body (and in the packed headers) of every <see cref="CheckpointEvery"/>-th precinct visit of an RPCL tile whose components share one precinct grid. Entry i is the position of
	/// visit i x CheckpointEvery; the list grows as far as a read needs it (a window near the start of the file never walks the rest) and <see cref="Complete"/> says that it reaches the end.
	/// </summary>
	public sealed class Checkpoints
	{
		public long[] Body = Array.Empty<long>();
		public long[] Packed = Array.Empty<long>();
		/// <summary>The number of visits of the tile (all resolutions, all precincts, all components).</summary>
		public long Visits;
		public bool Complete;
		/// <summary>Entry i is the position of visit i x Every.</summary>
		public int Every = CheckpointEvery;
		}

		/// <summary>The checkpoints that a walk had noted when it was cancelled (null when it was not).</summary>
		public Checkpoints Partial;

	/// <summary>The rank of the first visit of every resolution when the components share their grids (RPCL: for each resolution, for each precinct in raster order, for each component); null when they do not.</summary>
	public long[] UniformBase()
	{
		if (Geom.Poc.Length != 0 || Geom.Prog != 2) return null;
		TileComp c0 = Geom.Comps[0];
		for (int c = 1; c < Geom.Comps.Length; c++)
		{
			TileComp tc = Geom.Comps[c];
			if (tc.XR != c0.XR || tc.YR != c0.YR || tc.Cc.Levels != c0.Cc.Levels) return null;
			for (int r = 0; r < c0.Res.Length; r++)
			{
				ResGeom a = c0.Res[r], b = tc.Res[r];
				if (a.Pw != b.Pw || a.Ph != b.Ph || a.PPx != b.PPx || a.PPy != b.PPy || a.X0 != b.X0 || a.Y0 != b.Y0) return null;
			}
		}
		long[] bases = new long[c0.Res.Length + 1];
		for (int r = 0; r < c0.Res.Length; r++) bases[r + 1] = bases[r] + (long)c0.Res[r].Pw * c0.Res[r].Ph * Geom.Comps.Length;
		return bases;
	}

	private PacketId[] VisitIds(long[] bases, long rank, out int r)
	{
		r = 0;
		while (r + 1 < bases.Length - 1 && bases[r + 1] <= rank) r++;
		long rem = rank - bases[r];
		int nc = Geom.Comps.Length;
		int p = (int)(rem / nc);
		int c = (int)(rem % nc);
		PacketId[] ids = new PacketId[Geom.Layers];
		for (int l = 0; l < ids.Length; l++) ids[l] = new PacketId { L = l, R = r, C = c, P = p };
		return ids;
	}

	private bool ParseVisit(long[] bases, long rank, bool record, InflateBudget budget)
	{
		PacketId[] ids = VisitIds(bases, rank, out int r);
		foreach (PacketId id in ids)
		{
			if (!ParseOne(id, record, budget)) return false;
		}
		if (!record) Release(ids[0]);
		else DropCompact(ids[0]);
		return true;
	}

	/// <summary>
	/// Walks the tile without keeping anything, from the last checkpoint that is known (or the start), noting a checkpoint every <see cref="CheckpointEvery"/> visits, until a checkpoint at or after visit
	/// <paramref name="upToRank"/> exists or the tile ends. The cost is one pass over the packet headers of the part of the tile that lies before the visit.
	/// </summary>
	public Checkpoints ExtendCheckpoints(long[] bases, Checkpoints have, long upToRank, InflateBudget budget, Action<double> progress)
	{
		InitSources();
		long total = bases[bases.Length - 1];
		int every = have != null && have.Body.Length > 0 ? have.Every : ChooseEvery(total);
		List<long> body = new List<long>(have?.Body ?? Array.Empty<long>());
		List<long> packed = new List<long>(have?.Packed ?? Array.Empty<long>());
		long v;
		if (body.Count > 0)
		{
			v = (long)(body.Count - 1) * every;
			Body.Position = body[body.Count - 1];
			if (_packedSrc != null) _packedSrc.Pos = (int)packed[packed.Count - 1];
		}
		else
		{
			v = 0;
			Body.Position = 0;
		}
		bool complete = true;
		long target = Math.Min(total, upToRank + every);
		long v0 = v;
		ProgressTotal = Math.Max(1, target - v0);
		try
		{
		for (; v < total; v++)
		{
			ProgressDone = v - v0;
			if (v % every == 0)
			{
				if (v / every >= body.Count)
				{
					body.Add(Body.Position);
					packed.Add(_packedSrc != null ? _packedSrc.Pos : 0);
				}
				if (v >= target)
				{
					complete = false;
					break;
				}
				if ((v / every & 0x3F) == 0)
				{
					Cancel.Poll();
					progress?.Invoke(Math.Min(1.0, (double)(v - v0) / ProgressTotal));
				}
			}
			if (!ParseVisit(bases, v, false, budget)) break;
		}
		}
		catch (OperationCanceledException)
		{
			// what the walk had passed is kept for the next reading (the checkpoints noted so far are valid: each is the position at the start of a visit)
			Partial = new Checkpoints { Body = body.ToArray(), Packed = packed.ToArray(), Visits = total, Complete = false, Every = every };
			throw;
		}
		if (complete) progress?.Invoke(1.0);
		return new Checkpoints { Body = body.ToArray(), Packed = packed.ToArray(), Visits = total, Complete = complete, Every = every };
	}

	/// <summary>Parses only the visits of <paramref name="ranks"/> (sorted), jumping with the checkpoints, and keeps their packets' pieces.</summary>
	public void ParseRanks(long[] bases, List<long> ranks, Checkpoints ck, InflateBudget budget)
	{
		InitSources();
		long cur = 0;
		Body.Position = 0;
		int n = 0;
		ProgressTotal = Math.Max(1, ranks.Count);
		int done = 0;
		foreach (long target in ranks)
		{
			ProgressDone = done++;
			if (target < cur) continue;
			int every = ck == null ? CheckpointEvery : ck.Every;
			long ckRank = ck == null ? 0 : Math.Min(target / every, ck.Body.Length - 1);
			if (ck != null && ckRank >= 0 && ckRank * every > cur)
			{
				cur = ckRank * every;
				Body.Position = ck.Body[ckRank];
				if (_packedSrc != null) _packedSrc.Pos = (int)ck.Packed[ckRank];
			}
			while (cur <= target)
			{
				if ((++n & 0xFF) == 0) Cancel.Poll();
				bool rec = cur == target;
				if (!ParseVisit(bases, cur, rec, budget)) return;
				cur++;
			}
		}
		ParsedResolutions = int.MaxValue;
	}

	private void ReadPacket(TileComp tc, PacketId id, PrecinctState ps, PacketBits bits, ByteSource headerSrc, MemoryByteSource packed, bool record)
	{
		ResGeom rg = tc.Res[id.R];
		List<(CodeBlock cb, int seg, long len)> pieces = _pieces;
		pieces.Clear();
		long gap = 0;
		int style = tc.Cc.Style;
		if (bits.Bit() != 0)
		{
			for (int b = 0; b < rg.Bands.Length; b++)
			{
				PrecBand pb = ps.Bands[b];
				BandGeom bg = rg.Bands[b];
				if (pb.Compact != null)
				{
					ReadBandCompact(tc, id, pb.Compact, bg, b, rg.Bands.Length, bits, pieces, ref gap);
					continue;
				}
				for (int j = 0; j < pb.Ch; j++)
				{
					for (int i = 0; i < pb.Cw; i++)
					{
						CodeBlock cb = pb.Blocks[j * pb.Cw + i];
						bool incl;
						if (cb.Included) incl = bits.Bit() != 0;
						else incl = pb.Incl.Decode(bits, i, j, id.L + 1);
						if (!incl) continue;
						if (!cb.Included)
						{
							int z = 1;
							while (!pb.Zbp.Decode(bits, i, j, z))
							{
								z++;
								if (z > 80) throw J2kParse.Bad("zero bit-plane count out of range");
							}
							cb.NumBps = bg.Mb + 1 - z;
							if (cb.NumBps < 0 || cb.NumBps + tc.Roi > 30) throw new NotSupportedException("JPEG 2000: a code-block with more than 30 magnitude bit-planes is not supported");
							cb.Included = true;
							cb.Lblock = 3;
						}
						int passes;
						if (bits.Bit() == 0) passes = 1;
						else if (bits.Bit() == 0) passes = 2;
						else
						{
							int v = bits.Bits(2);
							if (v != 3) passes = 3 + v;
							else
							{
								v = bits.Bits(5);
								passes = v != 31 ? 6 + v : 37 + bits.Bits(7);
							}
						}
						while (bits.Bit() != 0)
						{
							cb.Lblock++;
							if (cb.Lblock > 40) throw J2kParse.Bad("code-block length field out of range");
						}
						int segIdx;
						if (cb.SegCount == 0)
						{
							cb.AddSeg(MaxPassesFor(style, 0, cb));
							segIdx = 0;
						}
						else
						{
							segIdx = cb.SegCount - 1;
							if (cb.SegPasses[segIdx] == cb.SegMax[segIdx])
							{
								cb.AddSeg(MaxPassesFor(style, cb.SegCount, cb));
								segIdx++;
							}
						}
						int n = passes;
						while (n > 0)
						{
							int take = Math.Min(cb.SegMax[segIdx] - cb.SegPasses[segIdx], n);
							int fl = 31 - LeadingZeros((uint)take);
							int len = bits.Bits(cb.Lblock + fl);
							cb.SegPasses[segIdx] += take;
							pieces.Add((cb, segIdx, len));
							n -= take;
							if (n > 0)
							{
								cb.AddSeg(MaxPassesFor(style, cb.SegCount, cb));
								segIdx++;
							}
						}
					}
				}
			}
		}
		if (gap > 0)
		{
			pieces.Add((null, 0, gap));
			gap = 0;
		}
		bits.Align();
		if (packed != null)
		{
			if (packed.Pos + 2 <= PackedHeaders.Length && PackedHeaders[packed.Pos] == 0xFF && PackedHeaders[packed.Pos + 1] == 0x92) packed.Pos += 2;
		}
		else
		{
			long p = Body.Position;
			if (Body.Length - p >= 2)
			{
				int b0 = Body.ReadByte();
				int b1 = Body.ReadByte();
				if (b0 == 0xFF && b1 == 0x92) { } else Body.Position = p;
			}
		}
		foreach ((CodeBlock cb, int seg, long len) in pieces)
		{
			long pos = Body.Position;
			if (pos + len > Body.Length)
			{
				Truncated = true;
				Body.Position = Body.Length;
				return;
			}
			if (cb != null && record && len > 0)
			{
				if (Body.RunLength(pos) < len)
				{
					Truncated = true;
					Body.Position = Body.Length;
					return;
				}
				cb.AddPiece(Body.FileOffset(pos), (int)len, seg);
			}
			Body.Position = pos + len;
		}
	}

	/// <summary>The most coding passes of one segment (ISO/IEC 15444-1 Table D.9 and B.10.7.2): the closed form of what the segment index alone decides.</summary>
	private static int MaxPassesForIndex(int style, int segIndex)
	{
		if ((style & Tier1Decoder.StyleTermAll) != 0) return 1;
		if ((style & Tier1Decoder.StyleBypass) != 0) return segIndex == 0 ? 10 : ((segIndex & 1) != 0 ? 2 : 1);
		return 109;
	}

	/// <summary>
	/// The packet header's part for one band whose code-blocks are held in the compact state. It reads exactly the bits that the ordinary loop of <see cref="ReadPacket"/> reads. Code-blocks that the decode does
	/// not need only advance the length of the body (<paramref name="gap"/>); the others get a <see cref="CodeBlock"/> and a piece each.
	/// </summary>
	private void ReadBandCompact(TileComp tc, PacketId id, CompactBand cb, BandGeom bg, int bandIndex, int bandCount, PacketBits bits, List<(CodeBlock cb, int seg, long len)> pieces, ref long gap)
{
	if (cb.St == null) throw J2kParse.Bad("a packet for a precinct that had its last layer");
	int style = tc.Cc.Style;
	int thr = id.L + 1;
	int cw = cb.Cw, ch = cb.Ch;
	byte[] st = cb.St, sidx = cb.SegIdx, spas = cb.SegPas;
	CompactTagTree incl = cb.Incl, zbp = cb.Zbp;
	incl.BeginPacket();
	for (int j = 0; j < ch; j++)
	{
		if ((_tick += cw) >= TickBlocks) Tick(id.L, bandIndex, bandCount, j, ch);
		int row = j * cw;
		bool rowKept = j >= cb.RJ0 && j < cb.RJ1;
		for (int i = 0; i < cw; i++)
		{
			int k = row + i;
			int s = st[k];
			bool inc;
			if ((s & 0x80) != 0) inc = bits.Bit() != 0;
			else inc = incl.DecodeIncl(bits, st, k, i, j, thr);
			if (!inc) continue;
			bool kept = rowKept && i >= cb.RI0 && i < cb.RI1;
			CodeBlock rcb = null;
			if ((s & 0x80) == 0)
			{
				int nbps = bg.Mb - zbp.DecodeValue(bits, i, j, 80);
				if (nbps < 0 || nbps + tc.Roi > 30) throw new NotSupportedException("JPEG 2000: a code-block with more than 30 magnitude bit-planes is not supported");
				s = 0x80 | 3;
				spas[k] = 0;
				if (sidx != null) sidx[k] = 0;
				if (kept)
				{
					rcb = cb.NewBlock(i, j);
					rcb.Included = true;
					rcb.NumBps = nbps;
					if (cb.Rec == null) cb.Rec = new Dictionary<int, CodeBlock>();
					cb.Rec[k] = rcb;
				}
			}
			else if (kept && cb.Rec != null) cb.Rec.TryGetValue(k, out rcb);
			int passes;
			if (bits.Bit() == 0) passes = 1;
			else if (bits.Bit() == 0) passes = 2;
			else
			{
				int v = bits.Bits(2);
				if (v != 3) passes = 3 + v;
				else
				{
					v = bits.Bits(5);
					passes = v != 31 ? 6 + v : 37 + bits.Bits(7);
				}
			}
			int lblock = s & 0x7F;
			while (bits.Bit() != 0)
			{
				lblock++;
				if (lblock > 40) throw J2kParse.Bad("code-block length field out of range");
			}
			st[k] = (byte)(0x80 | lblock);
			int segIdx = sidx != null ? sidx[k] : 0;
			int segPas = spas[k];
			if (segPas == MaxPassesForIndex(style, segIdx))
			{
				if (sidx == null) throw J2kParse.Bad("too many coding passes in a code-block");
				segIdx++;
				segPas = 0;
			}
			int n = passes;
			while (n > 0)
			{
				if (segIdx > 200 || (sidx == null && segIdx > 0)) throw J2kParse.Bad("too many codeword segments in a code-block");
				int take = Math.Min(MaxPassesForIndex(style, segIdx) - segPas, n);
				int fl = 31 - LeadingZeros((uint)take);
				int len = bits.Bits(lblock + fl);
				segPas += take;
				if (rcb != null)
				{
					while (rcb.SegCount <= segIdx) rcb.AddSeg(MaxPassesForIndex(style, rcb.SegCount));
					rcb.SegPasses[segIdx] += take;
					if (gap > 0)
					{
						pieces.Add((null, 0, gap));
						gap = 0;
					}
					pieces.Add((rcb, segIdx, len));
				}
				else gap += len;
				n -= take;
				if (n > 0)
				{
					segIdx++;
					segPas = 0;
				}
			}
			if (sidx != null) sidx[k] = (byte)segIdx;
			spas[k] = (byte)segPas;
		}
	}
}

private static int LeadingZeros(uint v)
	{
		int n = 0;
		if (v == 0) return 32;
		while ((v & 0x80000000u) == 0) { v <<= 1; n++; }
		return n;
	}

	private static int MaxPassesFor(int style, int segIndex, CodeBlock cb)
	{
		if ((style & Tier1Decoder.StyleTermAll) != 0) return 1;
		if ((style & Tier1Decoder.StyleBypass) != 0)
		{
			if (segIndex == 0) return 10;
			int prev = cb.SegMax[segIndex - 1];
			return (prev == 1 || prev == 10) ? 2 : 1;
		}
		return 109;
	}
}
