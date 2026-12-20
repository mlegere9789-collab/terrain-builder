using System;
using System.Buffers.Binary;

namespace Terra.IO.Laz;

internal sealed class GpsTimeV1 : SeqItem
{
	private const int MultiMax = 512;

	private long last;

	private int lastDiff;

	private int extreme;

	private readonly ArithmeticModel multi = new ArithmeticModel(512u);

	private readonly ArithmeticModel zero = new ArithmeticModel(3u);

	private readonly IntegerDecompressor ic = new IntegerDecompressor(32u, 6u).Init();

	public override int Size => 8;

	public override void First(ReadOnlySpan<byte> raw, Span<byte> dst)
	{
		raw.Slice(0, 8).CopyTo(dst);
		last = BinaryPrimitives.ReadInt64LittleEndian(raw);
	}

	public override void Next(ArithmeticDecoder dec, Span<byte> dst)
	{
		if (lastDiff == 0)
		{
			switch (dec.DecodeSymbol(zero))
			{
			case 1u:
				lastDiff = ic.Decompress(dec, 0);
				last += lastDiff;
				break;
			case 2u:
				last = (long)dec.ReadInt64();
				break;
			}
		}
		else
		{
			int num = (int)dec.DecodeSymbol(multi);
			if (num < 510)
			{
				int num2;
				if (num == 1)
				{
					num2 = (lastDiff = ic.Decompress(dec, lastDiff, 1u));
					extreme = 0;
				}
				else if (num == 0)
				{
					num2 = ic.Decompress(dec, lastDiff / 4, 2u);
					if (++extreme > 3)
					{
						lastDiff = num2;
						extreme = 0;
					}
				}
				else if (num < 10)
				{
					num2 = ic.Decompress(dec, num * lastDiff, 3u);
				}
				else if (num < 50)
				{
					num2 = ic.Decompress(dec, num * lastDiff, 4u);
				}
				else
				{
					num2 = ic.Decompress(dec, num * lastDiff, 5u);
					if (num == 509 && ++extreme > 3)
					{
						lastDiff = num2;
						extreme = 0;
					}
				}
				last += num2;
			}
			else if (num < 511)
			{
				last = (long)dec.ReadInt64();
			}
		}
		BinaryPrimitives.WriteInt64LittleEndian(dst, last);
	}
}
