using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Terra.Core;

namespace Terra.IO.Jp2;

internal struct Rect
{
	public int X0, Y0, X1, Y1;
	public int W => Math.Max(0, X1 - X0);
	public int H => Math.Max(0, Y1 - Y0);
	public bool Empty => X1 <= X0 || Y1 <= Y0;

	public static Rect Of(int x0, int y0, int x1, int y1) => new Rect { X0 = x0, Y0 = y0, X1 = x1, Y1 = y1 };

	public static Rect Clip(Rect a, int bx0, int by0, int bx1, int by1) => Of(Math.Max(a.X0, bx0), Math.Max(a.Y0, by0), Math.Min(a.X1, bx1), Math.Min(a.Y1, by1));
}

/// <summary>Reconstruction of a region of a tile: code-blocks (Tier-1), dequantisation, inverse wavelet transform, component transform and level shift, for the resolution levels that a window needs.</summary>
internal sealed class RegionDecoder
{
	private const int MarginReversible = 2;
	private const int MarginIrreversible = 4;

	private readonly Stream _file;
	private readonly InflateBudget _budget;
	private readonly int _threads;

	public long CodeBlocksDecoded;
	public long BytesRead;

	public RegionDecoder(Stream file, InflateBudget budget, int threads)
	{
		_file = file;
		_budget = budget;
		_threads = Math.Max(1, threads);
	}

	/// <summary>The rectangle of the tile-component at resolution <paramref name="k"/> that the output window needs, per resolution (index 0..K); null where no data is needed.</summary>
	public static Rect[] NeedRects(TileComp tc, int reduce, Rect window, out Rect output)
	{
		int levels = tc.Cc.Levels;
		int kTop = levels - reduce;
		ResGeom top = tc.Res[kTop];
		output = Rect.Clip(window, top.X0, top.Y0, top.X1, top.Y1);
		Rect[] need = new Rect[kTop + 1];
		if (output.Empty) return need;
		int m = tc.Cc.Transform == 1 ? MarginReversible : MarginIrreversible;
		Rect r = output;
		for (int k = kTop; k >= 1; k--)
		{
			ResGeom rg = tc.Res[k];
			Rect e = Rect.Clip(Rect.Of(r.X0 - m, r.Y0 - m, r.X1 + m, r.Y1 + m), rg.X0, rg.Y0, rg.X1, rg.Y1);
			need[k] = e;
			r = Rect.Of(Geo.Ceil2(e.X0, 1), Geo.Ceil2(e.Y0, 1), Geo.Ceil2(e.X1, 1), Geo.Ceil2(e.Y1, 1));
		}
		need[0] = r;
		return need;
	}

	private sealed class BlockJob
	{
		public CodeBlock Cb;
		public TileComp Tc;
		public BandGeom Bg;
		public Rect BandRect;
		public int[] IOut;
		public float[] FOut;
		public T1Segment[] Segs;
	}

	/// <summary>Reconstructs the output rectangle of one tile-component. Returns the samples (before the level shift) as ints for the 5/3 transform or floats for 9/7.</summary>
	public void ReconstructComp(TileData td, TileComp tc, int reduce, Rect[] need, Rect output, out int[] ints, out float[] floats)
	{
		ints = null;
		floats = null;
		int kTop = tc.Cc.Levels - reduce;
		bool rev = tc.Cc.Transform == 1;
		if (output.Empty)
		{
			return;
		}
		// level 0: the LL band
		Rect r0 = need[0];
		int[] curI = null;
		float[] curF = null;
		DecodeBands(td, tc, 0, new[] { r0 }, rev, out int[][] bi, out float[][] bf);
		curI = rev ? bi[0] : null;
		curF = rev ? null : bf[0];
		Rect cur = r0;
		for (int k = 1; k <= kTop; k++)
		{
			Rect e = need[k];
			ResGeom rg = tc.Res[k];
			int w = e.W, h = e.H;
			// band rectangles (band coordinates) for HL, LH, HH
			Rect[] br = new Rect[3];
			for (int b = 0; b < 3; b++) br[b] = BandRect(rg.Bands[b], k, e);
			DecodeBands(td, tc, k, br, rev, out int[][] hi, out float[][] hf);
			long cells = (long)w * h;
			_budget.Take(cells * 4, "the samples of a resolution level");
			bool leftTrue = e.X0 == rg.X0, rightTrue = e.X1 == rg.X1, topTrue = e.Y0 == rg.Y0, botTrue = e.Y1 == rg.Y1;
			Rect nextRect = need[k] ;
			Rect outRect = k == kTop ? output : need[k + 1 <= kTop ? k + 1 : k];
			// the output of this level is what level k+1 needs as its LL (a part of its interleaved rectangle): LL range of need[k+1]
			Rect keep = k == kTop ? output : Rect.Of(Geo.Ceil2(need[k + 1].X0, 1), Geo.Ceil2(need[k + 1].Y0, 1), Geo.Ceil2(need[k + 1].X1, 1), Geo.Ceil2(need[k + 1].Y1, 1));
			if (rev)
			{
				int[] a = new int[cells];
				Interleave(a, e, curI, cur, 0, 0);
				for (int b = 0; b < 3; b++) Interleave(a, e, hi[b], br[b], (b + 1) & 1, (b + 1) >> 1);
				Dwt.Inverse53(a, w, h, e.X0, e.Y0, leftTrue, rightTrue, topTrue, botTrue);
				curI = Crop(a, e, keep);
			}
			else
			{
				float[] a = new float[cells];
				Interleave(a, e, curF, cur, 0, 0);
				for (int b = 0; b < 3; b++) Interleave(a, e, hf[b], br[b], (b + 1) & 1, (b + 1) >> 1);
				Dwt.Inverse97(a, w, h, e.X0, e.Y0, leftTrue, rightTrue, topTrue, botTrue);
				curF = Crop(a, e, keep);
			}
			cur = keep;
		}
		ints = curI;
		floats = curF;
	}

	/// <summary>The part of a band (band coordinates) that the rectangle <paramref name="e"/> of its resolution level needs: the rectangle itself for the lowest level, else the half of it that falls in the band, clipped to the band.</summary>
	public static Rect BandRect(BandGeom bg, int k, Rect e)
	{
		if (k == 0) return e;
		bool xHigh = bg.Orient == 1 || bg.Orient == 3;
		bool yHigh = bg.Orient == 2 || bg.Orient == 3;
		Rect q = Rect.Of(xHigh ? e.X0 >> 1 : Geo.Ceil2(e.X0, 1), yHigh ? e.Y0 >> 1 : Geo.Ceil2(e.Y0, 1), xHigh ? e.X1 >> 1 : Geo.Ceil2(e.X1, 1), yHigh ? e.Y1 >> 1 : Geo.Ceil2(e.Y1, 1));
		return Rect.Clip(q, bg.X0, bg.Y0, bg.X1, bg.Y1);
	}

	private static T[] Crop<T>(T[] src, Rect e, Rect keep)
	{
		T[] dst = new T[(long)keep.W * keep.H];
		int w = e.W;
		for (int y = 0; y < keep.H; y++)
		{
			Array.Copy(src, (long)(keep.Y0 - e.Y0 + y) * w + (keep.X0 - e.X0), dst, (long)y * keep.W, keep.W);
		}
		return dst;
	}

	/// <summary>Places the samples of a band rectangle into the interleaved array at (2i+px, 2j+py).</summary>
	private static void Interleave<T>(T[] dst, Rect e, T[] src, Rect sr, int px, int py)
	{
		if (src == null || sr.Empty) return;
		int w = e.W;
		for (int j = sr.Y0; j < sr.Y1; j++)
		{
			int y = 2 * j + py;
			if (y < e.Y0 || y >= e.Y1) continue;
			long row = (long)(y - e.Y0) * w;
			long srow = (long)(j - sr.Y0) * sr.W;
			for (int i = sr.X0; i < sr.X1; i++)
			{
				int x = 2 * i + px;
				if (x >= e.X0 && x < e.X1) dst[row + (x - e.X0)] = src[srow + (i - sr.X0)];
			}
		}
	}

	/// <summary>Decodes the code-blocks of the bands of resolution k that intersect the given band rectangles (one for k = 0, three for k &gt; 0).</summary>
	private void DecodeBands(TileData td, TileComp tc, int k, Rect[] rects, bool rev, out int[][] ints, out float[][] floats)
	{
		ResGeom rg = tc.Res[k];
		int nb = rg.Bands.Length;
		ints = new int[nb][];
		floats = new float[nb][];
		List<BlockJob> jobs = new List<BlockJob>();
		for (int b = 0; b < nb; b++)
		{
			Rect r = rects[b];
			long cells = (long)r.W * r.H;
			_budget.Take(cells * 4, "the coefficients of a band");
			if (rev) ints[b] = new int[cells]; else floats[b] = new float[cells];
			if (r.Empty) continue;
			BandGeom bg = rg.Bands[b];
			// precincts that can hold blocks of this rectangle: the band rectangle in resolution coordinates
			int sx = k == 0 ? 0 : 1;
			long rx0 = (long)r.X0 << sx, ry0 = (long)r.Y0 << sx, rx1 = ((long)r.X1 << sx), ry1 = ((long)r.Y1 << sx);
			int pi0 = (int)Math.Max(0, (rx0 >> rg.PPx) - (rg.X0 >> rg.PPx));
			int pi1 = (int)Math.Min(rg.Pw - 1, ((rx1 + 1) >> rg.PPx) - (rg.X0 >> rg.PPx));
			int pj0 = (int)Math.Max(0, (ry0 >> rg.PPy) - (rg.Y0 >> rg.PPy));
			int pj1 = (int)Math.Min(rg.Ph - 1, ((ry1 + 1) >> rg.PPy) - (rg.Y0 >> rg.PPy));
			for (int pj = pj0; pj <= pj1; pj++)
			{
				for (int pi = pi0; pi <= pi1; pi++)
				{
					int p = pj * rg.Pw + pi;
					if (!td.States.TryGetValue(J2kSequence.Key(tc.Index, k, p), out PrecinctState ps)) continue;
					PrecBand pb = ps.Bands[b];
					foreach (CodeBlock cb in pb.Kept())
					{
						if (!cb.Included || cb.SegCount == 0) continue;
						if (cb.X1 <= r.X0 || cb.X0 >= r.X1 || cb.Y1 <= r.Y0 || cb.Y0 >= r.Y1) continue;
						jobs.Add(new BlockJob { Cb = cb, Tc = tc, Bg = bg, BandRect = r, IOut = ints[b], FOut = floats[b] });
					}
				}
			}
		}
		// decode in batches so that the compressed bytes held at once stay bounded
		int i0 = 0;
		while (i0 < jobs.Count)
		{
			long bytes = 0;
			int i1 = i0;
			while (i1 < jobs.Count && (i1 - i0 < 2048) && bytes < (64L << 20))
			{
				bytes += LoadSegments(jobs[i1]);
				i1++;
			}
			DecodeBatch(jobs, i0, i1, rev);
			for (int j = i0; j < i1; j++) jobs[j].Segs = null;
			i0 = i1;
		}
	}

	private long LoadSegments(BlockJob job)
	{
		CodeBlock cb = job.Cb;
		int segs = cb.SegCount;
		T1Segment[] arr = new T1Segment[segs];
		int[] lens = new int[segs];
		for (int i = 0; i < cb.PieceCount; i++) lens[cb.PieceSeg[i]] += cb.PieceLen[i];
		long total = 0;
		for (int s = 0; s < segs; s++)
		{
			arr[s].Data = new byte[lens[s]];
			arr[s].Passes = cb.SegPasses[s];
			total += lens[s];
		}
		int[] fill = new int[segs];
		for (int i = 0; i < cb.PieceCount; i++)
		{
			int s = cb.PieceSeg[i];
			_file.Position = cb.PieceOff[i];
			int want = cb.PieceLen[i];
			int got = 0;
			while (got < want)
			{
				int n = _file.Read(arr[s].Data, fill[s] + got, want - got);
				if (n <= 0) break;
				got += n;
			}
			fill[s] += want;
			arr[s].Length = fill[s];
			BytesRead += got;
		}
		job.Segs = arr;
		return total;
	}

	private void DecodeBatch(List<BlockJob> jobs, int i0, int i1, bool rev)
	{
		int count = i1 - i0;
		if (count == 0) return;
		CodeBlocksDecoded += count;
		if (_threads <= 1 || count < 8)
		{
			Tier1Decoder t1 = new Tier1Decoder();
			for (int j = i0; j < i1; j++) DecodeOne(t1, jobs[j], rev);
			return;
		}
		Parallel.For(0, _threads, new ParallelOptions { MaxDegreeOfParallelism = _threads }, w =>
		{
			Tier1Decoder t1 = new Tier1Decoder();
			for (int j = i0 + w; j < i1; j += _threads) DecodeOne(t1, jobs[j], rev);
		});
	}

	private static void DecodeOne(Tier1Decoder t1, BlockJob job, bool rev)
	{
		CodeBlock cb = job.Cb;
		int w = cb.X1 - cb.X0, h = cb.Y1 - cb.Y0;
		int roi = job.Tc.Roi;
		int[] data = t1.Decode(w, h, job.Bg.Orient, cb.NumBps, roi, job.Tc.Cc.Style, job.Segs, cb.SegCount);
		Rect r = job.BandRect;
		int y0 = Math.Max(cb.Y0, r.Y0), y1 = Math.Min(cb.Y1, r.Y1);
		int x0 = Math.Max(cb.X0, r.X0), x1 = Math.Min(cb.X1, r.X1);
		float step = job.Bg.Step;
		for (int y = y0; y < y1; y++)
		{
			for (int x = x0; x < x1; x++)
			{
				int v = data[(y - cb.Y0) * w + (x - cb.X0)];
				if (roi > 0)
				{
					int mag = Math.Abs(v);
					if (mag >= (1 << roi))
					{
						mag >>= roi;
						v = v < 0 ? -mag : mag;
					}
				}
				long o = (long)(y - r.Y0) * r.W + (x - r.X0);
				if (rev) job.IOut[o] = v / 2; else job.FOut[o] = v * step;
			}
		}
	}
}

/// <summary>Inverse discrete wavelet transforms (5/3 reversible integer, 9/7 irreversible float) of a rectangle, with the boundary extension applied only at true tile boundaries.</summary>
internal static class Dwt
{
	private const float K = 1.230174104914001f;
	private const float InvK = 1f / 1.230174104914001f;
	private const float Alpha = -1.586134342059924f;
	private const float Beta = -0.052980118572961f;
	private const float Gamma = 0.882911075530934f;
	private const float Delta = 0.443506852043971f;
	private const int Pad = 4;

	private static int Mirror(long i, long a, long b)
	{
		long n = b - a;
		if (n == 1) return (int)a;
		long period = 2 * (n - 1);
		long m = (i - a) % period;
		if (m < 0) m += period;
		if (m >= n) m = period - m;
		return (int)(a + m);
	}

	public static void Inverse53(int[] a, int w, int h, int x0, int y0, bool left, bool right, bool top, bool bottom)
	{
		int[] buf = new int[Math.Max(w, h) + 2 * Pad + 2];
		for (int j = 0; j < h; j++) Lift53(a, (long)j * w, 1, w, x0, left, right, buf);
		for (int i = 0; i < w; i++) Lift53(a, i, w, h, y0, top, bottom, buf);
	}

	private static void Lift53(int[] a, long off, int stride, int n, int abs0, bool leftTrue, bool rightTrue, int[] buf)
	{
		if (n == 1)
		{
			if ((abs0 & 1) != 0) a[off] /= 2;
			return;
		}
		for (int i = 0; i < n; i++) buf[Pad + i] = a[off + (long)i * stride];
		Extend(buf, n, abs0, leftTrue, rightTrue);
		// buffer index b holds absolute position abs0 + b - Pad; parity of b follows from (abs0 - Pad)
		int par = (abs0 - Pad) & 1; // parity of absolute position at buffer index 0
		int lo = 1, hi = n + 2 * Pad - 1;
		for (int b = lo; b < hi; b++)
		{
			if (((b + par) & 1) == 0) buf[b] -= (buf[b - 1] + buf[b + 1] + 2) >> 2;
		}
		for (int b = lo + 1; b < hi - 1; b++)
		{
			if (((b + par) & 1) != 0) buf[b] += (buf[b - 1] + buf[b + 1]) >> 1;
		}
		for (int i = 0; i < n; i++) a[off + (long)i * stride] = buf[Pad + i];
	}

	private static void Extend<T>(T[] buf, int n, int abs0, bool leftTrue, bool rightTrue)
	{
		if (leftTrue)
		{
			for (int k = 1; k <= Pad; k++) buf[Pad - k] = buf[Pad + Mirror(abs0 - k, abs0, abs0 + n) - abs0];
		}
		if (rightTrue)
		{
			for (int k = 0; k < Pad; k++) buf[Pad + n + k] = buf[Pad + Mirror((long)abs0 + n + k, abs0, abs0 + n) - abs0];
		}
	}

	public static void Inverse97(float[] a, int w, int h, int x0, int y0, bool left, bool right, bool top, bool bottom)
	{
		float[] buf = new float[Math.Max(w, h) + 2 * Pad + 2];
		for (int j = 0; j < h; j++) Lift97(a, (long)j * w, 1, w, x0, left, right, buf);
		for (int i = 0; i < w; i++) Lift97(a, i, w, h, y0, top, bottom, buf);
	}

	private static void Lift97(float[] a, long off, int stride, int n, int abs0, bool leftTrue, bool rightTrue, float[] buf)
	{
		if (n == 1)
		{
			if ((abs0 & 1) != 0) a[off] /= 2f;
			return;
		}
		for (int i = 0; i < n; i++) buf[Pad + i] = a[off + (long)i * stride];
		Extend(buf, n, abs0, leftTrue, rightTrue);
		int par = (abs0 - Pad) & 1;
		int len = n + 2 * Pad;
		for (int b = 0; b < len; b++) buf[b] *= ((b + par) & 1) == 0 ? K : InvK;
		for (int b = 1; b < len - 1; b++) if (((b + par) & 1) == 0) buf[b] -= Delta * (buf[b - 1] + buf[b + 1]);
		for (int b = 2; b < len - 2; b++) if (((b + par) & 1) != 0) buf[b] -= Gamma * (buf[b - 1] + buf[b + 1]);
		for (int b = 3; b < len - 3; b++) if (((b + par) & 1) == 0) buf[b] -= Beta * (buf[b - 1] + buf[b + 1]);
		for (int b = 4; b < len - 4; b++) if (((b + par) & 1) != 0) buf[b] -= Alpha * (buf[b - 1] + buf[b + 1]);
		for (int i = 0; i < n; i++) a[off + (long)i * stride] = buf[Pad + i];
	}
}
