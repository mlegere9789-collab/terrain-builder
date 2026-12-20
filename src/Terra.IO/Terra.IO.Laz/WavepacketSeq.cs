using System;

namespace Terra.IO.Laz;

internal sealed class WavepacketSeq : SeqItem
{
	private readonly WavepacketCodec codec = new WavepacketCodec();

	public override int Size => 29;

	public override void First(ReadOnlySpan<byte> raw, Span<byte> dst)
	{
		raw.Slice(0, 29).CopyTo(dst);
		codec.Last = Wavepacket.Read(raw);
	}

	public override void Next(ArithmeticDecoder dec, Span<byte> dst)
	{
		codec.Decode(dec).Write(dst);
	}
}
