using System;

namespace Terra.IO.Jp2;

/// <summary>
/// The MQ arithmetic decoder of JPEG 2000 Part 1 (ISO/IEC 15444-1 Annex C), with the 19 contexts of the EBCOT coder, and the raw (bypass) bit reader.
/// Pure managed code: no native library, no unsafe code.
/// </summary>
internal sealed class MqDecoder
{
	private static readonly int[] Qe =
	{
		0x5601, 0x3401, 0x1801, 0x0AC1, 0x0521, 0x0221, 0x5601, 0x5401, 0x4801, 0x3801,
		0x3001, 0x2401, 0x1C01, 0x1601, 0x5601, 0x5401, 0x5101, 0x4801, 0x3801, 0x3401,
		0x3001, 0x2801, 0x2401, 0x2201, 0x1C01, 0x1801, 0x1601, 0x1401, 0x1201, 0x1101,
		0x0AC1, 0x09C1, 0x08A1, 0x0521, 0x0441, 0x02A1, 0x0221, 0x0141, 0x0111, 0x0085,
		0x0049, 0x0025, 0x0015, 0x0009, 0x0005, 0x0001, 0x5601
	};

	private static readonly byte[] Nmps =
	{
		1, 2, 3, 4, 5, 38, 7, 8, 9, 10, 11, 12, 13, 29, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32,
		33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 45, 46
	};

	private static readonly byte[] Nlps =
	{
		1, 6, 9, 12, 29, 33, 6, 14, 14, 14, 17, 18, 20, 21, 14, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29,
		30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 46
	};

	private static readonly byte[] Switch =
	{
		1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
		0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0
	};

	public const int CtxRun = 17;
	public const int CtxUni = 18;

	private byte[] _d = Array.Empty<byte>();
	private int _bp;
	private int _end;
	private uint _c;
	private uint _a;
	private int _ct;
	private readonly byte[] _state = new byte[19];
	private readonly byte[] _mps = new byte[19];

	public void ResetContexts()
	{
		Array.Clear(_state, 0, _state.Length);
		Array.Clear(_mps, 0, _mps.Length);
		_state[0] = 4;
		_state[CtxRun] = 3;
		_state[CtxUni] = 46;
	}

	public void Init(byte[] data, int off, int len)
	{
		_d = data;
		_bp = off;
		_end = off + len;
		_c = (uint)((len == 0 ? 0xFF : data[_bp]) << 16);
		ByteIn();
		_c <<= 7;
		_ct -= 7;
		_a = 0x8000;
	}

	private int At(int i) => i >= _end ? 0xFF : _d[i];

	private void ByteIn()
	{
		int cur = At(_bp);
		int next = At(_bp + 1);
		if (cur == 0xFF)
		{
			if (next > 0x8F)
			{
				_c += 0xFF00;
				_ct = 8;
			}
			else
			{
				_bp++;
				_c += (uint)(next << 9);
				_ct = 7;
			}
		}
		else
		{
			_bp++;
			_c += (uint)(next << 8);
			_ct = 8;
		}
	}

	public int Decode(int cx)
	{
		int st = _state[cx];
		uint qe = (uint)Qe[st];
		int d;
		_a -= qe;
		if ((_c >> 16) < qe)
		{
			if (_a < qe)
			{
				_a = qe;
				d = _mps[cx];
				_state[cx] = Nmps[st];
			}
			else
			{
				_a = qe;
				d = 1 - _mps[cx];
				if (Switch[st] != 0)
				{
					_mps[cx] = (byte)(1 - _mps[cx]);
				}
				_state[cx] = Nlps[st];
			}
			Renorm();
		}
		else
		{
			_c -= qe << 16;
			if ((_a & 0x8000) == 0)
			{
				if (_a < qe)
				{
					d = 1 - _mps[cx];
					if (Switch[st] != 0)
					{
						_mps[cx] = (byte)(1 - _mps[cx]);
					}
					_state[cx] = Nlps[st];
				}
				else
				{
					d = _mps[cx];
					_state[cx] = Nmps[st];
				}
				Renorm();
			}
			else
			{
				d = _mps[cx];
			}
		}
		return d;
	}

	private void Renorm()
	{
		do
		{
			if (_ct == 0)
			{
				ByteIn();
			}
			_a <<= 1;
			_c <<= 1;
			_ct--;
		}
		while (_a < 0x8000);
	}
}

/// <summary>The raw bit reader of the selective arithmetic-coding bypass mode (an 0xFF byte is followed by a byte of 7 bits).</summary>
internal sealed class RawDecoder
{
	private byte[] _d = Array.Empty<byte>();
	private int _bp;
	private int _end;
	private int _c;
	private int _ct;

	public void Init(byte[] data, int off, int len)
	{
		_d = data;
		_bp = off;
		_end = off + len;
		_c = 0;
		_ct = 0;
	}

	public int Bit()
	{
		if (_ct == 0)
		{
			if (_c == 0xFF)
			{
				if (_bp >= _end || _d[_bp] > 0x8F)
				{
					_c = 0xFF;
					_ct = 8;
				}
				else
				{
					_c = _d[_bp++];
					_ct = 7;
				}
			}
			else if (_bp >= _end)
			{
				_c = 0xFF;
				_ct = 8;
			}
			else
			{
				_c = _d[_bp++];
				_ct = 8;
			}
		}
		_ct--;
		return (_c >> _ct) & 1;
	}
}
