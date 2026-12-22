using System;

namespace Terra.IO.Jp2;

/// <summary>One codeword segment of a code-block: its bytes and how many coding passes it holds.</summary>
internal struct T1Segment
{
	public byte[] Data;
	public int Length;
	public int Passes;
}

/// <summary>
/// EBCOT Tier-1 decoder of one code-block: significance propagation, magnitude refinement and cleanup passes with the MQ decoder, and all six code-block style flags
/// (bypass, reset, termall, vertically causal, predictable termination, segmentation symbols).
/// The result is sign-magnitude in an int with ONE extra fractional bit (value = data / 2; the half is the mid-point reconstruction of the last decoded bit-plane).
/// </summary>
internal sealed class Tier1Decoder
{
	public const int StyleBypass = 1;
	public const int StyleReset = 2;
	public const int StyleTermAll = 4;
	public const int StyleVertCausal = 8;
	public const int StylePredTerm = 16;
	public const int StyleSegSym = 32;

	private const int SigNE = 1, SigSE = 2, SigSW = 4, SigNW = 8, SigN = 16, SigE = 32, SigS = 64, SigW = 128;
	private const int SgnN = 256, SgnE = 512, SgnS = 1024, SgnW = 2048;
	private const int Sig = 4096, Refined = 8192, Visited = 16384;

	private static readonly byte[][] Zc = BuildZc();
	private static readonly byte[] ScCtxTable = new byte[256];
	private static readonly byte[] ScXorTable = new byte[256];

	private readonly MqDecoder _mq = new MqDecoder();
	private readonly RawDecoder _raw = new RawDecoder();
	private int[] _flags = new int[0];
	private int[] _data = new int[0];
	private int _w, _h, _fw;
	private byte[] _zc = Zc[0];
	private bool _vsc;

	static Tier1Decoder()
	{
		// sign context index = (sigW,sgnW,sigE,sgnE,sigN,sgnN,sigS,sgnS) packed as 8 bits: bit pairs (sig,sgn)
		for (int i = 0; i < 256; i++)
		{
			int h = Contribution(i, 0) + Contribution(i, 2);
			int v = Contribution(i, 4) + Contribution(i, 6);
			h = Math.Max(-1, Math.Min(1, h));
			v = Math.Max(-1, Math.Min(1, v));
			int ctx, xor;
			if (h == 1) { ctx = v == 0 ? 12 : (v == 1 ? 13 : 11); xor = 0; }
			else if (h == 0) { ctx = v == 0 ? 9 : 10; xor = v == -1 ? 1 : 0; }
			else { ctx = v == 0 ? 12 : (v == 1 ? 11 : 13); xor = 1; }
			ScCtxTable[i] = (byte)ctx;
			ScXorTable[i] = (byte)xor;
		}
	}

	private static int Contribution(int packed, int shift)
	{
		bool sig = ((packed >> shift) & 1) != 0;
		bool neg = ((packed >> (shift + 1)) & 1) != 0;
		return sig ? (neg ? -1 : 1) : 0;
	}

	private static byte[][] BuildZc()
	{
		byte[][] zc = new byte[4][];
		for (int orient = 0; orient < 4; orient++)
		{
			zc[orient] = new byte[256];
			for (int f = 0; f < 256; f++)
			{
				int h = (((f & SigW) != 0) ? 1 : 0) + (((f & SigE) != 0) ? 1 : 0);
				int v = (((f & SigN) != 0) ? 1 : 0) + (((f & SigS) != 0) ? 1 : 0);
				int d = (((f & SigNE) != 0) ? 1 : 0) + (((f & SigSE) != 0) ? 1 : 0) + (((f & SigSW) != 0) ? 1 : 0) + (((f & SigNW) != 0) ? 1 : 0);
				int ctx;
				if (orient == 3)
				{
					int hv = h + v;
					if (d >= 3) ctx = 8;
					else if (d == 2) ctx = hv >= 1 ? 7 : 6;
					else if (d == 1) ctx = hv >= 2 ? 5 : (hv == 1 ? 4 : 3);
					else ctx = hv >= 2 ? 2 : (hv == 1 ? 1 : 0);
				}
				else
				{
					if (orient == 1) { int t = h; h = v; v = t; }
					if (h == 2) ctx = 8;
					else if (h == 1) ctx = v >= 1 ? 7 : (d >= 1 ? 6 : 5);
					else if (v == 2) ctx = 4;
					else if (v == 1) ctx = 3;
					else ctx = d >= 2 ? 2 : (d == 1 ? 1 : 0);
				}
				zc[orient][f] = (byte)ctx;
			}
		}
		return zc;
	}

	private void SetSignificant(int idx, int y, bool neg)
	{
		int fw = _fw;
		bool noNorth = _vsc && (y & 3) == 0;
		_flags[idx] |= Sig;
		if (!noNorth)
		{
			_flags[idx - fw] |= SigS | (neg ? SgnS : 0);
			_flags[idx - fw - 1] |= SigSE;
			_flags[idx - fw + 1] |= SigSW;
		}
		_flags[idx + fw] |= SigN | (neg ? SgnN : 0);
		_flags[idx - 1] |= SigE | (neg ? SgnE : 0);
		_flags[idx + 1] |= SigW | (neg ? SgnW : 0);
		_flags[idx + fw - 1] |= SigNE;
		_flags[idx + fw + 1] |= SigNW;
	}

	private int SignContext(int f, out int xor)
	{
		// pack (W sig, W sgn, E sig, E sgn, N sig, N sgn, S sig, S sgn) as 8 bits
		int p = (((f & SigW) != 0) ? 1 : 0) | (((f & SgnW) != 0) ? 2 : 0)
			| (((f & SigE) != 0) ? 4 : 0) | (((f & SgnE) != 0) ? 8 : 0)
			| (((f & SigN) != 0) ? 16 : 0) | (((f & SgnN) != 0) ? 32 : 0)
			| (((f & SigS) != 0) ? 64 : 0) | (((f & SgnS) != 0) ? 128 : 0);
		xor = ScXorTable[p];
		return ScCtxTable[p];
	}

	/// <summary>Decodes a code-block of w x h samples of a band of orientation <paramref name="orient"/> (0 LL, 1 HL, 2 LH, 3 HH). <paramref name="numBps"/> is the number of magnitude bit-planes (without ROI shift).</summary>
	public int[] Decode(int w, int h, int orient, int numBps, int roiShift, int style, T1Segment[] segs, int segCount)
	{
		_w = w;
		_h = h;
		_fw = w + 2;
		int flagCount = (w + 2) * (h + 2);
		if (_flags.Length < flagCount)
		{
			_flags = new int[flagCount];
		}
		else
		{
			Array.Clear(_flags, 0, flagCount);
		}
		_data = new int[w * h];
		_zc = Zc[orient];
		_vsc = (style & StyleVertCausal) != 0;
		bool lazy = (style & StyleBypass) != 0;
		bool reset = (style & StyleReset) != 0;
		bool segsym = (style & StyleSegSym) != 0;
		_mq.ResetContexts();
		int bpnoPlusOne = roiShift + numBps;
		int passType = 2;
		for (int s = 0; s < segCount; s++)
		{
			T1Segment seg = segs[s];
			bool raw = lazy && bpnoPlusOne <= numBps - 4 && passType < 2;
			if (raw)
			{
				_raw.Init(seg.Data, 0, seg.Length);
			}
			else
			{
				_mq.Init(seg.Data, 0, seg.Length);
			}
			for (int p = 0; p < seg.Passes && bpnoPlusOne >= 1; p++)
			{
				switch (passType)
				{
					case 0: SigPass(bpnoPlusOne, raw); break;
					case 1: RefPass(bpnoPlusOne, raw); break;
					default:
						CleanPass(bpnoPlusOne);
						if (segsym)
						{
							for (int k = 0; k < 4; k++)
							{
								_mq.Decode(MqDecoder.CtxUni);
							}
						}
						break;
				}
				if (reset)
				{
					_mq.ResetContexts();
				}
				if (++passType == 3)
				{
					passType = 0;
					bpnoPlusOne--;
				}
			}
		}
		return _data;
	}

	private void SigPass(int bpno, bool raw)
	{
		int one = 1 << bpno;
		int half = one >> 1;
		int oneplushalf = one | half;
		for (int i = 0; i < _h; i += 4)
		{
			int rows = Math.Min(4, _h - i);
			for (int j = 0; j < _w; j++)
			{
				for (int k = i; k < i + rows; k++)
				{
					int idx = (k + 1) * _fw + j + 1;
					int f = _flags[idx];
					if ((f & (Sig | Visited)) != 0 || (f & 0xFF) == 0)
					{
						continue;
					}
					int bit = raw ? _raw.Bit() : _mq.Decode(_zc[f & 0xFF]);
					if (bit != 0)
					{
						int neg;
						if (raw)
						{
							neg = _raw.Bit();
						}
						else
						{
							int ctx = SignContext(f, out int xor);
							neg = _mq.Decode(ctx) ^ xor;
						}
						_data[k * _w + j] = neg != 0 ? -oneplushalf : oneplushalf;
						SetSignificant(idx, k, neg != 0);
					}
					_flags[idx] |= Visited;
				}
			}
		}
	}

	private void RefPass(int bpno, bool raw)
	{
		int one = 1 << bpno;
		int poshalf = one >> 1;
		for (int i = 0; i < _h; i += 4)
		{
			int rows = Math.Min(4, _h - i);
			for (int j = 0; j < _w; j++)
			{
				for (int k = i; k < i + rows; k++)
				{
					int idx = (k + 1) * _fw + j + 1;
					int f = _flags[idx];
					if ((f & (Sig | Visited)) != Sig)
					{
						continue;
					}
					int bit;
					if (raw)
					{
						bit = _raw.Bit();
					}
					else
					{
						int ctx = (f & Refined) != 0 ? 16 : ((f & 0xFF) != 0 ? 15 : 14);
						bit = _mq.Decode(ctx);
					}
					int t = bit != 0 ? poshalf : -poshalf;
					int di = k * _w + j;
					_data[di] += _data[di] < 0 ? -t : t;
					_flags[idx] |= Refined;
				}
			}
		}
	}

	private void CleanPass(int bpno)
	{
		int one = 1 << bpno;
		int half = one >> 1;
		int oneplushalf = one | half;
		for (int i = 0; i < _h; i += 4)
		{
			for (int j = 0; j < _w; j++)
			{
				int start = i;
				if (i + 3 < _h)
				{
					bool agg = true;
					for (int k = i; k < i + 4; k++)
					{
						if ((_flags[(k + 1) * _fw + j + 1] & (Sig | Visited | 0xFF)) != 0)
						{
							agg = false;
							break;
						}
					}
					if (agg)
					{
						if (_mq.Decode(MqDecoder.CtxRun) == 0)
						{
							continue;
						}
						int runlen = (_mq.Decode(MqDecoder.CtxUni) << 1) | _mq.Decode(MqDecoder.CtxUni);
						int ky = i + runlen;
						int idx0 = (ky + 1) * _fw + j + 1;
						int ctx0 = SignContext(_flags[idx0], out int xor0);
						int neg0 = _mq.Decode(ctx0) ^ xor0;
						_data[ky * _w + j] = neg0 != 0 ? -oneplushalf : oneplushalf;
						SetSignificant(idx0, ky, neg0 != 0);
						start = ky + 1;
					}
				}
				int end = Math.Min(i + 4, _h);
				for (int k = start; k < end; k++)
				{
					int idx = (k + 1) * _fw + j + 1;
					int f = _flags[idx];
					if ((f & (Sig | Visited)) == 0 && _mq.Decode(_zc[f & 0xFF]) != 0)
					{
						int ctx = SignContext(f, out int xor);
						int neg = _mq.Decode(ctx) ^ xor;
						_data[k * _w + j] = neg != 0 ? -oneplushalf : oneplushalf;
						SetSignificant(idx, k, neg != 0);
					}
				}
			}
		}
		int n = (_w + 2) * (_h + 2);
		for (int m = 0; m < n; m++)
		{
			_flags[m] &= ~Visited;
		}
	}
}
