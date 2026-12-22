using System;
using System.Collections.Generic;
using System.IO;

namespace Terra.Tests.FixAC;

/// <summary>What a synthetic codestream looks like (a single tile at the origin, one component, reversible 5/3, resolution-position-component-layer order).</summary>
internal sealed class SynthSpec
{
	public int Width = 4096, Height = 4096;
	public int Levels = 5;
	public int Xcb = 6, Ycb = 6;
	public int Layers = 3;
	/// <summary>Precinct size exponent per resolution (index 0 = lowest); null = 15 everywhere, which is "no precincts": one precinct per resolution.</summary>
	public int[] PrecinctExp;
	public int Prec = 16;
	public bool Signed = true;
	/// <summary>The code-blocks that carry data lie in the middle of every band: columns and rows from RegionLo to RegionHi of the band, each with probability Density.</summary>
	public double RegionLo = 0.3, RegionHi = 0.7, Density = 0.6;
	public int Seed = 1;
	/// <summary>The progression order written: 2 = RPCL (precinct raster order, layers innermost), 0 = LRCP not offered.</summary>
	public int Prog = 2;

	// results
	public long CodeBlocksInGeometry;
	public long CodeBlocksWithData;
	public long Packets;
	public long FileBytes;
}

/// <summary>
/// Writes a valid JPEG 2000 Part 1 codestream of any geometry without coding an image: every code-block of the middle of every band carries pseudo-random "codeword" bytes with passes, layers and lengths
/// chosen from a hash of its position, and every other code-block is absent. The packet headers are real (tag trees, pass counts, length fields, bit stuffing), so a decoder must parse them exactly to find
/// where the data of a block lies; what the bytes decode to is noise, but the same noise for every decoder that reads the headers right. A file with tens of millions of code-blocks needs memory only for
/// the tag trees of one precinct, and a few megabytes of disk.
/// </summary>
internal static class SynthJ2k
{
	private static ulong Mix(ulong x)
	{
		x += 0x9E3779B97F4A7C15UL;
		x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
		x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
		return x ^ (x >> 31);
	}

	private static ulong H(SynthSpec s, int res, int band, long gi, long gj, int salt)
	{
		ulong x = (ulong)s.Seed * 0x100000001B3UL;
		x = Mix(x ^ (ulong)(res * 8 + band));
		x = Mix(x ^ (ulong)gi);
		x = Mix(x ^ (ulong)gj * 31UL);
		return Mix(x ^ (ulong)salt);
	}

	private static int Ceil2(long a, int n) => (int)((a + (1L << n) - 1) >> n);

	private sealed class Band
	{
		public int Orient, X1, Y1; // origin is 0
		public int Mb;
		public int CbW, CbH; // code-block grid of the whole band
	}

	private sealed class Plan
	{
		public int FirstLayer, Nbps, Zbp, Passes;
		public int[] LayerPasses;
	}

	private static Plan PlanOf(SynthSpec s, Band b, int res, int band, int gi, int gj)
	{
		if (gi < (int)(s.RegionLo * b.CbW) || gi >= Math.Max((int)(s.RegionLo * b.CbW) + 1, (int)(s.RegionHi * b.CbW))) return null;
		if (gj < (int)(s.RegionLo * b.CbH) || gj >= Math.Max((int)(s.RegionLo * b.CbH) + 1, (int)(s.RegionHi * b.CbH))) return null;
		ulong h = H(s, res, band, gi, gj, 1);
		if ((h % 1000UL) >= (ulong)(s.Density * 1000)) return null;
		Plan p = new Plan();
		p.FirstLayer = (int)((h >> 12) % (ulong)s.Layers);
		p.Nbps = 2 + (int)((h >> 24) % 6UL);
		p.Zbp = b.Mb + 1 - p.Nbps;
		int total = 1 + (int)((h >> 33) % (ulong)(3 * p.Nbps - 2));
		p.Passes = total;
		p.LayerPasses = new int[s.Layers];
		int left = total;
		for (int l = p.FirstLayer; l < s.Layers && left > 0; l++)
		{
			int take = l == s.Layers - 1 ? left : (l == p.FirstLayer ? 1 + (int)(H(s, res, band, gi, gj, 100 + l) % (ulong)left) : (int)(H(s, res, band, gi, gj, 100 + l) % (ulong)(left + 1)));
			take = Math.Min(take, left);
			p.LayerPasses[l] = take;
			left -= take;
		}
		return p;
	}

	private static int LenOf(SynthSpec s, int res, int band, int gi, int gj, int layer, int passes) => passes + 1 + (int)(H(s, res, band, gi, gj, 200 + layer) % 40UL);

	/// <summary>The bytes of one code-block's contribution in a layer: noise without the value 0xFF (so that no marker can appear in it).</summary>
	private static void Noise(SynthSpec s, int res, int band, int gi, int gj, int layer, byte[] dst, int len)
	{
		ulong h = H(s, res, band, gi, gj, 300 + layer);
		for (int i = 0; i < len; i++)
		{
			h = Mix(h);
			dst[i] = (byte)(h % 255UL);
		}
	}

	// ---- bit writer with the bit-stuffing rule of packet headers ----
	private sealed class Bits
	{
		public readonly List<byte> Out = new List<byte>();
		private int _buf, _ct = 8;

		public void Put(int bit)
		{
			if (_ct == 0) ByteOut();
			_ct--;
			_buf |= bit << _ct;
		}

		public void Put(int value, int n)
		{
			for (int i = n - 1; i >= 0; i--) Put((value >> i) & 1);
		}

		private void ByteOut()
		{
			_buf = (_buf << 8) & 0xFFFF;
			_ct = _buf == 0xFF00 ? 7 : 8;
			Out.Add((byte)(_buf >> 8));
		}

		public void Flush()
		{
			ByteOut();
			if (_ct == 7) ByteOut();
		}

		public void Clear()
		{
			Out.Clear();
			_buf = 0;
			_ct = 8;
		}
	}

	/// <summary>The tag tree of the encoder (ISO/IEC 15444-1 B.10.2; the algorithm of OpenJPEG's tgt_encode), with the same remembered path as the decoder so that a huge empty band costs little.</summary>
	private sealed class EncTree
	{
		private readonly int _levels;
		private readonly int[] _w, _start;
		private readonly ushort[] _val, _low; // _low bit 15: the value of the node has been written
		private readonly int[] _px, _py, _plow;
		private bool _pathValid;
		private const int Inf = 0x7FFF;

		public EncTree(int w, int h)
		{
			List<int> ws = new List<int>();
			int cw = w, ch = h;
			long nodes = 0;
			while (true)
			{
				ws.Add(cw);
				nodes += (long)cw * ch;
				if (cw <= 1 && ch <= 1) break;
				cw = (cw + 1) / 2;
				ch = (ch + 1) / 2;
			}
			_levels = ws.Count;
			_w = ws.ToArray();
			_start = new int[_levels + 1];
			cw = w;
			ch = h;
			for (int i = 0; i < _levels; i++)
			{
				_start[i + 1] = _start[i] + cw * ch;
				cw = (cw + 1) / 2;
				ch = (ch + 1) / 2;
			}
			_val = new ushort[nodes];
			_low = new ushort[nodes];
			for (int i = 0; i < _val.Length; i++) _val[i] = Inf;
			_px = new int[_levels];
			_py = new int[_levels];
			_plow = new int[_levels];
		}

		public void SetValue(int x, int y, int v)
		{
			for (int lev = 0; lev < _levels; lev++)
			{
				int node = _start[lev] + (y >> lev) * _w[lev] + (x >> lev);
				if (_val[node] <= v) break;
				_val[node] = (ushort)v;
			}
		}

		public void BeginPacket() => _pathValid = false;

		/// <summary>Writes the bits that tell a decoder whether the value of the leaf is below the threshold (and the value when it is known and below).</summary>
		public void Encode(Bits bio, int x, int y, int threshold)
		{
			int top = _levels - 1;
			int lev = top, low = 0;
			if (_pathValid)
			{
				int diff = (x ^ _px[0]) | (y ^ _py[0]);
				int nb = 0;
				while (diff != 0)
				{
					diff >>= 1;
					nb++;
				}
				lev = nb == 0 ? 0 : nb - 1;
				if (lev > top) lev = top;
				low = lev == top ? 0 : _plow[lev + 1];
				if (lev == 0 && low >= threshold)
				{
					_px[0] = x;
					_py[0] = y;
					return;
				}
			}
			_pathValid = true;
			for (; lev >= 0; lev--)
			{
				int node = _start[lev] + (y >> lev) * _w[lev] + (x >> lev);
				int nl = _low[node] & 0x7FFF;
				if (low > nl) _low[node] = (ushort)((_low[node] & 0x8000) | low); else low = nl;
				while (low < threshold)
				{
					if (low >= _val[node])
					{
						if ((_low[node] & 0x8000) == 0)
						{
							bio.Put(1);
							_low[node] |= 0x8000;
						}
						break;
					}
					bio.Put(0);
					low++;
				}
				_low[node] = (ushort)((_low[node] & 0x8000) | low);
				_px[lev] = x >> lev;
				_py[lev] = y >> lev;
				_plow[lev] = low;
			}
		}
	}

	private static int FloorLog2(int v)
	{
		int n = 0;
		while (v > 1) { v >>= 1; n++; }
		return n;
	}

	private static void PutPasses(Bits bio, int n)
	{
		if (n == 1) bio.Put(0);
		else if (n == 2) bio.Put(2, 2);
		else if (n <= 5) { bio.Put(3, 2); bio.Put(n - 3, 2); }
		else if (n <= 36) { bio.Put(15, 4); bio.Put(n - 6, 5); }
		else { bio.Put(0x1FF, 9); bio.Put(n - 37, 7); }
	}

	private static void U16(Stream o, int v) { o.WriteByte((byte)(v >> 8)); o.WriteByte((byte)v); }
	private static void U32(Stream o, long v) { U16(o, (int)(v >> 16)); U16(o, (int)(v & 0xFFFF)); }

	/// <summary>Writes the codestream to <paramref name="path"/> and fills the counters of <paramref name="s"/>.</summary>
	public static void Write(SynthSpec s, string path)
	{
		int L = s.Levels;
		int[] pp = new int[L + 1];
		for (int r = 0; r <= L; r++) pp[r] = s.PrecinctExp == null ? 15 : s.PrecinctExp[r];
		bool precincts = s.PrecinctExp != null;
		s.CodeBlocksInGeometry = s.CodeBlocksWithData = s.Packets = 0;
		using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
		{
			Stream o = fs;
			U16(o, 0xFF4F);
			U16(o, 0xFF51);
			U16(o, 41);
			U16(o, 0);
			U32(o, s.Width); U32(o, s.Height); U32(o, 0); U32(o, 0);
			U32(o, s.Width); U32(o, s.Height); U32(o, 0); U32(o, 0);
			U16(o, 1);
			o.WriteByte((byte)((s.Prec - 1) | (s.Signed ? 0x80 : 0)));
			o.WriteByte(1); o.WriteByte(1);
			U16(o, 0xFF52);
			U16(o, 12 + (precincts ? L + 1 : 0));
			o.WriteByte((byte)(precincts ? 1 : 0));
			o.WriteByte((byte)s.Prog);
			U16(o, s.Layers);
			o.WriteByte(0);
			o.WriteByte((byte)L);
			o.WriteByte((byte)(s.Xcb - 2));
			o.WriteByte((byte)(s.Ycb - 2));
			o.WriteByte(0);
			o.WriteByte(1);
			if (precincts) for (int r = 0; r <= L; r++) o.WriteByte((byte)(pp[r] | (pp[r] << 4)));
			U16(o, 0xFF5C);
			U16(o, 3 + 3 * L + 1);
			o.WriteByte(2 << 5);
			for (int i = 0; i < 3 * L + 1; i++)
			{
				int gain = i == 0 ? 0 : ((i - 1) % 3 == 2 ? 2 : 1);
				o.WriteByte((byte)((s.Prec + gain) << 3));
			}
			U16(o, 0xFF90);
			U16(o, 10);
			U16(o, 0);
			U32(o, 0);
			o.WriteByte(0);
			o.WriteByte(1);
			U16(o, 0xFF93);

			Bits bio = new Bits();
			byte[] noise = new byte[4096];
			for (int r = 0; r <= L; r++)
			{
				int lev = L - r;
				int rw = Ceil2(s.Width, lev), rh = Ceil2(s.Height, lev);
				int nb = r == 0 ? 1 : 3;
				Band[] bands = new Band[nb];
				for (int b = 0; b < nb; b++)
				{
					Band bd = new Band { Orient = r == 0 ? 0 : b + 1 };
					if (r == 0) { bd.X1 = rw; bd.Y1 = rh; }
					else
					{
						int bl = L - r + 1;
						long half = 1L << (bl - 1);
						bd.X1 = Ceil2(s.Width - ((bd.Orient == 1 || bd.Orient == 3) ? half : 0), bl);
						bd.Y1 = Ceil2(s.Height - ((bd.Orient == 2 || bd.Orient == 3) ? half : 0), bl);
					}
					int idx = r == 0 ? 0 : 3 * (r - 1) + bd.Orient;
					int gain = bd.Orient == 0 ? 0 : (bd.Orient == 3 ? 2 : 1);
					bd.Mb = 2 + (s.Prec + gain) - 1;
					bd.CbW = Ceil2(bd.X1, s.Xcb);
					bd.CbH = Ceil2(bd.Y1, s.Ycb);
					s.CodeBlocksInGeometry += (long)bd.CbW * bd.CbH;
					bands[b] = bd;
				}
				int pw = Ceil2(rw, pp[r]), ph = Ceil2(rh, pp[r]);
				for (int pj = 0; pj < ph; pj++)
				{
					for (int pi = 0; pi < pw; pi++)
					{
						long px0 = (long)pi << pp[r], py0 = (long)pj << pp[r];
						long px1 = px0 + (1L << pp[r]), py1 = py0 + (1L << pp[r]);
						// per band: the code-block grid of this precinct
						int[] cx0 = new int[nb], cy0 = new int[nb], cw = new int[nb], ch = new int[nb];
						EncTree[] incl = new EncTree[nb], zbp = new EncTree[nb];
						Dictionary<long, int>[] lblock = new Dictionary<long, int>[nb];
						int xcb = Math.Min(s.Xcb, r == 0 ? pp[r] : pp[r] - 1), ycb = Math.Min(s.Ycb, r == 0 ? pp[r] : pp[r] - 1);
						for (int b = 0; b < nb; b++)
						{
							Band bd = bands[b];
							long ax0 = r == 0 ? px0 : px0 / 2, ay0 = r == 0 ? py0 : py0 / 2, ax1 = r == 0 ? px1 : px1 / 2, ay1 = r == 0 ? py1 : py1 / 2;
							int bx0 = (int)Math.Max(0, ax0), by0 = (int)Math.Max(0, ay0), bx1 = (int)Math.Min(bd.X1, ax1), by1 = (int)Math.Min(bd.Y1, ay1);
							if (bx1 > bx0 && by1 > by0)
							{
								cx0[b] = bx0 >> xcb;
								cy0[b] = by0 >> ycb;
								cw[b] = Ceil2(bx1, xcb) - cx0[b];
								ch[b] = Ceil2(by1, ycb) - cy0[b];
								incl[b] = new EncTree(cw[b], ch[b]);
								zbp[b] = new EncTree(cw[b], ch[b]);
								lblock[b] = new Dictionary<long, int>();
								// leaf values of the blocks that carry data
								int lo = (int)(s.RegionLo * bd.CbW), hi = Math.Max(lo + 1, (int)(s.RegionHi * bd.CbW));
								int loj = (int)(s.RegionLo * bd.CbH), hij = Math.Max(loj + 1, (int)(s.RegionHi * bd.CbH));
								int i0 = Math.Max(lo, cx0[b]), i1 = Math.Min(hi, cx0[b] + cw[b]);
								int j0 = Math.Max(loj, cy0[b]), j1 = Math.Min(hij, cy0[b] + ch[b]);
								for (int gj = j0; gj < j1; gj++)
								{
									for (int gi = i0; gi < i1; gi++)
									{
										Plan pl = PlanOf(s, bd, r, b, gi, gj);
										if (pl == null) continue;
										incl[b].SetValue(gi - cx0[b], gj - cy0[b], pl.FirstLayer);
										zbp[b].SetValue(gi - cx0[b], gj - cy0[b], pl.Zbp);
										s.CodeBlocksWithData++;
									}
								}
							}
						}
						for (int l = 0; l < s.Layers; l++)
						{
							bio.Clear();
							List<(int band, int gi, int gj, int len, int passes)> contrib = new List<(int, int, int, int, int)>();
							bio.Put(1);
							for (int b = 0; b < nb; b++)
							{
								if (incl[b] == null) continue;
								Band bd = bands[b];
								incl[b].BeginPacket();
								int lo = (int)(s.RegionLo * bd.CbW), hi = Math.Max(lo + 1, (int)(s.RegionHi * bd.CbW));
								int loj = (int)(s.RegionLo * bd.CbH), hij = Math.Max(loj + 1, (int)(s.RegionHi * bd.CbH));
								for (int j = 0; j < ch[b]; j++)
								{
									int gj = cy0[b] + j;
									bool rowIn = gj >= loj && gj < hij;
									for (int i = 0; i < cw[b]; i++)
									{
										int gi = cx0[b] + i;
										Plan pl = rowIn && gi >= lo && gi < hi ? PlanOf(s, bd, r, b, gi, gj) : null;
										if (pl != null && pl.FirstLayer < l)
										{
											int pa = pl.LayerPasses[l];
											bio.Put(pa > 0 ? 1 : 0);
											if (pa > 0) WriteContribution(s, bio, lblock[b], contrib, r, b, gi, gj, l, pa, pl, false, null, 0);
											continue;
										}
										incl[b].Encode(bio, i, j, l + 1);
										if (pl != null && pl.FirstLayer == l)
										{
											zbp[b].Encode(bio, i, j, 1 << 19);
											WriteContribution(s, bio, lblock[b], contrib, r, b, gi, gj, l, pl.LayerPasses[l], pl, true, null, 0);
										}
									}
								}
							}
							bio.Flush();
							s.Packets++;
							o.Write(bio.Out.ToArray(), 0, bio.Out.Count);
							foreach ((int band, int gi, int gj, int len, int passes) c in contrib)
							{
								if (noise.Length < c.len) noise = new byte[c.len];
								Noise(s, r, c.band, c.gi, c.gj, l, noise, c.len);
								o.Write(noise, 0, c.len);
							}
						}
					}
				}
			}
			U16(o, 0xFFD9);
			o.Flush();
			s.FileBytes = fs.Length;
		}
	}

	private static void WriteContribution(SynthSpec s, Bits bio, Dictionary<long, int> lblock, List<(int band, int gi, int gj, int len, int passes)> contrib, int res, int band, int gi, int gj, int layer, int passes, Plan pl, bool first, byte[] unused, int unused2)
	{
		long key = ((long)gj << 32) | (uint)gi;
		if (first) lblock[key] = 3;
		int lb = lblock[key];
		PutPasses(bio, passes);
		int len = LenOf(s, res, band, gi, gj, layer, passes);
		int fl = FloorLog2(passes);
		int need = FloorLog2(len) + 1;
		int incr = Math.Max(0, need - (lb + fl));
		for (int i = 0; i < incr; i++) bio.Put(1);
		bio.Put(0);
		lb += incr;
		lblock[key] = lb;
		bio.Put(len, lb + fl);
		contrib.Add((band, gi, gj, len, passes));
	}
}
