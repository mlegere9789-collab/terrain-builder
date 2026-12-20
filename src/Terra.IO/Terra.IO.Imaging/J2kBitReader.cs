using System.IO;

namespace Terra.IO.Imaging;

internal sealed class J2kBitReader
{
	private readonly byte[] _d;

	public int Pos;

	private int _buf;

	private int _ct;

	public J2kBitReader(byte[] d, int pos)
	{
		_d = d;
		Pos = pos;
	}

	private void ByteIn()
	{
		_buf = (_buf << 8) & 0xFFFF;
		_ct = ((_buf == 65280) ? 7 : 8);
		if (Pos >= _d.Length)
		{
			throw new InvalidDataException("JPEG 2000 packet header ends early");
		}
		_buf |= _d[Pos++];
	}

	public int Bit()
	{
		if (_ct == 0)
		{
			ByteIn();
		}
		_ct--;
		return (_buf >> _ct) & 1;
	}

	public int Bits(int n)
	{
		int num = 0;
		for (int i = 0; i < n; i++)
		{
			num = (num << 1) | Bit();
		}
		return num;
	}

	public void Align()
	{
		if ((_buf & 0xFF) == 255)
		{
			_ct = 7;
			ByteIn();
		}
		_ct = 0;
	}
}
