using System;
using System.Buffers.Binary;
using Terra.Core;

namespace Terra.IO.Laz;

internal sealed class Nir14V3 : LayerItem
{
	private readonly Layer layer = new Layer();

	private uint size;

	private readonly ArithmeticModel?[] used = new ArithmeticModel[4];

	private readonly ArithmeticModel?[] lo = new ArithmeticModel[4];

	private readonly ArithmeticModel?[] hi = new ArithmeticModel[4];

	private readonly ushort[] last = new ushort[4];

	private readonly bool[] unused = new bool[4];

	private int lastCtx;

	public override int Size => 2;

	public override void InitFirst(ByteCursor src, Span<byte> dst, ref int context)
	{
		Compat.Fill(unused, value: true);
		ReadOnlySpan<byte> source = src.Take(2);
		source.CopyTo(dst);
		last[context] = BinaryPrimitives.ReadUInt16LittleEndian(source);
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
			ref ArithmeticModel reference = ref used[lastCtx];
			if (reference == null)
			{
				reference = new ArithmeticModel(4u);
			}
			reference = ref lo[lastCtx];
			if (reference == null)
			{
				reference = new ArithmeticModel(256u);
			}
			reference = ref hi[lastCtx];
			if (reference == null)
			{
				reference = new ArithmeticModel(256u);
			}
			uint num2 = layer.Dec.DecodeSymbol(used[lastCtx]);
			ushort num3 = (((num2 & 1) == 0) ? ((ushort)(last[num] & 0xFFu)) : ((byte)(layer.Dec.DecodeSymbol(lo[lastCtx]) + (last[num] & 0xFF))));
			num3 = (((num2 & 2) == 0) ? ((ushort)(num3 | (ushort)(last[num] & 0xFF00u))) : ((ushort)(num3 | (ushort)((byte)(layer.Dec.DecodeSymbol(hi[lastCtx]) + (last[num] >> 8)) << 8))));
			last[num] = num3;
		}
		BinaryPrimitives.WriteUInt16LittleEndian(dst, last[num]);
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
