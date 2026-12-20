using System;
using System.Buffers.Binary;

namespace Terra.IO.Laz;

internal sealed class GpsTimeV2 : SeqItem
{
	private const int Multi = 500;

	private const int MultiMinus = -10;

	private const int MultiUnchanged = 511;

	private const int MultiCodeFull = 512;

	private const int MultiTotal = 516;

	private readonly ArithmeticModel multi = new ArithmeticModel(516u);

	private readonly ArithmeticModel zeroDiff = new ArithmeticModel(6u);

	private int last;

	private int next;

	private readonly long[] lastTimes = new long[4];

	private readonly int[] lastDiffs = new int[4];

	private readonly int[] extreme = new int[4];

	private readonly IntegerDecompressor ic = new IntegerDecompressor(32u, 9u).Init();

	public override int Size => 8;

	public override void First(ReadOnlySpan<byte> raw, Span<byte> dst)
	{
		raw.Slice(0, 8).CopyTo(dst);
		lastTimes[0] = BinaryPrimitives.ReadInt64LittleEndian(raw);
	}

	public override void Next(ArithmeticDecoder dec, Span<byte> dst)
	{
		Decode(dec);
		BinaryPrimitives.WriteInt64LittleEndian(dst, lastTimes[last]);
	}

	private void Decode(ArithmeticDecoder dec)
	{
		while (true)
		{
			if (lastDiffs[last] == 0)
			{
				int num = (int)dec.DecodeSymbol(zeroDiff);
				if (num == 1)
				{
					lastDiffs[last] = ic.Decompress(dec, 0);
					lastTimes[last] += lastDiffs[last];
					extreme[last] = 0;
					break;
				}
				if (num == 2)
				{
					next = (next + 1) & 3;
					lastTimes[next] = ic.Decompress(dec, (int)(lastTimes[last] >> 32), 8u);
					lastTimes[next] <<= 32;
					lastTimes[next] |= dec.ReadInt();
					last = next;
					lastDiffs[last] = 0;
					extreme[last] = 0;
					break;
				}
				if (num > 2)
				{
					last = (last + num - 2) & 3;
					continue;
				}
				break;
			}
			int num2 = (int)dec.DecodeSymbol(multi);
			if (num2 == 1)
			{
				lastTimes[last] += ic.Decompress(dec, lastDiffs[last], 1u);
				extreme[last] = 0;
				break;
			}
			if (num2 < 511)
			{
				int num3;
				if (num2 == 0)
				{
					num3 = ic.Decompress(dec, 0, 7u);
					if (++extreme[last] > 3)
					{
						lastDiffs[last] = num3;
						extreme[last] = 0;
					}
				}
				else if (num2 < 500)
				{
					num3 = ic.Decompress(dec, num2 * lastDiffs[last], (num2 < 10) ? 2u : 3u);
				}
				else if (num2 == 500)
				{
					num3 = ic.Decompress(dec, num2 * lastDiffs[last], 4u);
					if (++extreme[last] > 3)
					{
						lastDiffs[last] = num3;
						extreme[last] = 0;
					}
				}
				else
				{
					num2 = 500 - num2;
					if (num2 > -10)
					{
						num3 = ic.Decompress(dec, num2 * lastDiffs[last], 5u);
					}
					else
					{
						num3 = ic.Decompress(dec, -10 * lastDiffs[last], 6u);
						if (++extreme[last] > 3)
						{
							lastDiffs[last] = num3;
							extreme[last] = 0;
						}
					}
				}
				lastTimes[last] += num3;
				break;
			}
			if (num2 == 512)
			{
				next = (next + 1) & 3;
				lastTimes[next] = ic.Decompress(dec, (int)(lastTimes[last] >> 32), 8u);
				lastTimes[next] <<= 32;
				lastTimes[next] |= dec.ReadInt();
				last = next;
				lastDiffs[last] = 0;
				extreme[last] = 0;
				break;
			}
			if (num2 > 512)
			{
				last = (last + num2 - 512) & 3;
				continue;
			}
			break;
		}
	}
}
