using System;
using Terra.Core;

namespace Terra.IO.Laz;

internal sealed class Wavepacket14V3 : LayerItem
{
	private readonly Layer layer = new Layer();

	private uint size;

	private readonly WavepacketCodec?[] codecs = new WavepacketCodec[4];

	private readonly Wavepacket[] last = new Wavepacket[4];

	private readonly bool[] unused = new bool[4];

	private int lastCtx;

	public override int Size => 29;

	public override void InitFirst(ByteCursor src, Span<byte> dst, ref int context)
	{
		Compat.Fill(unused, value: true);
		ReadOnlySpan<byte> s = src.Take(29);
		s.CopyTo(dst);
		codecs[context] = new WavepacketCodec
		{
			Last = Wavepacket.Read(s)
		};
		last[context] = codecs[context].Last;
		unused[context] = false;
		lastCtx = context;
	}

	public override void Next(Span<byte> dst, ref int context)
	{
		int num = lastCtx;
		if (lastCtx != context)
		{
			lastCtx = context;
			if (unused[context])
			{
				last[context] = last[num];
				unused[context] = false;
				num = context;
			}
		}
		if (layer.Active)
		{
			ref WavepacketCodec reference = ref codecs[lastCtx];
			WavepacketCodec wavepacketCodec = reference ?? (reference = new WavepacketCodec());
			wavepacketCodec.Last = last[num];
			last[num] = wavepacketCodec.Decode(layer.Dec);
		}
		last[num].Write(dst);
	}

	public override void ReadLayerSizes(ByteCursor c)
	{
		size = c.ReadU32();
	}

	public override void ReadLayers(ByteCursor c)
	{
		layer.Load(c, (int)size);
	}
}
