using System;

namespace Terra.IO.Laz;

internal abstract class SeqItem
{
	public abstract int Size { get; }

	public abstract void First(ReadOnlySpan<byte> raw, Span<byte> dst);

	public abstract void Next(ArithmeticDecoder dec, Span<byte> dst);
}
