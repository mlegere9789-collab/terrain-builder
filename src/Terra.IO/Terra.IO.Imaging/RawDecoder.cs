using System;

namespace Terra.IO.Imaging;

internal sealed class RawDecoder
{
	private byte[] _d = Array.Empty<byte>();

	private int _bp;

	private int _end;

	private int _ct;

	private int _c;

	public void Init(byte[] d, int off, int len)
	{
		_d = d;
		_bp = off;
		_end = off + len;
		_c = 0;
		_ct = 0;
	}

	public int Bit()
	{
		if (_ct == 0)
		{
			if (_c == 255)
			{
				int num = ((_bp < _end) ? _d[_bp] : byte.MaxValue);
				if (num > 143)
				{
					_c = 255;
					_ct = 8;
				}
				else
				{
					_c = num;
					_bp++;
					_ct = 7;
				}
			}
			else
			{
				_c = ((_bp < _end) ? _d[_bp] : byte.MaxValue);
				_bp++;
				_ct = 8;
			}
		}
		_ct--;
		return (_c >> _ct) & 1;
	}
}
