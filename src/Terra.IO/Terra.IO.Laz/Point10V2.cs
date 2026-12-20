using System;
using System.Buffers.Binary;

namespace Terra.IO.Laz;

internal sealed class Point10V2 : SeqItem
{
	private int x;

	private int y;

	private int z;

	private ushort intensity;

	private byte bits;

	private byte cls;

	private sbyte angle;

	private byte userData;

	private ushort psid;

	private readonly ushort[] lastIntensity = new ushort[16];

	private readonly StreamingMedian[] medX = new StreamingMedian[16];

	private readonly StreamingMedian[] medY = new StreamingMedian[16];

	private readonly int[] lastHeight = new int[8];

	private readonly ArithmeticModel changed = new ArithmeticModel(64u);

	private readonly ArithmeticModel[] scanAngle = new ArithmeticModel[2]
	{
		new ArithmeticModel(256u),
		new ArithmeticModel(256u)
	};

	private readonly ArithmeticModel[] bitByte = new ArithmeticModel[256];

	private readonly ArithmeticModel[] classification = new ArithmeticModel[256];

	private readonly ArithmeticModel[] userDataM = new ArithmeticModel[256];

	private readonly IntegerDecompressor icIntensity = new IntegerDecompressor(16u, 4u).Init();

	private readonly IntegerDecompressor icPsid = new IntegerDecompressor().Init();

	private readonly IntegerDecompressor icDx = new IntegerDecompressor(32u, 2u).Init();

	private readonly IntegerDecompressor icDy = new IntegerDecompressor(32u, 22u).Init();

	private readonly IntegerDecompressor icZ = new IntegerDecompressor(32u, 20u).Init();

	public override int Size => 20;

	public Point10V2()
	{
		for (int i = 0; i < 16; i++)
		{
			medX[i] = StreamingMedian.New();
			medY[i] = StreamingMedian.New();
		}
		for (int j = 0; j < 256; j++)
		{
			bitByte[j] = new ArithmeticModel(256u);
			classification[j] = new ArithmeticModel(256u);
			userDataM[j] = new ArithmeticModel(256u);
		}
	}

	public override void First(ReadOnlySpan<byte> raw, Span<byte> dst)
	{
		raw.Slice(0, 20).CopyTo(dst);
		x = BinaryPrimitives.ReadInt32LittleEndian(raw);
		ref ReadOnlySpan<byte> reference = ref raw;
		y = BinaryPrimitives.ReadInt32LittleEndian(reference.Slice(4, reference.Length - 4));
		reference = ref raw;
		z = BinaryPrimitives.ReadInt32LittleEndian(reference.Slice(8, reference.Length - 8));
		intensity = 0;
		bits = raw[14];
		cls = raw[15];
		angle = (sbyte)raw[16];
		userData = raw[17];
		reference = ref raw;
		psid = BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(18, reference.Length - 18));
	}

	public override void Next(ArithmeticDecoder dec, Span<byte> dst)
	{
		int num = (int)dec.DecodeSymbol(changed);
		int num3;
		int num4;
		int num5;
		if (num != 0)
		{
			if (((uint)num & 0x20u) != 0)
			{
				bits = (byte)dec.DecodeSymbol(bitByte[bits]);
			}
			int num2 = bits & 7;
			num3 = (bits >> 3) & 7;
			num4 = NumberReturn.Map[num3, num2];
			num5 = NumberReturn.Level[num3, num2];
			if (((uint)num & 0x10u) != 0)
			{
				intensity = (ushort)icIntensity.Decompress(dec, lastIntensity[num4], (num4 < 3) ? ((uint)num4) : 3u);
				lastIntensity[num4] = intensity;
			}
			else
			{
				intensity = lastIntensity[num4];
			}
			if (((uint)num & 8u) != 0)
			{
				cls = (byte)dec.DecodeSymbol(classification[cls]);
			}
			if (((uint)num & 4u) != 0)
			{
				angle += (sbyte)dec.DecodeSymbol(scanAngle[(bits >> 6) & 1]);
			}
			if (((uint)num & 2u) != 0)
			{
				userData = (byte)dec.DecodeSymbol(userDataM[userData]);
			}
			if (((uint)num & (true ? 1u : 0u)) != 0)
			{
				psid = (ushort)icPsid.Decompress(dec, psid);
			}
		}
		else
		{
			int num2 = bits & 7;
			num3 = (bits >> 3) & 7;
			num4 = NumberReturn.Map[num3, num2];
			num5 = NumberReturn.Level[num3, num2];
		}
		int num6 = icDx.Decompress(dec, medX[num4].Get(), (num3 == 1) ? 1u : 0u);
		x += num6;
		medX[num4].Add(num6);
		uint k = icDx.K;
		num6 = icDy.Decompress(dec, medY[num4].Get(), ((num3 == 1) ? 1u : 0u) + ((k < 20) ? (k & 0xFFFFFFFEu) : 20));
		y += num6;
		medY[num4].Add(num6);
		k = (icDx.K + icDy.K) / 2;
		z = icZ.Decompress(dec, lastHeight[num5], ((num3 == 1) ? 1u : 0u) + ((k < 18) ? (k & 0xFFFFFFFEu) : 18));
		lastHeight[num5] = z;
		BinaryPrimitives.WriteInt32LittleEndian(dst, x);
		ref Span<byte> reference = ref dst;
		BinaryPrimitives.WriteInt32LittleEndian(reference.Slice(4, reference.Length - 4), y);
		reference = ref dst;
		BinaryPrimitives.WriteInt32LittleEndian(reference.Slice(8, reference.Length - 8), z);
		reference = ref dst;
		BinaryPrimitives.WriteUInt16LittleEndian(reference.Slice(12, reference.Length - 12), intensity);
		dst[14] = bits;
		dst[15] = cls;
		dst[16] = (byte)angle;
		dst[17] = userData;
		reference = ref dst;
		BinaryPrimitives.WriteUInt16LittleEndian(reference.Slice(18, reference.Length - 18), psid);
	}
}
