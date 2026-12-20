using Terra.Core;

namespace Terra.IO.Laz;

internal sealed class WavepacketCodec
{
	public Wavepacket Last;

	private int lastOffsetDiff;

	private uint lastSymOffsetDiff;

	private readonly ArithmeticModel packetIndex = new ArithmeticModel(256u);

	private readonly ArithmeticModel[] offsetDiffModel = new ArithmeticModel[4]
	{
		new ArithmeticModel(4u),
		new ArithmeticModel(4u),
		new ArithmeticModel(4u),
		new ArithmeticModel(4u)
	};

	private readonly IntegerDecompressor idcOffsetDiff = new IntegerDecompressor(32u).Init();

	private readonly IntegerDecompressor idcPacketSize = new IntegerDecompressor(32u).Init();

	private readonly IntegerDecompressor idcReturnPoint = new IntegerDecompressor(32u).Init();

	private readonly IntegerDecompressor idcXyz = new IntegerDecompressor(32u, 3u).Init();

	public Wavepacket Decode(ArithmeticDecoder dec)
	{
		Wavepacket wavepacket = default(Wavepacket);
		wavepacket.Index = (byte)dec.DecodeSymbol(packetIndex);
		Wavepacket wavepacket2 = wavepacket;
		lastSymOffsetDiff = dec.DecodeSymbol(offsetDiffModel[lastSymOffsetDiff]);
		switch (lastSymOffsetDiff)
		{
		case 0u:
			wavepacket2.Offset = Last.Offset;
			break;
		case 1u:
			wavepacket2.Offset = Last.Offset + Last.PacketSize;
			break;
		case 2u:
			lastOffsetDiff = idcOffsetDiff.Decompress(dec, lastOffsetDiff);
			wavepacket2.Offset = Last.Offset + (ulong)lastOffsetDiff;
			break;
		default:
			wavepacket2.Offset = dec.ReadInt64();
			break;
		}
		wavepacket2.PacketSize = (uint)idcPacketSize.Decompress(dec, (int)Last.PacketSize);
		wavepacket2.ReturnPoint = Compat.Int32BitsToSingle(idcReturnPoint.Decompress(dec, Compat.SingleToInt32Bits(Last.ReturnPoint)));
		wavepacket2.Dx = Compat.Int32BitsToSingle(idcXyz.Decompress(dec, Compat.SingleToInt32Bits(Last.Dx)));
		wavepacket2.Dy = Compat.Int32BitsToSingle(idcXyz.Decompress(dec, Compat.SingleToInt32Bits(Last.Dy), 1u));
		wavepacket2.Dz = Compat.Int32BitsToSingle(idcXyz.Decompress(dec, Compat.SingleToInt32Bits(Last.Dz), 2u));
		Last = wavepacket2;
		return wavepacket2;
	}
}
