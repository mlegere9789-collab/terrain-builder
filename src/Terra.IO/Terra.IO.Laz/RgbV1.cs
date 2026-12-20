using System;
using System.Buffers.Binary;

namespace Terra.IO.Laz;

internal sealed class RgbV1 : SeqItem
{
	private readonly ushort[] last = new ushort[3];

	private readonly ArithmeticModel used = new ArithmeticModel(64u);

	private readonly IntegerDecompressor ic = new IntegerDecompressor(8u, 6u).Init();

	public override int Size => 6;

	public override void First(ReadOnlySpan<byte> raw, Span<byte> dst)
	{
		raw.Slice(0, 6).CopyTo(dst);
		for (int i = 0; i < 3; i++)
		{
			ushort[] array = last;
			int num = i;
			int num2 = 2 * i;
			array[num] = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(num2, raw.Length - num2));
		}
	}

	public override void Next(ArithmeticDecoder dec, Span<byte> dst)
	{
		uint num = dec.DecodeSymbol(used);
		for (int i = 0; i < 3; i++)
		{
			ushort num2 = (((num & (uint)(1 << 2 * i)) != 0) ? ((ushort)ic.Decompress(dec, last[i] & 0xFF, (uint)(2 * i))) : ((ushort)(last[i] & 0xFFu)));
			num2 = (((num & (uint)(1 << 2 * i + 1)) == 0) ? ((ushort)(num2 | (ushort)(last[i] & 0xFF00u))) : ((ushort)(num2 | (ushort)(ic.Decompress(dec, last[i] >> 8, (uint)(2 * i + 1)) << 8))));
			dst[2 * i] = (byte)num2;
			dst[2 * i + 1] = (byte)(num2 >> 8);
			last[i] = num2;
		}
	}
}
