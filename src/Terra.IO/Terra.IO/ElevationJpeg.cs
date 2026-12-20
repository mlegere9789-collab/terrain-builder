using System;
using System.IO;

namespace Terra.IO;

public static class ElevationJpeg
{
	private sealed class Huff
	{
		public readonly int[] MaxCode = new int[18];

		public readonly int[] ValPtr = new int[17];

		public readonly int[] MinCode = new int[17];

		public byte[] Vals = Array.Empty<byte>();

		public static Huff Build(byte[] counts, byte[] vals)
		{
			Huff huff = new Huff
			{
				Vals = vals
			};
			int num = 0;
			int num2 = 0;
			for (int i = 1; i <= 16; i++)
			{
				huff.ValPtr[i] = num2;
				huff.MinCode[i] = num;
				num += counts[i - 1];
				num2 += counts[i - 1];
				huff.MaxCode[i] = ((counts[i - 1] == 0) ? (-1) : (num - 1));
				num <<= 1;
			}
			huff.MaxCode[17] = int.MaxValue;
			return huff;
		}
	}

	public sealed record Result(int Width, int Height, int Precision, ushort[] Samples, int Components = 1);

	private sealed class Frame
	{
		public int Type;

		public int Width;

		public int Height;

		public int Precision;

		public int[] Id = Array.Empty<int>();

		public int[] Tq = Array.Empty<int>();

		public ushort[][] Planes = Array.Empty<ushort[]>();

		public int Scans;
	}

	public sealed record Expect(int Width, int Height, int Components, int Precision);

	private sealed class BitReader
	{
		private readonly byte[] _b;

		public int Pos;

		private uint _acc;

		private int _nb;

		private bool _marker;

		public BitReader(byte[] b, int pos)
		{
			_b = b;
			Pos = pos;
		}

		public int Bit()
		{
			if (_nb == 0)
			{
				if (_marker || Pos >= _b.Length)
				{
					_acc = 0u;
					_nb = 8;
				}
				else
				{
					int num = _b[Pos];
					if (num == 255)
					{
						if (((Pos + 1 < _b.Length) ? _b[Pos + 1] : 217) == 0)
						{
							Pos += 2;
							_acc = 255u;
							_nb = 8;
						}
						else
						{
							_marker = true;
							_acc = 0u;
							_nb = 8;
						}
					}
					else
					{
						Pos++;
						_acc = (uint)num;
						_nb = 8;
					}
				}
			}
			_nb--;
			return (int)((_acc >> _nb) & 1);
		}

		public int Bits(int n)
		{
			int num = 0;
			for (int i = 0; i < n; i++)
			{
				num = (num << 1) | Bit();
			}
			return num;
		}

		public int Decode(Huff hf)
		{
			int num = 0;
			for (int i = 1; i <= 16; i++)
			{
				num = (num << 1) | Bit();
				if (hf.MaxCode[i] >= 0 && num <= hf.MaxCode[i] && num >= hf.MinCode[i])
				{
					return hf.Vals[hf.ValPtr[i] + num - hf.MinCode[i]];
				}
			}
			throw Bad("bad Huffman code");
		}

		public void Restart()
		{
			_nb = 0;
			_marker = false;
			while (Pos + 1 < _b.Length && (_b[Pos] != byte.MaxValue || _b[Pos + 1] < 208 || _b[Pos + 1] > 215))
			{
				Pos++;
			}
			Pos += 2;
		}

		public int End()
		{
			_nb = 0;
			while (Pos + 1 < _b.Length && (_b[Pos] != byte.MaxValue || _b[Pos + 1] == 0 || (_b[Pos + 1] >= 208 && _b[Pos + 1] <= 215) || _b[Pos + 1] == byte.MaxValue))
			{
				Pos++;
			}
			return Math.Min(Pos, _b.Length);
		}
	}

	private static readonly byte[] Zz = new byte[64]
	{
		0, 1, 8, 16, 9, 2, 3, 10, 17, 24,
		32, 25, 18, 11, 4, 5, 12, 19, 26, 33,
		40, 48, 41, 34, 27, 20, 13, 6, 7, 14,
		21, 28, 35, 42, 49, 56, 57, 50, 43, 36,
		29, 22, 15, 23, 30, 37, 44, 51, 58, 59,
		52, 45, 38, 31, 39, 46, 53, 60, 61, 54,
		47, 55, 62, 63
	};

	private const int CB = 13;

	private static Exception Bad(string why)
	{
		return new InvalidDataException("JPEG: " + why);
	}

	public static Result Decode(byte[] data, byte[]? tables, JpegTiffInfo? info = null, byte[]? fileForTables = null, Expect? expect = null)
	{
		try
		{
			return DecodeCore(data, tables, info, fileForTables, expect);
		}
		catch (Exception ex) when (((ex is IndexOutOfRangeException || ex is ArgumentException || ex is OverflowException) ? 1 : 0) != 0)
		{
			throw Bad("the stream is cut or damaged (" + ex.GetType().Name + ")");
		}
	}

	private static Result DecodeCore(byte[] data, byte[]? tables, JpegTiffInfo? info, byte[]? fileForTables, Expect? expect)
	{
		Expect expect2 = expect;
		byte[] data2 = data;
		ushort[][] q = new ushort[4][];
		Huff?[] dc = new Huff[4];
		Huff?[] ac = new Huff[4];
		int ri = info?.RestartInterval ?? 0;
		Frame fr = null;
		if (info != null && fileForTables != null)
		{
			for (int i = 0; i < info.QOffsets.Length && i < 4; i++)
			{
				if (info.QOffsets[i] < 0 || info.QOffsets[i] + 64 > fileForTables.Length)
				{
					throw Bad("a quantisation table lies outside the file");
				}
				ushort[] array = new ushort[64];
				for (int j = 0; j < 64; j++)
				{
					array[Zz[j]] = fileForTables[info.QOffsets[i] + j];
				}
				q[i] = array;
			}
			for (int k = 0; k < info.DcOffsets.Length && k < 4; k++)
			{
				dc[k] = ReadTable(fileForTables, (int)info.DcOffsets[k]);
			}
			for (int l = 0; l < info.AcOffsets.Length && l < 4; l++)
			{
				ac[l] = ReadTable(fileForTables, (int)info.AcOffsets[l]);
			}
		}
		if (tables != null)
		{
			Walk(tables, scans: false);
		}
		Walk(data2, scans: true);
		if (fr == null || fr.Scans == 0)
		{
			throw Bad("no scan");
		}
		int num = fr.Planes.Length;
		int num2 = fr.Width * fr.Height;
		ushort[] array2 = new ushort[num2 * num];
		if (num == 1)
		{
			array2 = fr.Planes[0];
		}
		else
		{
			for (int m = 0; m < num; m++)
			{
				for (int n = 0; n < num2; n++)
				{
					array2[n * num + m] = fr.Planes[m][n];
				}
			}
		}
		return new Result(fr.Width, fr.Height, fr.Precision, array2, num);
		void Walk(byte[] b, bool scans)
		{
			int num3 = 0;
			while (num3 + 4 <= b.Length)
			{
				if (b[num3] != byte.MaxValue)
				{
					num3++;
				}
				else
				{
					int num4 = b[num3 + 1];
					switch (num4)
					{
					case 255:
						num3++;
						break;
					default:
						switch (num4)
						{
						case 0:
							break;
						case 217:
							return;
						default:
						{
							int num5 = (b[num3 + 2] << 8) | b[num3 + 3];
							int num6 = num3 + 4;
							int num7 = num3 + 2 + num5;
							if (num5 < 2 || num7 > b.Length)
							{
								throw Bad("segment overruns");
							}
							switch (num4)
							{
							case 219:
							{
								int num17 = num6;
								while (num17 < num7)
								{
									int num18 = b[num17] >> 4;
									int num19 = b[num17] & 0xF;
									num17++;
									if (num19 > 3 || num18 > 1 || num17 + 64 * (num18 + 1) > num7)
									{
										throw Bad("bad quantisation table");
									}
									ushort[] array6 = new ushort[64];
									for (int num20 = 0; num20 < 64; num20++)
									{
										array6[Zz[num20]] = ((num18 == 0) ? b[num17++] : ((ushort)((b[num17++] << 8) | b[num17++])));
									}
									q[num19] = array6;
								}
								break;
							}
							case 196:
							{
								int num12 = num6;
								while (num12 < num7)
								{
									if (num12 + 17 > num7)
									{
										throw Bad("bad Huffman table");
									}
									int num13 = b[num12] >> 4;
									int num14 = b[num12] & 0xF;
									num12++;
									byte[] array3 = new byte[16];
									Array.Copy(b, num12, array3, 0, 16);
									num12 += 16;
									int num15 = 0;
									byte[] array4 = array3;
									foreach (byte b2 in array4)
									{
										num15 += b2;
									}
									if (num14 > 3 || num12 + num15 > num7)
									{
										throw Bad("bad Huffman table");
									}
									byte[] array5 = new byte[num15];
									Array.Copy(b, num12, array5, 0, num15);
									num12 += num15;
									Huff huff = Huff.Build(array3, array5);
									if (num13 == 0)
									{
										dc[num14] = huff;
									}
									else
									{
										ac[num14] = huff;
									}
								}
								break;
							}
							case 192:
							case 193:
							case 195:
							{
								if (num7 < num6 + 6)
								{
									throw Bad("frame header cut");
								}
								Frame frame = new Frame
								{
									Type = num4,
									Precision = b[num6],
									Height = ((b[num6 + 1] << 8) | b[num6 + 2]),
									Width = ((b[num6 + 3] << 8) | b[num6 + 4])
								};
								int num8 = b[num6 + 5];
								if (num8 < 1 || num8 > 4)
								{
									throw new NotSupportedException($"{num8}-component JPEG elevation data (1 to 4 are read)");
								}
								if ((num4 == 195 && (frame.Precision < 2 || frame.Precision > 16)) || (num4 != 195 && frame.Precision != 8 && frame.Precision != 12))
								{
									throw new NotSupportedException($"{frame.Precision}-bit JPEG");
								}
								if (frame.Width <= 0 || frame.Height <= 0 || (long)frame.Width * (long)frame.Height * num8 > 536870912 || num7 < num6 + 6 + 3 * num8)
								{
									throw Bad("bad frame");
								}
								if (expect2 != null)
								{
									if (frame.Width != expect2.Width || frame.Height != expect2.Height)
									{
										throw Bad($"the frame is {frame.Width} x {frame.Height}, the chunk {expect2.Width} x {expect2.Height}");
									}
									if (num8 != expect2.Components)
									{
										throw Bad($"the JPEG has {num8} components, the TIFF {expect2.Components} samples per pixel");
									}
									if (frame.Precision != expect2.Precision)
									{
										throw Bad($"the JPEG has {frame.Precision}-bit samples, the TIFF {expect2.Precision} bits per sample");
									}
								}
								if ((long)frame.Width * (long)frame.Height * num8 > (long)data2.Length * (long)((num4 == 195) ? 8 : 256) + 65536)
								{
									throw Bad("the frame is larger than its data could fill");
								}
								frame.Id = new int[num8];
								frame.Tq = new int[num8];
								for (int num9 = 0; num9 < num8; num9++)
								{
									frame.Id[num9] = b[num6 + 6 + 3 * num9];
									int num10 = b[num6 + 7 + 3 * num9];
									frame.Tq[num9] = b[num6 + 8 + 3 * num9];
									if (frame.Tq[num9] > 3)
									{
										throw Bad("bad frame");
									}
									if (num8 > 1 && num10 != 17)
									{
										throw new NotSupportedException("JPEG components with different sampling (subsampled colour imagery, not elevation bands)");
									}
								}
								frame.Planes = new ushort[num8][];
								for (int num11 = 0; num11 < num8; num11++)
								{
									frame.Planes[num11] = new ushort[frame.Width * frame.Height];
								}
								fr = frame;
								break;
							}
							case 194:
								throw new NotSupportedException("progressive JPEG elevation data (TIFF writers use sequential JPEG)");
							case 197:
							case 198:
							case 199:
							case 201:
							case 202:
							case 203:
							case 205:
							case 206:
							case 207:
								throw new NotSupportedException("arithmetic-coded or hierarchical JPEG (not used in TIFF)");
							case 221:
								if (num7 < num6 + 2)
								{
									throw Bad("bad restart interval");
								}
								ri = (b[num6] << 8) | b[num6 + 1];
								break;
							case 218:
								if (fr == null)
								{
									throw Bad("scan before frame");
								}
								if (!scans)
								{
									return;
								}
								num7 = Scan(b, num6, num7, fr, q, dc, ac, ri);
								fr.Scans++;
								break;
							}
							num3 = num7;
							goto end_IL_0026;
						}
						}
						goto case 1;
					case 1:
					case 208:
					case 209:
					case 210:
					case 211:
					case 212:
					case 213:
					case 214:
					case 215:
					case 216:
						{
							num3 += 2;
							break;
						}
						end_IL_0026:
						break;
					}
				}
			}
		}
	}

	private static Huff ReadTable(byte[] f, int off)
	{
		if (off < 0 || off + 16 > f.Length)
		{
			throw Bad("a Huffman table lies outside the file");
		}
		byte[] array = new byte[16];
		Array.Copy(f, off, array, 0, 16);
		int num = 0;
		byte[] array2 = array;
		foreach (byte b in array2)
		{
			num += b;
		}
		byte[] array3 = new byte[num];
		Array.Copy(f, off + 16, array3, 0, num);
		return Huff.Build(array, array3);
	}

	private static int Extend(int v, int t)
	{
		if (t != 0)
		{
			if (v >= 1 << t - 1)
			{
				return v;
			}
			return v - (1 << t) + 1;
		}
		return 0;
	}

	private static int Scan(byte[] b, int s, int e, Frame fr, ushort[][] q, Huff?[] dc, Huff?[] ac, int ri)
	{
		int num = b[s];
		if (num < 1 || num > fr.Planes.Length || e < s + 1 + 2 * num + 3)
		{
			throw Bad("bad scan header");
		}
		int[] array = new int[num];
		Huff[] array2 = new Huff[num];
		Huff[] array3 = new Huff[num];
		for (int i = 0; i < num; i++)
		{
			int value = b[s + 1 + 2 * i];
			int num2 = b[s + 2 + 2 * i];
			array[i] = Array.IndexOf(fr.Id, value);
			if (array[i] < 0)
			{
				throw Bad("scan names an unknown component");
			}
			array2[i] = dc[(num2 >> 4) & 3] ?? throw Bad("missing Huffman table");
			if (fr.Type != 195)
			{
				array3[i] = ac[num2 & 3] ?? throw Bad("missing Huffman table");
			}
		}
		int predictor = b[s + 1 + 2 * num];
		int pt = b[s + 3 + 2 * num] & 0xF;
		BitReader bitReader = new BitReader(b, e);
		if (fr.Type == 195)
		{
			LosslessScan(bitReader, fr, array, array2, predictor, pt, ri, num);
			return bitReader.End();
		}
		if (num != fr.Planes.Length && num != 1)
		{
			throw new NotSupportedException("JPEG scan with some of several components");
		}
		int num3 = (fr.Width + 7) / 8;
		int num4 = (fr.Height + 7) / 8;
		int precision = fr.Precision;
		int max = (1 << precision) - 1;
		int center = 1 << precision - 1;
		int pass = ((precision != 8) ? 1 : 2);
		int[] array4 = new int[num];
		int[] array5 = new int[64];
		long[] array6 = new long[64];
		int num5 = 0;
		for (int j = 0; j < num4; j++)
		{
			int num6 = 0;
			while (num6 < num3)
			{
				if (ri > 0 && num5 > 0 && num5 % ri == 0)
				{
					bitReader.Restart();
					Array.Clear(array4, 0, num);
				}
				for (int k = 0; k < num; k++)
				{
					ushort[] q2 = q[fr.Tq[array[k]]] ?? throw Bad("missing quantisation table");
					Array.Clear(array5, 0, 64);
					int num7 = bitReader.Decode(array2[k]);
					int num8 = Extend(bitReader.Bits(num7), num7);
					array4[k] += num8;
					array5[0] = (short)array4[k];
					int num9 = 1;
					while (num9 < 64)
					{
						int num10 = bitReader.Decode(array3[k]);
						int num11 = num10 >> 4;
						int num12 = num10 & 0xF;
						if (num12 == 0)
						{
							if (num11 != 15)
							{
								break;
							}
							num9 += 16;
							continue;
						}
						num9 += num11;
						if (num9 > 63)
						{
							throw Bad("coefficient index overrun");
						}
						array5[Zz[num9]] = (short)Extend(bitReader.Bits(num12), num12);
						num9++;
					}
					Idct(array5, q2, array6, pass, precision);
					ushort[] array7 = fr.Planes[array[k]];
					for (int l = 0; l < 8; l++)
					{
						int num13 = j * 8 + l;
						if (num13 >= fr.Height)
						{
							break;
						}
						for (int m = 0; m < 8; m++)
						{
							int num14 = num6 * 8 + m;
							if (num14 >= fr.Width)
							{
								break;
							}
							array7[num13 * fr.Width + num14] = (ushort)RangeLimit((int)array6[l * 8 + m], max, center);
						}
					}
				}
				num6++;
				num5++;
			}
		}
		return bitReader.End();
	}

	private static void LosslessScan(BitReader br, Frame fr, int[] comp, Huff[] dcT, int predictor, int pt, int ri, int ns)
	{
		if (ns != fr.Planes.Length)
		{
			throw new NotSupportedException("lossless JPEG scan with some of several components");
		}
		if (predictor < 1 || predictor > 7)
		{
			throw Bad("bad lossless predictor");
		}
		int width = fr.Width;
		int height = fr.Height;
		int precision = fr.Precision;
		if (pt >= precision)
		{
			throw Bad("bad point transform");
		}
		if (ri > 0 && ri % width != 0)
		{
			throw Bad("restart interval is not a whole number of rows (libjpeg refuses it too)");
		}
		int num = ((ri > 0) ? (ri / width) : int.MaxValue);
		int num2 = 0;
		int num3 = ((precision == 16) ? 65535 : ((1 << precision) - 1));
		int[][] array = new int[ns][];
		for (int i = 0; i < ns; i++)
		{
			array[i] = new int[width * height];
		}
		for (int j = 0; j < height; j++)
		{
			if (j > 0 && ri > 0 && j % num == 0)
			{
				br.Restart();
				num2 = j;
			}
			for (int k = 0; k < width; k++)
			{
				for (int l = 0; l < ns; l++)
				{
					int[] array2 = array[l];
					int num4 = j * width + k;
					int num5 = br.Decode(dcT[l]);
					int num6 = num5 switch
					{
						16 => 32768, 
						0 => 0, 
						_ => Extend(br.Bits(num5), num5), 
					};
					if (num5 > 16)
					{
						throw Bad("bad difference category");
					}
					int num7;
					if (j == num2)
					{
						num7 = ((k == 0) ? (1 << precision - pt - 1) : array2[num4 - 1]);
					}
					else if (k == 0)
					{
						num7 = array2[num4 - width];
					}
					else
					{
						int num8 = array2[num4 - 1];
						int num9 = array2[num4 - width];
						int num10 = array2[num4 - width - 1];
						num7 = predictor switch
						{
							1 => num8, 
							2 => num9, 
							3 => num10, 
							4 => num8 + num9 - num10, 
							5 => num8 + (num9 - num10 >> 1), 
							6 => num9 + (num8 - num10 >> 1), 
							_ => num8 + num9 >> 1, 
						};
					}
					int num11 = (array2[num4] = (num7 + num6) & 0xFFFF);
					fr.Planes[comp[l]][num4] = (ushort)((num11 << pt) & num3);
				}
			}
		}
	}

	private static long Ds(long x, int n)
	{
		return x + (1L << n - 1) >> n;
	}

	private static int RangeLimit(int v, int max, int center)
	{
		int num = 4 * (max + 1);
		int num2 = v & (num - 1);
		if (num2 >= center)
		{
			if (num2 >= 2 * (max + 1))
			{
				if (num2 >= num - center)
				{
					return num2 - (num - center);
				}
				return 0;
			}
			return max;
		}
		return num2 + center;
	}

	private static void Idct(int[] c, ushort[] q, long[] o, int pass1, int prec)
	{
		int[] c2 = c;
		ushort[] q2 = q;
		long[] o2 = o;
		long[] ws = new long[64];
		int col;
		for (col = 0; col < 8; col++)
		{
			bool flag = true;
			for (int j = 1; j < 8; j++)
			{
				if (c2[j * 8 + col] != 0)
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				long num = (long)c2[col] * (long)q2[col] << pass1;
				for (int k = 0; k < 8; k++)
				{
					ws[k * 8 + col] = num;
				}
			}
			else
			{
				Core((int i) => (long)c2[i * 8 + col] * (long)q2[i * 8 + col], delegate(int i, long v)
				{
					ws[i * 8 + col] = v;
				}, 13 - pass1);
			}
		}
		for (int l = 0; l < 8; l++)
		{
			int rr = l * 8;
			bool flag2 = true;
			for (int m = 1; m < 8; m++)
			{
				if (ws[rr + m] != 0L)
				{
					flag2 = false;
					break;
				}
			}
			if (flag2)
			{
				long num2 = Ds(ws[rr], pass1 + 3);
				for (int n = 0; n < 8; n++)
				{
					o2[rr + n] = num2;
				}
			}
			else
			{
				Core((int i) => ws[rr + i], delegate(int i, long v)
				{
					o2[rr + i] = v;
				}, 13 + pass1 + 3);
			}
		}
	}

	private static void Core(Func<int, long> inp, Action<int, long> set, int descale)
	{
		long num = inp(2);
		long num2 = inp(6);
		long num3 = (num + num2) * 4433;
		long num4 = num3 + num2 * -15137;
		long num5 = num3 + num * 6270;
		num = inp(0);
		num2 = inp(4);
		long num6 = num + num2 << 13;
		long num7 = num - num2 << 13;
		long num8 = num6 + num5;
		long num9 = num6 - num5;
		long num10 = num7 + num4;
		long num11 = num7 - num4;
		num6 = inp(7);
		num7 = inp(5);
		num4 = inp(3);
		num5 = inp(1);
		num3 = num6 + num5;
		num = num7 + num4;
		num2 = num6 + num4;
		long num12 = num7 + num5;
		long num13 = (num2 + num12) * 9633;
		num6 *= 2446;
		num7 *= 16819;
		num4 *= 25172;
		num5 *= 12299;
		num3 *= -7373;
		num *= -20995;
		num2 *= -16069;
		num12 *= -3196;
		num2 += num13;
		num12 += num13;
		num6 += num3 + num2;
		num7 += num + num12;
		num4 += num + num2;
		num5 += num3 + num12;
		set(0, Ds(num8 + num5, descale));
		set(7, Ds(num8 - num5, descale));
		set(1, Ds(num10 + num4, descale));
		set(6, Ds(num10 - num4, descale));
		set(2, Ds(num11 + num7, descale));
		set(5, Ds(num11 - num7, descale));
		set(3, Ds(num9 + num6, descale));
		set(4, Ds(num9 - num6, descale));
	}
}
