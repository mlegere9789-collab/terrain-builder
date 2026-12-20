using System;
using Terra.Core;

namespace Terra.IO.Laz;

internal sealed class ExtraBytes14V3 : LayerItem
{
	private readonly int count;

	private readonly Layer[] layers;

	private readonly uint[] sizes;

	private readonly ArithmeticModel[]?[] models = new ArithmeticModel[4][];

	private readonly byte[][] last = new byte[4][];

	private readonly bool[] unused = new bool[4];

	private int lastCtx;

	public override int Size => count;

	public ExtraBytes14V3(int count)
	{
		this.count = count;
		layers = new Layer[count];
		sizes = new uint[count];
		for (int i = 0; i < count; i++)
		{
			layers[i] = new Layer();
		}
		for (int j = 0; j < 4; j++)
		{
			last[j] = new byte[count];
		}
	}

	private ArithmeticModel[] NewModels()
	{
		ArithmeticModel[] array = new ArithmeticModel[count];
		for (int i = 0; i < count; i++)
		{
			array[i] = new ArithmeticModel(256u);
		}
		return array;
	}

	public override void InitFirst(ByteCursor src, Span<byte> dst, ref int context)
	{
		Compat.Fill(unused, value: true);
		ReadOnlySpan<byte> readOnlySpan = src.Take(count);
		readOnlySpan.CopyTo(dst);
		readOnlySpan.CopyTo(last[context]);
		models[context] = NewModels();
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
				models[context] = NewModels();
				unused[context] = false;
				last[num].CopyTo(last[context], 0);
				num = context;
			}
		}
		ArithmeticModel[][] array = models;
		int num2 = lastCtx;
		ArithmeticModel[] array2 = array[num2] ?? (array[num2] = NewModels());
		for (int i = 0; i < count; i++)
		{
			if (layers[i].Active)
			{
				last[num][i] = (byte)(last[num][i] + layers[i].Dec.DecodeSymbol(array2[i]));
			}
		}
		last[num].CopyTo(dst);
	}

	public override void ReadLayerSizes(ByteCursor c)
	{
		for (int i = 0; i < count; i++)
		{
			sizes[i] = c.ReadU32();
		}
	}

	public override void ReadLayers(ByteCursor c)
	{
		for (int i = 0; i < count; i++)
		{
			layers[i].Load(c, (int)sizes[i]);
		}
	}
}
