using System;
using System.Buffers.Binary;

namespace Terra.IO.Laz;

internal sealed class Point10V1 : SeqItem
{
	private int x;

	private int y;

	private int z;

	private ushort intensity;

	private byte bits;

	private byte cls;

	private byte angle;

	private byte userData;

	private ushort psid;

	private readonly int[] lx = new int[3];

	private readonly int[] ly = new int[3];

	private int incr;

	private readonly IntegerDecompressor icDx = new IntegerDecompressor(32u).Init();

	private readonly IntegerDecompressor icDy = new IntegerDecompressor(32u, 20u).Init();

	private readonly IntegerDecompressor icDz = new IntegerDecompressor(32u, 20u).Init();

	private readonly IntegerDecompressor icInt = new IntegerDecompressor().Init();

	private readonly IntegerDecompressor icAngle = new IntegerDecompressor(8u, 2u).Init();

	private readonly IntegerDecompressor icPsid = new IntegerDecompressor().Init();

	private readonly ArithmeticModel changed = new ArithmeticModel(64u);

	private readonly ArithmeticModel?[] bitByte = new ArithmeticModel[256];

	private readonly ArithmeticModel?[] classification = new ArithmeticModel[256];

	private readonly ArithmeticModel?[] userM = new ArithmeticModel[256];

	public override int Size => 20;

	private static int Median(int[] d)
	{
		if (d[0] < d[1])
		{
			if (d[1] >= d[2])
			{
				if (d[0] >= d[2])
				{
					return d[0];
				}
				return d[2];
			}
			return d[1];
		}
		if (d[0] >= d[2])
		{
			if (d[1] >= d[2])
			{
				return d[1];
			}
			return d[2];
		}
		return d[0];
	}

	public override void First(ReadOnlySpan<byte> raw, Span<byte> dst)
	{
		raw.Slice(0, 20).CopyTo(dst);
		x = BinaryPrimitives.ReadInt32LittleEndian(raw);
		ref ReadOnlySpan<byte> reference = ref raw;
		y = BinaryPrimitives.ReadInt32LittleEndian(reference.Slice(4, reference.Length - 4));
		reference = ref raw;
		z = BinaryPrimitives.ReadInt32LittleEndian(reference.Slice(8, reference.Length - 8));
		reference = ref raw;
		intensity = BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(12, reference.Length - 12));
		bits = raw[14];
		cls = raw[15];
		angle = raw[16];
		userData = raw[17];
		reference = ref raw;
		psid = BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(18, reference.Length - 18));
	}

	public override void Next(ArithmeticDecoder dec, Span<byte> dst)
	{
		int pred = Median(lx);
		int pred2 = Median(ly);
		int num = icDx.Decompress(dec, pred);
		x += num;
		uint k = icDx.K;
		int num2 = icDy.Decompress(dec, pred2, (k < 19) ? k : 19u);
		y += num2;
		k = (k + icDy.K) / 2;
		z = icDz.Decompress(dec, z, (k < 19) ? k : 19u);
		uint num3 = dec.DecodeSymbol(changed);
		if (num3 != 0)
		{
			if ((num3 & 0x20u) != 0)
			{
				intensity = (ushort)icInt.Decompress(dec, intensity);
			}
			if ((num3 & 0x10u) != 0)
			{
				ref ArithmeticModel reference = ref bitByte[bits];
				bits = (byte)dec.DecodeSymbol(reference ?? (reference = new ArithmeticModel(256u)));
			}
			if ((num3 & 8u) != 0)
			{
				ref ArithmeticModel reference = ref classification[cls];
				cls = (byte)dec.DecodeSymbol(reference ?? (reference = new ArithmeticModel(256u)));
			}
			if ((num3 & 4u) != 0)
			{
				angle = (byte)icAngle.Decompress(dec, angle, (k < 3) ? 1u : 0u);
			}
			if ((num3 & 2u) != 0)
			{
				ref ArithmeticModel reference = ref userM[userData];
				userData = (byte)dec.DecodeSymbol(reference ?? (reference = new ArithmeticModel(256u)));
			}
			if ((num3 & (true ? 1u : 0u)) != 0)
			{
				psid = (ushort)icPsid.Decompress(dec, psid);
			}
		}
		lx[incr] = num;
		ly[incr] = num2;
		if (++incr > 2)
		{
			incr = 0;
		}
		BinaryPrimitives.WriteInt32LittleEndian(dst, x);
		ref Span<byte> reference2 = ref dst;
		BinaryPrimitives.WriteInt32LittleEndian(reference2.Slice(4, reference2.Length - 4), y);
		reference2 = ref dst;
		BinaryPrimitives.WriteInt32LittleEndian(reference2.Slice(8, reference2.Length - 8), z);
		reference2 = ref dst;
		BinaryPrimitives.WriteUInt16LittleEndian(reference2.Slice(12, reference2.Length - 12), intensity);
		dst[14] = bits;
		dst[15] = cls;
		dst[16] = angle;
		dst[17] = userData;
		reference2 = ref dst;
		BinaryPrimitives.WriteUInt16LittleEndian(reference2.Slice(18, reference2.Length - 18), psid);
	}
}
