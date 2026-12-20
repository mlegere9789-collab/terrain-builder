using System;
using System.Buffers.Binary;

namespace Terra.IO.Laz;

internal sealed class RgbV2 : SeqItem
{
	private (ushort r, ushort g, ushort b) last;

	private readonly RgbModels models = new RgbModels();

	public override int Size => 6;

	public override void First(ReadOnlySpan<byte> raw, Span<byte> dst)
	{
		raw.Slice(0, 6).CopyTo(dst);
		ushort item = BinaryPrimitives.ReadUInt16LittleEndian(raw);
		ref ReadOnlySpan<byte> reference = ref raw;
		ushort item2 = BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(2, reference.Length - 2));
		reference = ref raw;
		last = (r: item, g: item2, b: BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(4, reference.Length - 4)));
	}

	public override void Next(ArithmeticDecoder dec, Span<byte> dst)
	{
		last = RgbModels.Decode(dec, models, last);
		BinaryPrimitives.WriteUInt16LittleEndian(dst, last.r);
		ref Span<byte> reference = ref dst;
		BinaryPrimitives.WriteUInt16LittleEndian(reference.Slice(2, reference.Length - 2), last.g);
		reference = ref dst;
		BinaryPrimitives.WriteUInt16LittleEndian(reference.Slice(4, reference.Length - 4), last.b);
	}
}
