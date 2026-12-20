using System;

namespace Terra.IO.Laz;

internal abstract class LayerItem
{
	public abstract int Size { get; }

	public abstract void InitFirst(ByteCursor src, Span<byte> dst, ref int context);

	public abstract void Next(Span<byte> dst, ref int context);

	public abstract void ReadLayerSizes(ByteCursor c);

	public abstract void ReadLayers(ByteCursor c);
}
