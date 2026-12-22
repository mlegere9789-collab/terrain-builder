using System;
using System.Collections.Generic;

namespace Terra.IO.Jp2;

/// <summary>
/// Tag tree (ISO/IEC 15444-1 B.10.2) with 16-bit nodes, for precincts that hold hundreds of thousands to tens of millions of code-blocks (a file written without precinct sizes has one precinct per
/// resolution). It gives the same answers and reads the same bits as <see cref="TagTree"/>; it needs 4 bytes per node instead of 8, and the inclusion tree remembers the path of the last leaf so that
/// the next leaf of the same packet (the next code-block in raster order) starts its walk at the first node that differs instead of at the root.
/// </summary>
internal sealed class CompactTagTree
{
	private const ushort Unknown = 0xFFFF;
	private readonly int _levels;
	private readonly int[] _w, _start;
	private readonly ushort[] _val, _low;
	private readonly int[] _px, _py, _plow;
	private bool _pathValid;

	public CompactTagTree(int w, int h)
	{
		int cw = w, ch = h;
		int levels = 0;
		long nodes = 0;
		while (true)
		{
			levels++;
			nodes += (long)cw * ch;
			if (cw <= 1 && ch <= 1) break;
			cw = (cw + 1) / 2;
			ch = (ch + 1) / 2;
		}
		_levels = levels;
		_w = new int[levels];
		_start = new int[levels + 1];
		cw = w;
		ch = h;
		for (int i = 0; i < levels; i++)
		{
			_w[i] = cw;
			_start[i + 1] = _start[i] + cw * ch;
			cw = (cw + 1) / 2;
			ch = (ch + 1) / 2;
		}
		_val = new ushort[nodes];
		_low = new ushort[nodes];
		for (int i = 0; i < _val.Length; i++) _val[i] = Unknown;
		_px = new int[levels];
		_py = new int[levels];
		_plow = new int[levels];
	}

	/// <summary>The number of nodes of a tree over a w x h grid of leaves.</summary>
	public static long NodeCount(int w, int h)
	{
		long n = 0;
		int cw = w, ch = h;
		while (true)
		{
			n += (long)cw * ch;
			if (cw <= 1 && ch <= 1) break;
			cw = (cw + 1) / 2;
			ch = (ch + 1) / 2;
		}
		return n;
	}

	public void Reset()
	{
		Array.Clear(_low, 0, _low.Length);
		for (int i = 0; i < _val.Length; i++) _val[i] = Unknown;
		_pathValid = false;
	}

	/// <summary>Starts a packet (a new threshold): the remembered path is forgotten.</summary>
	public void BeginPacket() => _pathValid = false;

	/// <summary>Reads as many bits as needed to know whether the value of leaf (x,y) is below <paramref name="threshold"/>; true when it is. No path memory (for the zero bit-plane tree).</summary>
	public bool Decode(PacketBits br, int x, int y, int threshold)
	{
		int low = 0;
		for (int lev = _levels - 1; lev >= 0; lev--)
		{
			int node = _start[lev] + (y >> lev) * _w[lev] + (x >> lev);
			int nl = _low[node];
			if (low > nl) _low[node] = (ushort)low; else low = nl;
			ushort v = _val[node];
			while (low < threshold && low < v)
			{
				if (br.Bit() != 0) _val[node] = v = (ushort)low; else low++;
			}
			_low[node] = (ushort)low;
		}
		return _val[_start[0] + y * _w[0] + x] < threshold;
	}

	/// <summary>
	/// The same answer as <see cref="Decode"/> for the leaves of one packet visited in any order that keeps neighbours together (raster order): the nodes above the first one that differs from the
	/// previous leaf were settled by that leaf for the same threshold, so they read no bit and change nothing; a leaf whose parent is already known to be at or above the threshold is not included
	/// and nothing is read for it.
	/// </summary>
	public bool DecodeIncl(PacketBits br, int x, int y, int threshold)
	{
		int top = _levels - 1;
		int lev, low;
		if (!_pathValid)
		{
			_pathValid = true;
			lev = top;
			low = 0;
		}
		else
		{
			// the nodes above the first level at which the coordinates differ from the previous leaf are the same nodes: their coordinates agree in every bit from that level up
			int diff = (x ^ _px[0]) | (y ^ _py[0]);
			int bits = 0;
			while (diff != 0)
			{
				diff >>= 1;
				bits++;
			}
			lev = bits == 0 ? 0 : bits - 1;
			if (lev > top) lev = top;
			low = lev == top ? 0 : _plow[lev + 1];
			if (lev == 0 && low >= threshold)
			{
				_px[0] = x;
				_py[0] = y;
				return false;
			}
		}
		for (; lev >= 0; lev--)
		{
			int node = _start[lev] + (y >> lev) * _w[lev] + (x >> lev);
			int nl = _low[node];
			if (low > nl) _low[node] = (ushort)low; else low = nl;
			ushort v = _val[node];
			while (low < threshold && low < v)
			{
				if (br.Bit() != 0) _val[node] = v = (ushort)low; else low++;
			}
			_low[node] = (ushort)low;
			_px[lev] = x >> lev;
			_py[lev] = y >> lev;
			_plow[lev] = low;
		}
		return _val[_start[0] + y * _w[0] + x] < threshold;
	}
}

/// <summary>
/// The parse state of one band of a precinct with very many code-blocks: three bytes per code-block (included flag with the length-field size, index of the current codeword segment, passes in it) and
/// the two tag trees. Only the code-blocks that a window needs get a <see cref="CodeBlock"/> object (<see cref="Rec"/>) with the file positions of their pieces.
/// </summary>
internal sealed class CompactBand
{
	public int Cw, Ch;
	public byte[] St, SegIdx, SegPas;
	public CompactTagTree Incl, Zbp;
	public int Bx0, By0, Bx1, By1, Cx0, Cy0, Xcb, Ycb;
	/// <summary>The range of block columns and rows (end exclusive) whose pieces are kept; empty when I1 &lt;= I0.</summary>
	public int RI0, RI1, RJ0, RJ1;
	public Dictionary<int, CodeBlock> Rec;

	/// <summary>The bytes of the arrays and trees of a band of cw x ch code-blocks.</summary>
	public static long BytesFor(int cw, int ch) => 3L * cw * ch + 2L * 4 * CompactTagTree.NodeCount(cw, ch);

	public long Bytes => St == null ? 0 : BytesFor(Cw, Ch);

	public void Allocate()
	{
		long n = (long)Cw * Ch;
		St = new byte[n];
		SegIdx = new byte[n];
		SegPas = new byte[n];
		Incl = new CompactTagTree(Cw, Ch);
		Zbp = new CompactTagTree(Cw, Ch);
	}

	/// <summary>Frees the parse state (the precinct has had its last layer); the recorded code-blocks stay.</summary>
	public void Drop()
	{
		St = null;
		SegIdx = null;
		SegPas = null;
		Incl = null;
		Zbp = null;
	}

	public void Reset()
	{
		if (St == null) return;
		Array.Clear(St, 0, St.Length);
		Array.Clear(SegIdx, 0, SegIdx.Length);
		Array.Clear(SegPas, 0, SegPas.Length);
		Incl.Reset();
		Zbp.Reset();
		Rec = null;
		RI0 = RI1 = RJ0 = RJ1 = 0;
	}

	/// <summary>Sets the range of code-blocks to keep from a rectangle in band coordinates (a code-block is kept when it intersects the rectangle, the same test as the decoder's).</summary>
	public void SetRecordRect(int rx0, int ry0, int rx1, int ry1)
	{
		RI0 = RI1 = RJ0 = RJ1 = 0;
		int x0 = Math.Max(rx0, Bx0), x1 = Math.Min(rx1, Bx1), y0 = Math.Max(ry0, By0), y1 = Math.Min(ry1, By1);
		if (x1 <= x0 || y1 <= y0) return;
		RI0 = (x0 >> Xcb) - Cx0;
		RI1 = Geo.Ceil2(x1, Xcb) - Cx0;
		RJ0 = (y0 >> Ycb) - Cy0;
		RJ1 = Geo.Ceil2(y1, Ycb) - Cy0;
	}

	public void RecordAll()
	{
		RI0 = 0;
		RI1 = Cw;
		RJ0 = 0;
		RJ1 = Ch;
	}

	public CodeBlock NewBlock(int i, int j)
	{
		return new CodeBlock
		{
			X0 = Math.Max(Bx0, (Cx0 + i) << Xcb),
			X1 = Math.Min(Bx1, (Cx0 + i + 1) << Xcb),
			Y0 = Math.Max(By0, (Cy0 + j) << Ycb),
			Y1 = Math.Min(By1, (Cy0 + j + 1) << Ycb)
		};
	}
}
