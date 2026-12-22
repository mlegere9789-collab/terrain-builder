using System;
using System.Collections.Generic;

namespace Terra.IO.Jp2;

/// <summary>
/// Tag tree (ISO/IEC 15444-1 B.10.2) for precincts that hold hundreds of thousands to tens of millions of code-blocks. It reads the same bits and gives the same answers as <see cref="TagTree"/>, with
/// one byte per node and no storage at all for the leaves: the leaf of the inclusion tree keeps its state in the byte of its code-block (<see cref="CompactBand.St"/>), and the leaf of the zero
/// bit-plane tree is read in one go, so nothing of it needs to outlive the call. About 1.3 bytes per code-block for the two trees together instead of 16. The inclusion tree remembers the path of the
/// last leaf of the packet so that the next one (the next code-block in raster order) starts its walk at the first node that differs instead of at the root. Needs at most 127 quality layers.
/// </summary>
internal sealed class CompactTagTree
{
	private const byte Unknown = 0xFF;
	private readonly int _levels;
	private readonly int[] _w, _start;
	private readonly byte[] _val, _low;
	private readonly int[] _px, _py, _plow;
	private int _lx, _ly;
	private bool _pathValid;

	public CompactTagTree(int w, int h)
	{
		int cw = w, ch = h;
		int levels = 0;
		while (true)
		{
			levels++;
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
			// the nodes of level 0 (the leaves) are not stored: _start[1] is 0
			_start[i + 1] = i == 0 ? 0 : _start[i] + cw * ch;
			cw = (cw + 1) / 2;
			ch = (ch + 1) / 2;
		}
		int nodes = _start[levels];
		_val = new byte[nodes];
		_low = new byte[nodes];
		for (int i = 0; i < _val.Length; i++) _val[i] = Unknown;
		_px = new int[levels];
		_py = new int[levels];
		_plow = new int[levels];
	}

	/// <summary>The number of stored nodes (every node above the leaves) of a tree over a w x h grid of leaves.</summary>
	public static long InternalNodeCount(int w, int h)
	{
		long n = 0;
		int cw = w, ch = h;
		while (!(cw <= 1 && ch <= 1))
		{
			cw = (cw + 1) / 2;
			ch = (ch + 1) / 2;
			n += (long)cw * ch;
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

	/// <summary>
	/// The inclusion test of the code-block at (x,y), the k-th of the band: reads the bits that tell whether its first layer is below <paramref name="threshold"/> (= layer + 1) and returns true when it is.
	/// <paramref name="st"/>[k] holds the lower bound of the leaf (below 128) until the block is included.
	/// </summary>
	public bool DecodeIncl(PacketBits br, byte[] st, int k, int x, int y, int threshold)
	{
		int top = _levels - 1;
		int low = 0;
		if (top > 0)
		{
			int lev;
			if (!_pathValid)
			{
				_pathValid = true;
				lev = top;
			}
			else
			{
				// the nodes above the first level at which the coordinates differ from the previous leaf are the same nodes: their coordinates agree in every bit from that level up
				int diff = (x ^ _lx) | (y ^ _ly);
				int bits = 0;
				while (diff != 0)
				{
					diff >>= 1;
					bits++;
				}
				lev = bits == 0 ? 0 : bits - 1;
				if (lev >= top) lev = top;
				else low = _plow[lev + 1];
			}
			for (; lev >= 1; lev--)
			{
				int node = _start[lev] + (y >> lev) * _w[lev] + (x >> lev);
				int nl = _low[node];
				if (low > nl) _low[node] = (byte)low; else low = nl;
				int v = _val[node];
				while (low < threshold && low < v)
				{
					if (br.Bit() != 0) _val[node] = (byte)(v = low); else low++;
				}
				_low[node] = (byte)low;
				_px[lev] = x >> lev;
				_py[lev] = y >> lev;
				_plow[lev] = low;
			}
		}
		_lx = x;
		_ly = y;
		// a leaf whose parent is known to be at or above the threshold cannot be included, and nothing is read for it
		if (low >= threshold) return false;
		int leaf = st[k];
		if (leaf > low) low = leaf;
		while (low < threshold)
		{
			if (br.Bit() != 0) return true;
			low++;
		}
		st[k] = (byte)low;
		return false;
	}

	/// <summary>
	/// Reads the whole value of the leaf (x,y): the same bits as asking "is it below 1, below 2, below 3 ..." in turn (the way the standard reads the number of missing bit-planes), in one walk.
	/// Throws when the value is <paramref name="limit"/> or more.
	/// </summary>
	public int DecodeValue(PacketBits br, int x, int y, int limit)
	{
		int low = 0;
		for (int lev = _levels - 1; lev >= 1; lev--)
		{
			int node = _start[lev] + (y >> lev) * _w[lev] + (x >> lev);
			int nl = _low[node];
			if (low > nl) _low[node] = (byte)low; else low = nl;
			int v = _val[node];
			while (low < v)
			{
				if (low >= limit) throw J2kParse.Bad("zero bit-plane count out of range");
				if (br.Bit() != 0) _val[node] = (byte)(v = low); else low++;
			}
			_low[node] = (byte)low;
		}
		while (true)
		{
			if (low >= limit) throw J2kParse.Bad("zero bit-plane count out of range");
			if (br.Bit() != 0) return low;
			low++;
		}
	}
}

/// <summary>
/// The parse state of one band of a precinct with very many code-blocks: a byte per code-block that is, until the block is included, the lower bound of its first layer and afterwards the included flag
/// with the size of its length field; a byte for the passes of the current codeword segment (and one for the index of the segment when the code-block style makes several), and the two tag trees. Only the code-blocks that a window needs get a
/// <see cref="CodeBlock"/> object (<see cref="Rec"/>) with the file positions of their pieces. 3.3 bytes per code-block in the usual style.
/// </summary>
internal sealed class CompactBand
{
	public int Cw, Ch;
	/// <summary>Bit 7: included. Bits 0 to 6: the lower bound of the first layer before inclusion, the length-field size (Lblock) after it.</summary>
	public byte[] St;
	public byte[] SegPas;
	/// <summary>The index of the current segment; null when the code-block style never makes more than one (then it is always 0).</summary>
	public byte[] SegIdx;
	public bool MultiSegment;
	public CompactTagTree Incl, Zbp;
	public int Bx0, By0, Bx1, By1, Cx0, Cy0, Xcb, Ycb;
	/// <summary>The range of block columns and rows (end exclusive) whose pieces are kept; empty when I1 &lt;= I0.</summary>
	public int RI0, RI1, RJ0, RJ1;
	public Dictionary<int, CodeBlock> Rec;

	/// <summary>The bytes of the arrays and trees of a band of cw x ch code-blocks.</summary>
	public static long BytesFor(int cw, int ch, bool multiSegment) => (multiSegment ? 3L : 2L) * cw * ch + 2L * 2 * CompactTagTree.InternalNodeCount(cw, ch);

	public long Bytes => St == null ? 0 : BytesFor(Cw, Ch, MultiSegment);

	public void Allocate()
	{
		long n = (long)Cw * Ch;
		St = new byte[n];
		SegPas = new byte[n];
		SegIdx = MultiSegment ? new byte[n] : null;
		Incl = new CompactTagTree(Cw, Ch);
		Zbp = new CompactTagTree(Cw, Ch);
	}

	/// <summary>Frees the parse state (the precinct has had its last layer); the recorded code-blocks stay.</summary>
	public void Drop()
	{
		St = null;
		SegPas = null;
		SegIdx = null;
		Incl = null;
		Zbp = null;
	}

	public void Reset()
	{
		if (St == null) return;
		Array.Clear(St, 0, St.Length);
		Array.Clear(SegPas, 0, SegPas.Length);
		if (SegIdx != null) Array.Clear(SegIdx, 0, SegIdx.Length);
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
