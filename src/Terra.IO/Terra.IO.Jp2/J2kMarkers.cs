using System;
using System.Collections.Generic;
using System.IO;

namespace Terra.IO.Jp2;

internal static class Mk
{
	public const int SOC = 0xFF4F, CAP = 0xFF50, SIZ = 0xFF51, COD = 0xFF52, COC = 0xFF53, TLM = 0xFF55, PLM = 0xFF57, PLT = 0xFF58, QCD = 0xFF5C, QCC = 0xFF5D,
		RGN = 0xFF5E, POC = 0xFF5F, PPM = 0xFF60, PPT = 0xFF61, CRG = 0xFF63, COM = 0xFF64, SOT = 0xFF90, SOP = 0xFF91, EPH = 0xFF92, SOD = 0xFF93, EOC = 0xFFD9;
}

/// <summary>Coding style of one component (COD / COC): decomposition levels, code-block size, code-block style, wavelet and precinct sizes.</summary>
internal sealed class CompCoding
{
	public int Levels;
	public int Xcb;
	public int Ycb;
	public int Style;
	public int Transform; // 0 = 9/7 irreversible, 1 = 5/3 reversible
	public int[] PPx = Array.Empty<int>();
	public int[] PPy = Array.Empty<int>();
}

/// <summary>Quantisation of one component (QCD / QCC).</summary>
internal sealed class QuantParams
{
	public int Style; // 0 none, 1 scalar derived, 2 scalar expounded
	public int Guard;
	public int[] Exp = Array.Empty<int>();
	public int[] Mant = Array.Empty<int>();
}

internal struct PocEntry
{
	public int Rs, Cs, Lye, Re, Ce, Prog;
}

/// <summary>The markers of one header level (the main header, or the first tile-part header of a tile).</summary>
internal sealed class HeaderSet
{
	public bool HasCod;
	public int Scod, Prog, Layers, Mct;
	public CompCoding Cod;
	public readonly Dictionary<int, CompCoding> Coc = new Dictionary<int, CompCoding>();
	public QuantParams Qcd;
	public readonly Dictionary<int, QuantParams> Qcc = new Dictionary<int, QuantParams>();
	public readonly Dictionary<int, int> Rgn = new Dictionary<int, int>();
	public readonly List<PocEntry> Poc = new List<PocEntry>();

	public bool Sop => (Scod & 2) != 0;
	public bool Eph => (Scod & 4) != 0;
}

internal static class J2kParse
{
	public static InvalidDataException Bad(string what) => new InvalidDataException("JPEG 2000: " + what);

	public static int U16(byte[] b, int o) => (b[o] << 8) | b[o + 1];

	public static long U32(byte[] b, int o) => ((long)b[o] << 24) | ((long)b[o + 1] << 16) | ((long)b[o + 2] << 8) | b[o + 3];

	/// <summary>Applies one header marker segment (the bytes after the length field) to a header set.</summary>
	public static void Apply(HeaderSet h, int marker, byte[] seg, int components)
	{
		switch (marker)
		{
			case Mk.COD:
				if (seg.Length < 10) throw Bad("COD marker too short");
				h.Scod = seg[0];
				h.Prog = seg[1];
				h.Layers = U16(seg, 2);
				h.Mct = seg[4];
				h.Cod = ParseSp(seg, 5, (seg[0] & 1) != 0);
				h.HasCod = true;
				if (h.Layers < 1) throw Bad("zero quality layers");
				if (h.Prog > 4) throw Bad("unknown progression order " + h.Prog);
				if (h.Mct > 1) throw new NotSupportedException("JPEG 2000 Part 2 multiple component transform (array based) is not supported");
				break;
			case Mk.COC:
			{
				int o = 0;
				int c = components < 257 ? seg[o++] : (seg[o++] << 8) | seg[o++];
				int scoc = seg[o++];
				if (c >= components) throw Bad("COC names a component that does not exist");
				h.Coc[c] = ParseSp(seg, o, (scoc & 1) != 0);
				break;
			}
			case Mk.QCD:
				h.Qcd = ParseQ(seg, 0);
				break;
			case Mk.QCC:
			{
				int o = 0;
				int c = components < 257 ? seg[o++] : (seg[o++] << 8) | seg[o++];
				if (c >= components) throw Bad("QCC names a component that does not exist");
				h.Qcc[c] = ParseQ(seg, o);
				break;
			}
			case Mk.RGN:
			{
				int o = 0;
				int c = components < 257 ? seg[o++] : (seg[o++] << 8) | seg[o++];
				int style = seg[o++];
				int shift = seg[o++];
				if (c < components && style == 0)
				{
					h.Rgn[c] = shift;
				}
				break;
			}
			case Mk.POC:
			{
				int step = components < 257 ? 7 : 9;
				for (int o = 0; o + step <= seg.Length; o += step)
				{
					PocEntry e = new PocEntry();
					int p = o;
					e.Rs = seg[p++];
					e.Cs = components < 257 ? seg[p++] : (seg[p++] << 8) | seg[p++];
					e.Lye = (seg[p++] << 8) | seg[p++];
					e.Re = seg[p++];
					e.Ce = components < 257 ? seg[p++] : (seg[p++] << 8) | seg[p++];
					e.Prog = seg[p++];
					if (e.Ce == 0) e.Ce = components < 257 ? 256 : 16384;
					if (e.Prog > 4) throw Bad("unknown progression order in POC");
					h.Poc.Add(e);
				}
				break;
			}
		}
	}

	public static CompCoding ParseSp(byte[] seg, int o, bool precincts)
	{
		if (o + 5 > seg.Length) throw Bad("coding style marker too short");
		CompCoding c = new CompCoding();
		c.Levels = seg[o++];
		if (c.Levels > 32) throw Bad("more than 32 decomposition levels");
		c.Xcb = (seg[o++] & 0xF) + 2;
		c.Ycb = (seg[o++] & 0xF) + 2;
		c.Style = seg[o++];
		c.Transform = seg[o++];
		if ((c.Style & 0x40) != 0) throw new NotSupportedException("High-Throughput JPEG 2000 (HTJ2K) code-blocks are not supported");
		if ((c.Style & 0x80) != 0) throw new NotSupportedException("JPEG 2000 Part 2 code-block style extensions are not supported");
		if (c.Transform > 1) throw new NotSupportedException("JPEG 2000 Part 2 arbitrary wavelet transforms are not supported");
		if (c.Xcb > 10 || c.Ycb > 10 || c.Xcb + c.Ycb > 12) throw Bad("code-block size out of range");
		c.PPx = new int[c.Levels + 1];
		c.PPy = new int[c.Levels + 1];
		for (int i = 0; i <= c.Levels; i++)
		{
			if (precincts)
			{
				if (o >= seg.Length) throw Bad("precinct sizes missing");
				int b = seg[o++];
				c.PPx[i] = b & 0xF;
				c.PPy[i] = b >> 4;
				if (i > 0 && (c.PPx[i] == 0 || c.PPy[i] == 0)) throw Bad("precinct size 1 at a resolution above the lowest");
			}
			else
			{
				c.PPx[i] = 15;
				c.PPy[i] = 15;
			}
		}
		return c;
	}

	public static QuantParams ParseQ(byte[] seg, int o)
	{
		if (o >= seg.Length) throw Bad("quantisation marker too short");
		int s = seg[o++];
		QuantParams q = new QuantParams { Style = s & 0x1F, Guard = s >> 5 };
		if (q.Style > 2) throw Bad("unknown quantisation style");
		List<int> exp = new List<int>();
		List<int> mant = new List<int>();
		if (q.Style == 0)
		{
			while (o < seg.Length)
			{
				exp.Add(seg[o++] >> 3);
				mant.Add(0);
			}
		}
		else
		{
			while (o + 1 < seg.Length)
			{
				int v = (seg[o] << 8) | seg[o + 1];
				o += 2;
				exp.Add(v >> 11);
				mant.Add(v & 0x7FF);
			}
		}
		if (exp.Count == 0) throw Bad("empty quantisation marker");
		q.Exp = exp.ToArray();
		q.Mant = mant.ToArray();
		return q;
	}
}
