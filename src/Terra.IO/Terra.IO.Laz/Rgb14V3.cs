using System;
using System.Buffers.Binary;
using Terra.Core;

namespace Terra.IO.Laz;

internal sealed class Rgb14V3 : LayerItem
{
	private readonly Layer layer = new Layer();

	private uint size;

	private readonly RgbModels?[] models = new RgbModels[4];

	private readonly (ushort r, ushort g, ushort b)[] last = new(ushort, ushort, ushort)[4];

	private readonly bool[] unused = new bool[4];

	private int lastCtx;

	public override int Size => 6;

	public override void InitFirst(ByteCursor src, Span<byte> dst, ref int context)
	{
		Compat.Fill(unused, value: true);
		ReadOnlySpan<byte> source = src.Take(6);
		source.CopyTo(dst);
		(ushort r, ushort g, ushort b)[] array = last;
		int num = context;
		ushort item = BinaryPrimitives.ReadUInt16LittleEndian(source);
		ref ReadOnlySpan<byte> reference = ref source;
		ushort item2 = BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(2, reference.Length - 2));
		reference = ref source;
		array[num] = (r: item, g: item2, b: BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(4, reference.Length - 4)));
		models[context] = new RgbModels();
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
				models[context] = new RgbModels();
			}
		}
		if (layer.Active)
		{
			ref RgbModels reference = ref models[lastCtx];
			if (reference == null)
			{
				reference = new RgbModels();
			}
			last[num] = RgbModels.Decode(layer.Dec, models[lastCtx], last[num]);
		}
		(ushort, ushort, ushort) tuple = last[num];
		BinaryPrimitives.WriteUInt16LittleEndian(dst, tuple.Item1);
		ref Span<byte> reference2 = ref dst;
		BinaryPrimitives.WriteUInt16LittleEndian(reference2.Slice(2, reference2.Length - 2), tuple.Item2);
		reference2 = ref dst;
		BinaryPrimitives.WriteUInt16LittleEndian(reference2.Slice(4, reference2.Length - 4), tuple.Item3);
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
