using System;

namespace Terra.IO.Laz;

internal sealed class ExtraBytesSeq : SeqItem
{
	private readonly int count;

	private readonly byte[] last;

	private readonly ArithmeticModel[] models;

	public override int Size => count;

	public ExtraBytesSeq(int count)
	{
		this.count = count;
		last = new byte[count];
		models = new ArithmeticModel[count];
		for (int i = 0; i < count; i++)
		{
			models[i] = new ArithmeticModel(256u);
		}
	}

	public override void First(ReadOnlySpan<byte> raw, Span<byte> dst)
	{
		raw.Slice(0, count).CopyTo(dst);
		raw.Slice(0, count).CopyTo(last);
	}

	public override void Next(ArithmeticDecoder dec, Span<byte> dst)
	{
		for (int i = 0; i < count; i++)
		{
			last[i] = (byte)(last[i] + dec.DecodeSymbol(models[i]));
		}
		last.CopyTo(dst);
	}
}
