using System;
using System.Buffers.Binary;
using Terra.Core;

namespace Terra.IO.Laz;

internal sealed class Point14V3 : LayerItem
{
	private struct P
	{
		public int X;

		public int Y;

		public int Z;

		public byte Bits;

		public byte Flags;

		public ushort Intensity;

		public byte Cls;

		public short ScanAngle;

		public byte UserData;

		public ushort Psid;

		public long Gps;

		public bool GpsChange;

		public int Rn => Bits & 0xF;

		public int Nr => (Bits >> 4) & 0xF;

		public int Channel => (Flags >> 4) & 3;
	}

	private sealed class Ctx
	{
		public bool Unused = true;

		public P Last;

		public ushort[] LastIntensity = new ushort[8];

		public StreamingMedian[] MedX = new StreamingMedian[12];

		public StreamingMedian[] MedY = new StreamingMedian[12];

		public int[] LastZ = new int[8];

		public ArithmeticModel[] Changed = new ArithmeticModel[8];

		public ArithmeticModel? Channel;

		public ArithmeticModel?[] NumReturns = new ArithmeticModel[16];

		public ArithmeticModel?[] RetNum = new ArithmeticModel[16];

		public ArithmeticModel?[] Classification = new ArithmeticModel[64];

		public ArithmeticModel?[] ClsFlags = new ArithmeticModel[64];

		public ArithmeticModel?[] UserData = new ArithmeticModel[64];

		public ArithmeticModel? RetNumGpsSame;

		public ArithmeticModel? GpsMulti;

		public ArithmeticModel? GpsNoDiff;

		public IntegerDecompressor Dx = new IntegerDecompressor(32u, 2u).Init();

		public IntegerDecompressor Dy = new IntegerDecompressor(32u, 22u).Init();

		public IntegerDecompressor Z = new IntegerDecompressor(32u, 20u).Init();

		public IntegerDecompressor Intensity = new IntegerDecompressor(16u, 4u).Init();

		public IntegerDecompressor ScanAngle = new IntegerDecompressor(16u, 2u).Init();

		public IntegerDecompressor Source = new IntegerDecompressor().Init();

		public IntegerDecompressor GpsT = new IntegerDecompressor(32u, 9u).Init();

		public int GpsLast;

		public int GpsNext;

		public long[] GpsTimes = new long[4];

		public int[] GpsDiffs = new int[4];

		public int[] GpsExtreme = new int[4];

		public Ctx(in P p)
		{
			Last = p;
			Last.GpsChange = false;
			Compat.Fill(LastIntensity, p.Intensity);
			Compat.Fill(LastZ, p.Z);
			for (int i = 0; i < 12; i++)
			{
				MedX[i] = StreamingMedian.New();
				MedY[i] = StreamingMedian.New();
			}
			for (int j = 0; j < 8; j++)
			{
				Changed[j] = new ArithmeticModel(128u);
			}
			GpsTimes[0] = p.Gps;
			Unused = false;
		}
	}

	private const int Multi = 500;

	private const int MultiMinus = -10;

	private const int CodeFull = 511;

	private const int Total = 515;

	private readonly Layer chanXy = new Layer();

	private readonly Layer lz = new Layer();

	private readonly Layer lcls = new Layer();

	private readonly Layer lflags = new Layer();

	private readonly Layer lint = new Layer();

	private readonly Layer langle = new Layer();

	private readonly Layer luser = new Layer();

	private readonly Layer lsrc = new Layer();

	private readonly Layer lgps = new Layer();

	private readonly uint[] sizes = new uint[9];

	private readonly Ctx?[] ctxs = new Ctx[4];

	private int cur;

	public override int Size => 30;

	private static P Unpack(ReadOnlySpan<byte> s)
	{
		P result = default(P);
		result.X = BinaryPrimitives.ReadInt32LittleEndian(s);
		ref ReadOnlySpan<byte> reference = ref s;
		result.Y = BinaryPrimitives.ReadInt32LittleEndian(reference.Slice(4, reference.Length - 4));
		reference = ref s;
		result.Z = BinaryPrimitives.ReadInt32LittleEndian(reference.Slice(8, reference.Length - 8));
		reference = ref s;
		result.Intensity = BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(12, reference.Length - 12));
		result.Bits = s[14];
		result.Flags = s[15];
		result.Cls = s[16];
		result.UserData = s[17];
		reference = ref s;
		result.ScanAngle = BinaryPrimitives.ReadInt16LittleEndian(reference.Slice(18, reference.Length - 18));
		reference = ref s;
		result.Psid = BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(20, reference.Length - 20));
		reference = ref s;
		result.Gps = BinaryPrimitives.ReadInt64LittleEndian(reference.Slice(22, reference.Length - 22));
		return result;
	}

	private static void Pack(in P p, Span<byte> d)
	{
		BinaryPrimitives.WriteInt32LittleEndian(d, p.X);
		ref Span<byte> reference = ref d;
		BinaryPrimitives.WriteInt32LittleEndian(reference.Slice(4, reference.Length - 4), p.Y);
		reference = ref d;
		BinaryPrimitives.WriteInt32LittleEndian(reference.Slice(8, reference.Length - 8), p.Z);
		reference = ref d;
		BinaryPrimitives.WriteUInt16LittleEndian(reference.Slice(12, reference.Length - 12), p.Intensity);
		d[14] = p.Bits;
		d[15] = p.Flags;
		d[16] = p.Cls;
		d[17] = p.UserData;
		reference = ref d;
		BinaryPrimitives.WriteInt16LittleEndian(reference.Slice(18, reference.Length - 18), p.ScanAngle);
		reference = ref d;
		BinaryPrimitives.WriteUInt16LittleEndian(reference.Slice(20, reference.Length - 20), p.Psid);
		reference = ref d;
		BinaryPrimitives.WriteInt64LittleEndian(reference.Slice(22, reference.Length - 22), p.Gps);
	}

	public override void InitFirst(ByteCursor src, Span<byte> dst, ref int context)
	{
		Compat.Clear(ctxs);
		ReadOnlySpan<byte> s = src.Take(30);
		s.CopyTo(dst);
		P p = Unpack(s);
		cur = p.Channel;
		context = cur;
		ctxs[cur] = new Ctx(in p);
	}

	private static uint ZeroBit0(uint n)
	{
		return n & 0xFFFFFFFEu;
	}

	public override void Next(Span<byte> dst, ref int context)
	{
		Ctx ctx = ctxs[cur];
		ref P last = ref ctx.Last;
		int num = ((last.Rn == 1) ? 1 : 0) + ((last.Rn >= last.Nr) ? 2 : 0) + (last.GpsChange ? 4 : 0);
		uint num2 = chanXy.Dec.DecodeSymbol(ctx.Changed[num]);
		if (((num2 >> 6) & (true ? 1u : 0u)) != 0)
		{
			Ctx ctx2 = ctx;
			if (ctx2.Channel == null)
			{
				ctx2.Channel = new ArithmeticModel(3u);
			}
			uint num3 = chanXy.Dec.DecodeSymbol(ctx.Channel);
			int num4 = (cur + (int)num3 + 1) % 4;
			if (ctxs[num4] == null)
			{
				ctxs[num4] = new Ctx(in ctx.Last);
			}
			cur = num4;
			context = cur;
			ctx = ctxs[cur];
			last = ref ctx.Last;
			last.Flags = (byte)((last.Flags & 0xFFFFFFCFu) | ((uint)(num4 << 4) & 0x30u));
		}
		bool flag = ((num2 >> 5) & 1) != 0;
		bool flag2 = ((num2 >> 4) & 1) != 0;
		bool flag3 = ((num2 >> 3) & 1) != 0;
		int nr = last.Nr;
		int rn = last.Rn;
		int num5;
		if (((num2 >> 2) & (true ? 1u : 0u)) != 0)
		{
			ArithmeticDecoder dec = chanXy.Dec;
			ref ArithmeticModel reference = ref ctx.NumReturns[nr];
			num5 = (int)dec.DecodeSymbol(reference ?? (reference = new ArithmeticModel(16u)));
		}
		else
		{
			num5 = nr;
		}
		last.Bits = (byte)((last.Bits & 0xFu) | ((uint)(num5 << 4) & 0xF0u));
		int num6;
		switch ((int)(num2 & 3))
		{
		case 0:
			num6 = rn;
			break;
		case 1:
			num6 = (rn + 1) % 16;
			break;
		case 2:
			num6 = (rn + 15) % 16;
			break;
		default:
			if (flag2)
			{
				ArithmeticDecoder dec2 = chanXy.Dec;
				ref ArithmeticModel reference = ref ctx.RetNum[rn];
				num6 = (int)dec2.DecodeSymbol(reference ?? (reference = new ArithmeticModel(16u)));
			}
			else
			{
				ArithmeticDecoder dec3 = chanXy.Dec;
				Ctx ctx2 = ctx;
				uint num7 = dec3.DecodeSymbol(ctx2.RetNumGpsSame ?? (ctx2.RetNumGpsSame = new ArithmeticModel(13u)));
				num6 = (rn + (int)(num7 + 2)) % 16;
			}
			break;
		}
		last.Bits = (byte)((last.Bits & 0xF0u) | ((uint)num6 & 0xFu));
		byte num8 = NumberReturn.Map6[num5, num6];
		int num9 = NumberReturn.Level8[num5, num6];
		uint num10 = (uint)((num6 == 1) ? 2 : 0) + ((num6 >= num5) ? 1u : 0u);
		int num11 = (num8 << 1) | (flag2 ? 1 : 0);
		int pred = ctx.MedX[num11].Get();
		int num12 = ctx.Dx.Decompress(chanXy.Dec, pred, (num5 == 1) ? 1u : 0u);
		last.X += num12;
		ctx.MedX[num11].Add(num12);
		pred = ctx.MedY[num11].Get();
		uint k = ctx.Dx.K;
		uint context2 = ((num5 == 1) ? 1u : 0u) + ((k < 20) ? ZeroBit0(k) : 20);
		num12 = ctx.Dy.Decompress(chanXy.Dec, pred, context2);
		last.Y += num12;
		ctx.MedY[num11].Add(num12);
		if (lz.Active)
		{
			k = (ctx.Dx.K + ctx.Dy.K) / 2;
			context2 = ((num5 == 1) ? 1u : 0u) + ((k < 18) ? ZeroBit0(k) : 18);
			last.Z = ctx.Z.Decompress(lz.Dec, ctx.LastZ[num9], context2);
			ctx.LastZ[num9] = last.Z;
		}
		if (lcls.Active)
		{
			int num13 = ((last.Cls & 0x1F) << 1) + ((num10 == 3) ? 1 : 0);
			ref P reference2 = ref last;
			ArithmeticDecoder dec4 = lcls.Dec;
			ref ArithmeticModel reference = ref ctx.Classification[num13];
			reference2.Cls = (byte)dec4.DecodeSymbol(reference ?? (reference = new ArithmeticModel(256u)));
		}
		if (lflags.Active)
		{
			int num14 = (((last.Flags >> 7) & 1) << 5) | (((last.Flags >> 6) & 1) << 4) | (last.Flags & 0xF);
			ArithmeticDecoder dec5 = lflags.Dec;
			ref ArithmeticModel reference = ref ctx.ClsFlags[num14];
			int num15 = (int)dec5.DecodeSymbol(reference ?? (reference = new ArithmeticModel(64u)));
			last.Flags = (byte)((uint)((((num15 >> 5) & 1) << 7) | (((num15 >> 4) & 1) << 6)) | ((uint)(last.Channel << 4) & 0x30u) | ((uint)num15 & 0xFu));
		}
		if (lint.Active)
		{
			int num16 = (int)(num10 << 1) | (flag2 ? 1 : 0);
			last.Intensity = (ushort)ctx.Intensity.Decompress(lint.Dec, ctx.LastIntensity[num16], num10);
			ctx.LastIntensity[num16] = last.Intensity;
		}
		if (langle.Active && flag3)
		{
			last.ScanAngle = (short)ctx.ScanAngle.Decompress(langle.Dec, last.ScanAngle, flag2 ? 1u : 0u);
		}
		if (luser.Active)
		{
			ref P reference3 = ref last;
			ArithmeticDecoder dec6 = luser.Dec;
			ref ArithmeticModel reference = ref ctx.UserData[last.UserData / 4];
			reference3.UserData = (byte)dec6.DecodeSymbol(reference ?? (reference = new ArithmeticModel(256u)));
		}
		if (lsrc.Active && flag)
		{
			last.Psid = (ushort)ctx.Source.Decompress(lsrc.Dec, last.Psid);
		}
		last.GpsChange = flag2;
		if (lgps.Active && flag2)
		{
			ReadGps(ctx);
			last.Gps = ctx.GpsTimes[ctx.GpsLast];
		}
		last.GpsChange = flag2;
		Pack(in last, dst);
	}

	private void ReadGps(Ctx c)
	{
		ArithmeticDecoder dec = lgps.Dec;
		int gpsLast;
		while (true)
		{
			Ctx ctx;
			if (c.GpsDiffs[c.GpsLast] == 0)
			{
				ctx = c;
				int num = (int)dec.DecodeSymbol(ctx.GpsNoDiff ?? (ctx.GpsNoDiff = new ArithmeticModel(5u)));
				switch (num)
				{
				case 0:
					c.GpsDiffs[c.GpsLast] = c.GpsT.Decompress(dec, 0);
					c.GpsTimes[c.GpsLast] += c.GpsDiffs[c.GpsLast];
					c.GpsExtreme[c.GpsLast] = 0;
					return;
				case 1:
				{
					c.GpsNext = (c.GpsNext + 1) & 3;
					long num2 = c.GpsTimes[c.GpsLast];
					long num3 = c.GpsT.Decompress(dec, (int)(num2 >> 32), 8u);
					num3 <<= 32;
					num3 |= dec.ReadInt();
					c.GpsTimes[c.GpsNext] = num3;
					c.GpsLast = c.GpsNext;
					c.GpsDiffs[c.GpsLast] = 0;
					c.GpsExtreme[c.GpsLast] = 0;
					return;
				}
				default:
					c.GpsLast = (c.GpsLast + num - 1) & 3;
					break;
				}
				continue;
			}
			ctx = c;
			int num4 = (int)dec.DecodeSymbol(ctx.GpsMulti ?? (ctx.GpsMulti = new ArithmeticModel(515u)));
			gpsLast = c.GpsLast;
			if (num4 == 1)
			{
				c.GpsTimes[gpsLast] += c.GpsT.Decompress(dec, c.GpsDiffs[gpsLast], 1u);
				c.GpsExtreme[gpsLast] = 0;
				return;
			}
			if (num4 < 511)
			{
				int num5;
				if (num4 == 0)
				{
					num5 = c.GpsT.Decompress(dec, 0, 7u);
					if (++c.GpsExtreme[gpsLast] > 3)
					{
						c.GpsDiffs[gpsLast] = num5;
						c.GpsExtreme[gpsLast] = 0;
					}
				}
				else if (num4 < 500)
				{
					num5 = c.GpsT.Decompress(dec, num4 * c.GpsDiffs[gpsLast], (num4 < 10) ? 2u : 3u);
				}
				else if (num4 == 500)
				{
					num5 = c.GpsT.Decompress(dec, 500 * c.GpsDiffs[gpsLast], 4u);
					if (++c.GpsExtreme[gpsLast] > 3)
					{
						c.GpsDiffs[gpsLast] = num5;
						c.GpsExtreme[gpsLast] = 0;
					}
				}
				else
				{
					num4 = 500 - num4;
					if (num4 > -10)
					{
						num5 = c.GpsT.Decompress(dec, num4 * c.GpsDiffs[gpsLast], 5u);
					}
					else
					{
						num5 = c.GpsT.Decompress(dec, -10 * c.GpsDiffs[gpsLast], 6u);
						if (++c.GpsExtreme[gpsLast] > 3)
						{
							c.GpsDiffs[gpsLast] = num5;
							c.GpsExtreme[gpsLast] = 0;
						}
					}
				}
				c.GpsTimes[gpsLast] += num5;
				return;
			}
			if (num4 == 511)
			{
				break;
			}
			c.GpsLast = (gpsLast + num4 - 511) & 3;
		}
		c.GpsNext = (c.GpsNext + 1) & 3;
		long num6 = c.GpsT.Decompress(dec, (int)(c.GpsTimes[gpsLast] >> 32), 8u);
		num6 <<= 32;
		num6 |= dec.ReadInt();
		c.GpsTimes[c.GpsNext] = num6;
		c.GpsLast = c.GpsNext;
		c.GpsDiffs[c.GpsLast] = 0;
		c.GpsExtreme[c.GpsLast] = 0;
	}

	public override void ReadLayerSizes(ByteCursor c)
	{
		for (int i = 0; i < 9; i++)
		{
			sizes[i] = c.ReadU32();
		}
	}

	public override void ReadLayers(ByteCursor c)
	{
		chanXy.Load(c, (int)sizes[0]);
		lz.Load(c, (int)sizes[1]);
		lcls.Load(c, (int)sizes[2]);
		lflags.Load(c, (int)sizes[3]);
		lint.Load(c, (int)sizes[4]);
		langle.Load(c, (int)sizes[5]);
		luser.Load(c, (int)sizes[6]);
		lsrc.Load(c, (int)sizes[7]);
		lgps.Load(c, (int)sizes[8]);
		_ = chanXy.Active;
	}
}
