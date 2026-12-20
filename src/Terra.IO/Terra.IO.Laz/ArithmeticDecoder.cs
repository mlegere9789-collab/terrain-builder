using System.IO;

namespace Terra.IO.Laz;

internal sealed class ArithmeticDecoder
{
	private byte[] _buf;

	private int _pos;

	private int _end;

	private uint _value;

	private uint _length;

	public int Position => _pos;

	public ArithmeticDecoder(byte[] buf, int start, int end)
	{
		_buf = buf;
		_pos = start;
		_end = end;
		_length = uint.MaxValue;
	}

	public void Reset(byte[] buf, int start, int end)
	{
		_buf = buf;
		_pos = start;
		_end = end;
		_value = 0u;
		_length = uint.MaxValue;
	}

	private byte NextByte()
	{
		if (_pos >= _end)
		{
			throw new EndOfStreamException("LAZ arithmetic stream ended early");
		}
		return _buf[_pos++];
	}

	public void ReadInitBytes()
	{
		_value = (uint)(NextByte() << 24);
		_value |= (uint)(NextByte() << 16);
		_value |= (uint)(NextByte() << 8);
		_value |= NextByte();
	}

	private void Renorm()
	{
		do
		{
			_value = (_value << 8) | NextByte();
			_length <<= 8;
		}
		while (_length < 16777216);
	}

	public uint DecodeBit(ArithmeticBitModel m)
	{
		uint num = m.Bit0Prob * (_length >> 13);
		bool num2 = _value >= num;
		if (!num2)
		{
			_length = num;
			m.Bit0Count++;
		}
		else
		{
			_value -= num;
			_length -= num;
		}
		if (_length < 16777216)
		{
			Renorm();
		}
		if (--m.BitsUntilUpdate == 0)
		{
			m.Update();
		}
		return num2 ? 1u : 0u;
	}

	public uint DecodeSymbol(ArithmeticModel m)
	{
		uint num = _length;
		uint num4;
		uint num7;
		if (m.DecoderTable != null)
		{
			_length >>= 15;
			if (_length == 0)
			{
				throw new InvalidDataException("LAZ arithmetic decoder length is zero");
			}
			uint num2 = _value / _length;
			uint num3 = num2 >> (int)m.TableShift;
			num4 = m.DecoderTable[num3];
			uint num5 = m.DecoderTable[num3 + 1] + 1;
			while (num5 > num4 + 1)
			{
				uint num6 = num4 + num5 >> 1;
				if (m.Distribution[num6] > num2)
				{
					num5 = num6;
				}
				else
				{
					num4 = num6;
				}
			}
			num7 = m.Distribution[num4] * _length;
			if (num4 != m.LastSymbol)
			{
				num = m.Distribution[num4 + 1] * _length;
			}
		}
		else
		{
			num7 = 0u;
			num4 = 0u;
			_length >>= 15;
			uint num5 = m.Symbols;
			uint num8 = num5 >> 1;
			do
			{
				uint num9 = _length * m.Distribution[num8];
				if (num9 > _value)
				{
					num5 = num8;
					num = num9;
				}
				else
				{
					num4 = num8;
					num7 = num9;
				}
				num8 = num4 + num5 >> 1;
			}
			while (num8 != num4);
		}
		_value -= num7;
		_length = num - num7;
		if (_length < 16777216)
		{
			Renorm();
		}
		m.SymbolCount[num4]++;
		if (--m.SymbolsUntilUpdate == 0)
		{
			m.Update();
		}
		return num4;
	}

	public uint ReadBit()
	{
		_length >>= 1;
		uint num = _value / _length;
		_value -= _length * num;
		if (_length < 16777216)
		{
			Renorm();
		}
		return num;
	}

	public uint ReadBits(int bits)
	{
		if (bits > 19)
		{
			uint num = ReadShort();
			return (ReadBits(bits - 16) << 16) | num;
		}
		_length >>= bits;
		uint num2 = _value / _length;
		_value -= _length * num2;
		if (_length < 16777216)
		{
			Renorm();
		}
		return num2;
	}

	public uint ReadShort()
	{
		_length >>= 16;
		uint num = _value / _length;
		_value -= _length * num;
		if (_length < 16777216)
		{
			Renorm();
		}
		return num;
	}

	public uint ReadInt()
	{
		uint num = ReadShort();
		return (ReadShort() << 16) | num;
	}

	public ulong ReadInt64()
	{
		ulong num = ReadInt();
		return ((ulong)ReadInt() << 32) | num;
	}
}
