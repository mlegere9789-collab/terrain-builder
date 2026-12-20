namespace Terra.IO.Laz;

internal sealed class IntegerDecompressor
{
	private uint _k;

	private readonly uint _contexts;

	private readonly uint _bitsHigh;

	private readonly uint _corrBits;

	private readonly uint _corrRange;

	private readonly int _corrMin;

	private ArithmeticModel[]? _mBits;

	private ArithmeticModel[]? _mCorrector;

	private readonly ArithmeticBitModel _mCorrector0 = new ArithmeticBitModel();

	public uint K => _k;

	public IntegerDecompressor(uint bits = 16u, uint contexts = 1u, uint bitsHigh = 8u, uint range = 0u)
	{
		_contexts = contexts;
		_bitsHigh = bitsHigh;
		if (range != 0)
		{
			_corrBits = 0u;
			_corrRange = range;
			uint num = range;
			while (num != 0)
			{
				num >>= 1;
				_corrBits++;
			}
			if (_corrRange == (uint)(1 << (int)(_corrBits - 1)))
			{
				_corrBits--;
			}
			_corrMin = -((int)_corrRange / 2);
		}
		else if (bits != 0 && bits < 32)
		{
			_corrBits = bits;
			_corrRange = (uint)(1 << (int)bits);
			_corrMin = -((int)_corrRange / 2);
		}
		else
		{
			_corrBits = 32u;
			_corrRange = 0u;
			_corrMin = int.MinValue;
		}
	}

	public IntegerDecompressor Init()
	{
		if (_mBits != null)
		{
			return this;
		}
		_mBits = new ArithmeticModel[_contexts];
		for (int i = 0; i < _contexts; i++)
		{
			_mBits[i] = new ArithmeticModel(_corrBits + 1);
		}
		_mCorrector = new ArithmeticModel[_corrBits];
		for (uint num = 1u; num <= _corrBits; num++)
		{
			_mCorrector[num - 1] = new ArithmeticModel((uint)((num <= _bitsHigh) ? (1 << (int)num) : (1 << (int)_bitsHigh)));
		}
		return this;
	}

	public int Decompress(ArithmeticDecoder dec, int pred, uint context = 0u)
	{
		_k = dec.DecodeSymbol(_mBits[context]);
		int num;
		if (_k != 0)
		{
			if (_k < 32)
			{
				if (_k <= _bitsHigh)
				{
					num = (int)dec.DecodeSymbol(_mCorrector[_k - 1]);
				}
				else
				{
					int num2 = (int)(_k - _bitsHigh);
					num = (int)dec.DecodeSymbol(_mCorrector[_k - 1]);
					uint num3 = dec.ReadBits(num2);
					num = (num << num2) | (int)num3;
				}
				num = ((num < 1 << (int)(_k - 1)) ? (num - ((1 << (int)_k) - 1)) : (num + 1));
			}
			else
			{
				num = _corrMin;
			}
		}
		else
		{
			num = (int)dec.DecodeBit(_mCorrector0);
		}
		int num4 = pred + num;
		if (num4 < 0)
		{
			num4 += (int)_corrRange;
		}
		else if (num4 >= (int)_corrRange)
		{
			num4 -= (int)_corrRange;
		}
		return num4;
	}
}
