using System;
using System.Collections.Generic;
using System.IO;
using Terra.Core;

namespace Terra.IO.Jp2;

public static class GeoMath
{
	/// <summary>ceil(a / 2^n) for a >= 0.</summary>
	public static int Ceil2(long a, int n) => (int)((a + (1L << n) - 1) >> n);
}

internal static class Geo
{
	public static int CeilDiv(long a, long b) => (int)((a + b - 1) / b);

	/// <summary>ceil(a / 2^n) for a >= 0.</summary>
	public static int Ceil2(long a, int n) => (int)((a + (1L << n) - 1) >> n);

	public static long Pow2(int n) => 1L << n;
}

internal sealed class BandGeom
{
	public int Orient; // 0 LL, 1 HL, 2 LH, 3 HH
	public int X0, Y0, X1, Y1;
	public int Mb; // magnitude bit-planes
	public float Step; // irreversible: quantiser step with the half-bit factor; unused for reversible
}

internal sealed class ResGeom
{
	public int Level;
	public int X0, Y0, X1, Y1;
	public int PPx, PPy;
	public int Pw, Ph;
	public BandGeom[] Bands;
	public int Precincts => Pw * Ph;
}

internal sealed class TileComp
{
	public int Index;
	public int X0, Y0, X1, Y1;
	public int XR, YR;
	public CompCoding Cc;
	public QuantParams Q;
	public int Roi;
	public ResGeom[] Res;
	public int Prec; // component bit depth
}

internal sealed class CodeBlock
{
	public int X0, Y0, X1, Y1; // band coordinates
	public bool Included;
	public int NumBps;
	public int Lblock = 3;
	public int SegCount;
	public int[] SegPasses = new int[2];
	public int[] SegMax = new int[2];
	public int PieceCount;
	public long[] PieceOff = new long[2];
	public int[] PieceLen = new int[2];
	public int[] PieceSeg = new int[2];

	public void Reset()
	{
		Included = false;
		NumBps = 0;
		Lblock = 3;
		SegCount = 0;
		PieceCount = 0;
	}

	public int TotalPasses
	{
		get
		{
			int n = 0;
			for (int i = 0; i < SegCount; i++) n += SegPasses[i];
			return n;
		}
	}

	public void AddSeg(int maxPasses)
	{
		if (SegCount == SegPasses.Length)
		{
			Array.Resize(ref SegPasses, SegCount * 2);
			Array.Resize(ref SegMax, SegCount * 2);
		}
		SegPasses[SegCount] = 0;
		SegMax[SegCount] = maxPasses;
		SegCount++;
	}

	public void AddPiece(long off, int len, int seg)
	{
		if (PieceCount == PieceOff.Length)
		{
			Array.Resize(ref PieceOff, PieceCount * 2);
			Array.Resize(ref PieceLen, PieceCount * 2);
			Array.Resize(ref PieceSeg, PieceCount * 2);
		}
		PieceOff[PieceCount] = off;
		PieceLen[PieceCount] = len;
		PieceSeg[PieceCount] = seg;
		PieceCount++;
	}
}

internal sealed class PrecBand
{
	public int Cw, Ch;
	public CodeBlock[] Blocks = Array.Empty<CodeBlock>();
	public TagTree Incl;
	public TagTree Zbp;
	/// <summary>Set instead of Blocks, Incl and Zbp when the band has very many code-blocks (see <see cref="CompactBand"/>).</summary>
	public CompactBand Compact;

	/// <summary>The code-blocks that a decode may use: all of them, or for a compact band the ones that were kept.</summary>
	public IEnumerable<CodeBlock> Kept()
	{
		if (Compact == null) return Blocks;
		if (Compact.Rec == null) return Array.Empty<CodeBlock>();
		return Compact.Rec.Values;
	}
}

internal sealed class PrecinctState
{
	public PrecBand[] Bands;
	public int LayersDone;
	/// <summary>Empties the state of every code-block and tag tree so that the precinct object can serve for another precinct of the same shape (the walk of a huge tile reuses them).</summary>
	public void Reset()
	{
		LayersDone = 0;
		foreach (PrecBand pb in Bands)
		{
			foreach (CodeBlock cb in pb.Blocks) cb.Reset();
			pb.Incl?.Reset();
			pb.Zbp?.Reset();
			pb.Compact?.Reset();
		}
	}

	/// <summary>The bytes of parse state that the compact bands of this precinct hold (0 for an ordinary precinct).</summary>
	public long CompactBytes
	{
		get
		{
			long n = 0;
			foreach (PrecBand pb in Bands) if (pb.Compact != null) n += pb.Compact.Bytes;
			return n;
		}
	}

	public bool HasCompact
	{
		get
		{
			foreach (PrecBand pb in Bands) if (pb.Compact != null) return true;
			return false;
		}
	}

	/// <summary>Frees the parse state of the compact bands (after the last layer); the code-blocks that were kept stay. Returns the bytes freed.</summary>
	public long DropCompact()
	{
		long n = 0;
		foreach (PrecBand pb in Bands)
		{
			if (pb.Compact == null) continue;
			n += pb.Compact.Bytes;
			pb.Compact.Drop();
		}
		return n;
	}

	/// <summary>True when the two precincts have the same number of code-blocks in every band.</summary>
	public bool SameShape(PrecinctState o)
	{
		for (int i = 0; i < Bands.Length; i++) if (Bands[i].Cw != o.Bands[i].Cw || Bands[i].Ch != o.Bands[i].Ch) return false;
		return true;
	}
}

/// <summary>Geometry of one tile (all its components, resolutions, bands, precinct grids) and the creation of precinct states.</summary>
internal sealed class TileGeom
{
	public int Index;
	public int X0, Y0, X1, Y1;
	public TileComp[] Comps;
	public int Prog, Layers, Mct;
	public bool Sop, Eph;
	public PocEntry[] Poc = Array.Empty<PocEntry>();
	public int MaxRes; // largest number of resolutions over the components

	public static TileGeom Build(J2kHeaderInfo siz, HeaderSet main, HeaderSet tile, int tileIndex, InflateBudget budget)
	{
		int tx = tileIndex % siz.TilesX;
		int ty = tileIndex / siz.TilesX;
		TileGeom t = new TileGeom { Index = tileIndex };
		t.X0 = (int)Math.Max(siz.XTOsiz + (long)tx * siz.XTsiz, siz.XOsiz);
		t.Y0 = (int)Math.Max(siz.YTOsiz + (long)ty * siz.YTsiz, siz.YOsiz);
		t.X1 = (int)Math.Min(siz.XTOsiz + (long)(tx + 1) * siz.XTsiz, siz.Xsiz);
		t.Y1 = (int)Math.Min(siz.YTOsiz + (long)(ty + 1) * siz.YTsiz, siz.Ysiz);
		HeaderSet top = (tile != null && tile.HasCod) ? tile : main;
		t.Prog = top.Prog;
		t.Layers = top.Layers;
		t.Mct = top.Mct;
		t.Sop = top.Sop;
		t.Eph = top.Eph;
		List<PocEntry> poc = tile != null && tile.Poc.Count > 0 ? tile.Poc : main.Poc;
		t.Poc = poc.ToArray();
		t.Comps = new TileComp[siz.Components];
		for (int c = 0; c < siz.Components; c++)
		{
			CompCoding cc = null;
			QuantParams q = null;
			int roi = 0;
			if (tile != null)
			{
				if (!tile.Coc.TryGetValue(c, out cc) && tile.HasCod) cc = tile.Cod;
				if (!tile.Qcc.TryGetValue(c, out q) && tile.Qcd != null) q = tile.Qcd;
				if (!tile.Rgn.TryGetValue(c, out roi)) roi = main.Rgn.TryGetValue(c, out int r2) ? r2 : 0;
			}
			else
			{
				roi = main.Rgn.TryGetValue(c, out int r2) ? r2 : 0;
			}
			if (cc == null && !main.Coc.TryGetValue(c, out cc)) cc = main.Cod;
			if (q == null && !main.Qcc.TryGetValue(c, out q)) q = main.Qcd;
			if (cc == null || q == null) throw J2kParse.Bad("missing COD or QCD");
			t.Comps[c] = BuildComp(siz, t, c, cc, q, roi, budget);
			t.MaxRes = Math.Max(t.MaxRes, cc.Levels + 1);
		}
		return t;
	}

	private static TileComp BuildComp(J2kHeaderInfo siz, TileGeom t, int c, CompCoding cc, QuantParams q, int roi, InflateBudget budget)
	{
		TileComp tc = new TileComp { Index = c, Cc = cc, Q = q, Roi = roi, XR = siz.XR[c], YR = siz.YR[c], Prec = siz.Prec[c] };
		tc.X0 = Geo.CeilDiv(t.X0, tc.XR);
		tc.X1 = Geo.CeilDiv(t.X1, tc.XR);
		tc.Y0 = Geo.CeilDiv(t.Y0, tc.YR);
		tc.Y1 = Geo.CeilDiv(t.Y1, tc.YR);
		int nl = cc.Levels;
		tc.Res = new ResGeom[nl + 1];
		for (int r = 0; r <= nl; r++)
		{
			int s = nl - r;
			ResGeom rg = new ResGeom { Level = r };
			rg.X0 = Geo.Ceil2(tc.X0, s);
			rg.X1 = Geo.Ceil2(tc.X1, s);
			rg.Y0 = Geo.Ceil2(tc.Y0, s);
			rg.Y1 = Geo.Ceil2(tc.Y1, s);
			rg.PPx = cc.PPx[r];
			rg.PPy = cc.PPy[r];
			rg.Pw = rg.X1 > rg.X0 ? Geo.Ceil2(rg.X1, rg.PPx) - (rg.X0 >> rg.PPx) : 0;
			rg.Ph = rg.Y1 > rg.Y0 ? Geo.Ceil2(rg.Y1, rg.PPy) - (rg.Y0 >> rg.PPy) : 0;
			if ((long)rg.Pw * rg.Ph > 1L << 26)
			{
				throw new InflateLimitException("JPEG 2000: a tile has more than 67 million precincts in one resolution; the precinct size field is wrong or the file cannot be read with bounded memory");
			}
			int nb = r == 0 ? 1 : 3;
			rg.Bands = new BandGeom[nb];
			for (int b = 0; b < nb; b++)
			{
				int orient = r == 0 ? 0 : b + 1;
				BandGeom bg = new BandGeom { Orient = orient };
				if (r == 0)
				{
					bg.X0 = rg.X0; bg.X1 = rg.X1; bg.Y0 = rg.Y0; bg.Y1 = rg.Y1;
				}
				else
				{
					int lev = nl - r + 1; // decomposition level of the band
					long half = 1L << (lev - 1);
					int xob = (orient == 1 || orient == 3) ? 1 : 0;
					int yob = (orient == 2 || orient == 3) ? 1 : 0;
					bg.X0 = Geo.Ceil2(tc.X0 - half * xob, lev);
					bg.X1 = Geo.Ceil2(tc.X1 - half * xob, lev);
					bg.Y0 = Geo.Ceil2(tc.Y0 - half * yob, lev);
					bg.Y1 = Geo.Ceil2(tc.Y1 - half * yob, lev);
				}
				int idx = r == 0 ? 0 : 3 * (r - 1) + orient;
				int exp, mant;
				if (q.Style == 1)
				{
					exp = q.Exp[0] - (r == 0 ? 0 : r - 1);
					mant = q.Mant[0];
				}
				else
				{
					if (idx >= q.Exp.Length) throw J2kParse.Bad("too few quantisation values");
					exp = q.Exp[idx];
					mant = q.Mant[idx];
				}
				bg.Mb = q.Guard + exp - 1;
				if (cc.Transform == 0)
				{
					int gain = orient == 3 ? 2 : (orient == 0 ? 0 : 1);
					bg.Step = (float)((1.0 + mant / 2048.0) * Math.Pow(2.0, tc.Prec + gain - exp) * 0.5);
				}
				rg.Bands[b] = bg;
			}
			tc.Res[r] = rg;
		}
		return tc;
	}

	public static long ShapeKey(int c, int r, PrecinctState ps)
	{
		long k = ((long)c << 48) ^ ((long)r << 40);
		foreach (PrecBand pb in ps.Bands) k = k * 1000003L + ((long)pb.Cw << 20) + pb.Ch;
		return k;
	}

	/// <summary>The shape key of a precinct (what ShapeKey gives for its state) without making the state.</summary>
	public static long ShapeOf(TileComp tc, int r, int p)
	{
		ResGeom rg = tc.Res[r];
		int pi = p % rg.Pw;
		int pj = p / rg.Pw;
		long px0 = ((long)(rg.X0 >> rg.PPx) + pi) << rg.PPx;
		long py0 = ((long)(rg.Y0 >> rg.PPy) + pj) << rg.PPy;
		long px1 = px0 + (1L << rg.PPx);
		long py1 = py0 + (1L << rg.PPy);
		long k = ((long)tc.Index << 48) ^ ((long)r << 40);
		for (int b = 0; b < rg.Bands.Length; b++)
		{
			BandGeom bg = rg.Bands[b];
			long ax0 = r == 0 ? px0 : px0 / 2, ay0 = r == 0 ? py0 : py0 / 2, ax1 = r == 0 ? px1 : px1 / 2, ay1 = r == 0 ? py1 : py1 / 2;
			int bx0 = (int)Math.Max(bg.X0, ax0), by0 = (int)Math.Max(bg.Y0, ay0), bx1 = (int)Math.Min(bg.X1, ax1), by1 = (int)Math.Min(bg.Y1, ay1);
			int cw = 0, ch = 0;
			if (bx1 > bx0 && by1 > by0)
			{
				int xcb = Math.Min(tc.Cc.Xcb, r == 0 ? rg.PPx : rg.PPx - 1);
				int ycb = Math.Min(tc.Cc.Ycb, r == 0 ? rg.PPy : rg.PPy - 1);
				cw = Geo.Ceil2(bx1, xcb) - (bx0 >> xcb);
				ch = Geo.Ceil2(by1, ycb) - (by0 >> ycb);
			}
			k = k * 1000003L + ((long)cw << 20) + ch;
		}
		return k;
	}

	/// <summary>A precinct state for a walk: a pooled object of the same shape (number of code-blocks per band) when one is free, else a new one.</summary>
	public static PrecinctState CreatePrecinctShape(TileComp tc, int r, int p, Dictionary<long, Stack<PrecinctState>> pool, InflateBudget budget, TileData td)
	{
		long shape = ShapeOf(tc, r, p);
		if (pool.TryGetValue(shape, out Stack<PrecinctState> st) && st.Count > 0)
		{
			return st.Pop();
		}
		return CreatePrecinct(tc, r, p, budget, td, false);
	}

	/// <summary>
	/// Creates the state of one precinct (its code-blocks and tag trees); the memory is counted against the budget first. A band with at least <see cref="TileData.CompactMin"/> code-blocks gets the
	/// compact state (three bytes per code-block); <paramref name="record"/> says that the precinct holds code-blocks that the decode needs (all of them when the tile is kept whole).
	/// </summary>
	public static PrecinctState CreatePrecinct(TileComp tc, int r, int p, InflateBudget budget, TileData td, bool record)
	{
		ResGeom rg = tc.Res[r];
		int pi = p % rg.Pw;
		int pj = p / rg.Pw;
		long px0 = ((long)(rg.X0 >> rg.PPx) + pi) << rg.PPx;
		long py0 = ((long)(rg.Y0 >> rg.PPy) + pj) << rg.PPy;
		long px1 = px0 + (1L << rg.PPx);
		long py1 = py0 + (1L << rg.PPy);
		PrecinctState ps = new PrecinctState { Bands = new PrecBand[rg.Bands.Length] };
		for (int b = 0; b < rg.Bands.Length; b++)
		{
			BandGeom bg = rg.Bands[b];
			long ax0, ay0, ax1, ay1;
			if (r == 0)
			{
				ax0 = px0; ay0 = py0; ax1 = px1; ay1 = py1;
			}
			else
			{
				ax0 = px0 / 2; ay0 = py0 / 2; ax1 = px1 / 2; ay1 = py1 / 2;
			}
			int bx0 = (int)Math.Max(bg.X0, ax0);
			int by0 = (int)Math.Max(bg.Y0, ay0);
			int bx1 = (int)Math.Min(bg.X1, ax1);
			int by1 = (int)Math.Min(bg.Y1, ay1);
			PrecBand pb = new PrecBand();
			if (bx1 > bx0 && by1 > by0)
			{
				int xcb = Math.Min(tc.Cc.Xcb, r == 0 ? rg.PPx : rg.PPx - 1);
				int ycb = Math.Min(tc.Cc.Ycb, r == 0 ? rg.PPy : rg.PPy - 1);
				int cx0 = bx0 >> xcb;
				int cy0 = by0 >> ycb;
				pb.Cw = Geo.Ceil2(bx1, xcb) - cx0;
				pb.Ch = Geo.Ceil2(by1, ycb) - cy0;
				long n = (long)pb.Cw * pb.Ch;
				if (n >= td.CompactMin && td.Geom.Layers <= 127)
				{
					bool multi = (tc.Cc.Style & (Tier1Decoder.StyleTermAll | Tier1Decoder.StyleBypass)) != 0;
					long bytes = CompactBand.BytesFor(pb.Cw, pb.Ch, multi);
					td.TakeState(bytes, n, r);
					CompactBand cbd = new CompactBand { Cw = pb.Cw, Ch = pb.Ch, Bx0 = bx0, By0 = by0, Bx1 = bx1, By1 = by1, Cx0 = cx0, Cy0 = cy0, Xcb = xcb, Ycb = ycb, MultiSegment = multi };
					cbd.Allocate();
					if (td.RetainAll) cbd.RecordAll();
					else if (record && td.NeedRect != null)
					{
						Rect nr = td.NeedRect(tc.Index, r);
						if (!nr.Empty)
						{
							Rect br = RegionDecoder.BandRect(rg.Bands[b], r, nr);
							cbd.SetRecordRect(br.X0, br.Y0, br.X1, br.Y1);
						}
					}
					pb.Compact = cbd;
					ps.Bands[b] = pb;
					continue;
				}
				if (n > 3000000)
				{
					throw new InflateLimitException("JPEG 2000: one precinct holds " + n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " code-blocks in one band and the file has " + td.Geom.Layers.ToString(System.Globalization.CultureInfo.InvariantCulture) + " quality layers; a precinct that large can only be read with bounded memory when the file has at most 127 layers: it has to be written again with precincts (for example 256 x 256) or in tiles");
				}
				budget.Take(n * 160 + 256, "the code-blocks of a precinct");
				pb.Blocks = new CodeBlock[n];
				for (int j = 0; j < pb.Ch; j++)
				{
					for (int i = 0; i < pb.Cw; i++)
					{
						pb.Blocks[j * pb.Cw + i] = new CodeBlock
						{
							X0 = Math.Max(bx0, (cx0 + i) << xcb),
							X1 = Math.Min(bx1, (cx0 + i + 1) << xcb),
							Y0 = Math.Max(by0, (cy0 + j) << ycb),
							Y1 = Math.Min(by1, (cy0 + j + 1) << ycb)
						};
					}
				}
				pb.Incl = new TagTree(pb.Cw, pb.Ch);
				pb.Zbp = new TagTree(pb.Cw, pb.Ch);
			}
			ps.Bands[b] = pb;
		}
		return ps;
	}
}

/// <summary>Tag tree (ISO/IEC 15444-1 B.10.2) decoder.</summary>
internal sealed class TagTree
{
	private readonly int[] _w, _h, _start, _value, _low;
	private readonly int _levels;

	public TagTree(int w, int h)
	{
		List<int> ws = new List<int>();
		List<int> hs = new List<int>();
		int cw = w, ch = h;
		while (true)
		{
			ws.Add(cw);
			hs.Add(ch);
			if (cw <= 1 && ch <= 1) break;
			cw = (cw + 1) / 2;
			ch = (ch + 1) / 2;
		}
		_levels = ws.Count;
		_w = ws.ToArray();
		_h = hs.ToArray();
		_start = new int[_levels + 1];
		for (int i = 0; i < _levels; i++) _start[i + 1] = _start[i] + _w[i] * _h[i];
		_value = new int[_start[_levels]];
		_low = new int[_start[_levels]];
		for (int i = 0; i < _value.Length; i++) _value[i] = int.MaxValue;
	}

	public void Reset()
	{
		Array.Clear(_low, 0, _low.Length);
		for (int i = 0; i < _value.Length; i++) _value[i] = int.MaxValue;
	}

	/// <summary>Reads as many bits as needed to know whether the value of leaf (x,y) is below <paramref name="threshold"/>; true when it is.</summary>
	public bool Decode(PacketBits br, int x, int y, int threshold)
	{
		int low = 0;
		for (int lev = _levels - 1; lev >= 0; lev--)
		{
			int node = _start[lev] + (y >> lev) * _w[lev] + (x >> lev);
			if (low > _low[node]) _low[node] = low; else low = _low[node];
			while (low < threshold && low < _value[node])
			{
				if (br.Bit() != 0) _value[node] = low; else low++;
			}
			_low[node] = low;
		}
		return _value[_start[0] + y * _w[0] + x] < threshold;
	}
}

/// <summary>Reads the bits of a packet header with the bit-stuffing rule (a byte after 0xFF has 7 bits).</summary>
internal sealed class PacketBits
{
	private readonly ByteSource _src;
	private int _buf;
	private int _ct;

	public PacketBits(ByteSource src)
	{
		_src = src;
	}

	public int Bit()
	{
		if (_ct == 0)
		{
			_buf = (_buf << 8) & 0xFFFF;
			_ct = _buf == 0xFF00 ? 7 : 8;
			int b = _src.ReadByte();
			if (b < 0) throw new EndOfStreamException("packet header ends early");
			_buf |= b;
		}
		_ct--;
		return (_buf >> _ct) & 1;
	}

	public int Bits(int n)
	{
		int v = 0;
		for (int i = 0; i < n; i++) v = (v << 1) | Bit();
		return v;
	}

	/// <summary>Ends the header: a pending 0xFF is followed by one stuffed byte.</summary>
	public void Align()
	{
		if ((_buf & 0xFF) == 0xFF)
		{
			int b = _src.ReadByte();
			if (b < 0) throw new EndOfStreamException("packet header ends early");
		}
		_ct = 0;
		_buf = 0;
	}
}

internal abstract class ByteSource
{
	public abstract int ReadByte();
}

internal sealed class MemoryByteSource : ByteSource
{
	private readonly byte[] _d;
	public int Pos;

	public MemoryByteSource(byte[] d, int pos)
	{
		_d = d;
		Pos = pos;
	}

	public override int ReadByte() => Pos < _d.Length ? _d[Pos++] : -1;
}
