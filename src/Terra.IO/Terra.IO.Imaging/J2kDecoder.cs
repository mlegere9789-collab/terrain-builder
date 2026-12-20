using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;

namespace Terra.IO.Imaging;

internal sealed class J2kDecoder
{
	private sealed class Tile
	{
		public int Index;

		public int X0;

		public int Y0;

		public int X1;

		public int Y1;

		public J2kParams P;

		public J2kTileComp[] C = Array.Empty<J2kTileComp>();

		public byte[] Body = Array.Empty<byte>();

		public byte[]? Packed;
	}

	private sealed class Rect
	{
		public int X0;

		public int Y0;

		public int X1;

		public int Y1;

		public int W => Math.Max(0, X1 - X0);

		public int H => Math.Max(0, Y1 - Y0);

		public bool Empty
		{
			get
			{
				if (X1 > X0)
				{
					return Y1 <= Y0;
				}
				return true;
			}
		}
	}

	private readonly Stream _s;

	private readonly string _path;

	public int Xsiz;

	public int Ysiz;

	public int XOsiz;

	public int YOsiz;

	public int XTsiz;

	public int YTsiz;

	public int XTOsiz;

	public int YTOsiz;

	public int Csiz;

	public int[] Prec = Array.Empty<int>();

	public bool[] Signed = Array.Empty<bool>();

	public int[] XR = Array.Empty<int>();

	public int[] YR = Array.Empty<int>();

	private J2kParams _main;

	private int _tilesX;

	private int _tilesY;

	private readonly Dictionary<int, List<(long pos, long len)>> _tileParts = new Dictionary<int, List<(long, long)>>();

	private readonly List<byte[]> _ppm = new List<byte[]>();

	private byte[]? _ppmAll;

	private readonly Dictionary<long, byte[]> _ppmByPart = new Dictionary<long, byte[]>();

	private long _codestreamEnd;

	private long _csStart;

	private readonly Tier1 _t1 = new Tier1();

	private const int Margin = 5;

	private const float Alpha = -1.5861343f;

	private const float Beta = -0.052980117f;

	private const float Gamma = 0.8829111f;

	private const float Delta = 0.44350687f;

	private const float K = 1.2301741f;

	public int Width => Xsiz - XOsiz;

	public int Height => Ysiz - YOsiz;

	public bool Truncated { get; private set; }

	public int TilesDecoded { get; private set; }

	public int CodeBlocksDecoded { get; private set; }

	public int CodeBlocksTotal { get; private set; }

	public J2kDecoder(Stream s, long start, long end, string path)
	{
		_s = s;
		_path = path;
		_csStart = start;
		_codestreamEnd = end;
		ParseMain(start);
	}

	private TerraException Bad(string w)
	{
		return Raster.Bad(_path, "JPEG 2000: " + w);
	}

	private int RdU8()
	{
		int num = _s.ReadByte();
		if (num < 0)
		{
			throw Bad("codestream ends early");
		}
		return num;
	}

	private int RdU16()
	{
		return (RdU8() << 8) | RdU8();
	}

	private int RdU32()
	{
		return (RdU16() << 16) | RdU16();
	}

	private static int CeilDiv(int a, int b)
	{
		return (int)(((long)a + (long)b - 1) / b);
	}

	private static int FloorDiv(int a, int b)
	{
		return a / b;
	}

	private static int Ceil2(int a, int n)
	{
		return (int)(a + (1L << n) - 1 >> n);
	}

	private void ParseMain(long start)
	{
		_s.Position = start;
		if (RdU16() != 65359)
		{
			throw Bad("no SOC marker");
		}
		if (RdU16() != 65361)
		{
			throw Bad("SIZ must follow SOC");
		}
		int num = RdU16();
		RdU16();
		Xsiz = RdU32();
		Ysiz = RdU32();
		XOsiz = RdU32();
		YOsiz = RdU32();
		XTsiz = RdU32();
		YTsiz = RdU32();
		XTOsiz = RdU32();
		YTOsiz = RdU32();
		Csiz = RdU16();
		if (Csiz < 1 || Csiz > 16384 || XTsiz <= 0 || YTsiz <= 0 || Xsiz <= XOsiz || Ysiz <= YOsiz || num != 38 + 3 * Csiz)
		{
			throw Bad("bad SIZ");
		}
		Prec = new int[Csiz];
		Signed = new bool[Csiz];
		XR = new int[Csiz];
		YR = new int[Csiz];
		for (int i = 0; i < Csiz; i++)
		{
			int num2 = RdU8();
			Signed[i] = (num2 & 0x80) != 0;
			Prec[i] = (num2 & 0x7F) + 1;
			XR[i] = RdU8();
			YR[i] = RdU8();
			if (XR[i] == 0 || YR[i] == 0 || Prec[i] > 30)
			{
				throw Bad("bad component");
			}
		}
		if (XTOsiz > XOsiz || YTOsiz > YOsiz)
		{
			throw Bad("tile origin beyond image origin");
		}
		_tilesX = CeilDiv(Xsiz - XTOsiz, XTsiz);
		_tilesY = CeilDiv(Ysiz - YTOsiz, YTsiz);
		if ((long)_tilesX * (long)_tilesY > 65535)
		{
			throw Bad("more than 65,535 tiles");
		}
		if ((long)(Xsiz - XOsiz) * (long)(Ysiz - YOsiz) > 2048 * _s.Length + 1000000)
		{
			throw Bad("image size is impossible for the length of the file");
		}
		_main = new J2kParams(Csiz);
		SortedDictionary<int, byte[]> sortedDictionary = new SortedDictionary<int, byte[]>();
		while (true)
		{
			int num3 = RdU16();
			switch (num3)
			{
			case 65424:
				_s.Seek(-2L, SeekOrigin.Current);
				break;
			default:
			{
				if ((num3 & 0xFF00) != 65280)
				{
					throw Bad("bad marker in main header");
				}
				int num4 = RdU16() - 2;
				byte[] array = new byte[num4];
				if (_s.Read(array, 0, num4) < num4)
				{
					throw Bad("main header ends early");
				}
				if (num3 == 65376)
				{
					sortedDictionary[array[0]] = Compat.SliceFrom(array, 1);
				}
				else
				{
					ApplyMarker(_main, num3, array);
				}
				continue;
			}
			case 65497:
				break;
			}
			break;
		}
		if (!_main.HasCod || _main.QcdDefault == null)
		{
			throw Bad("missing COD or QCD");
		}
		for (int j = 0; j < Csiz; j++)
		{
			ref J2kCompCoding reference = ref _main.Cod[j];
			if (reference == null)
			{
				reference = _main.CodDefault.Clone();
			}
			ref J2kQuant reference2 = ref _main.Qcd[j];
			if (reference2 == null)
			{
				reference2 = _main.QcdDefault.Clone();
			}
		}
		if (sortedDictionary.Count > 0)
		{
			MemoryStream memoryStream = new MemoryStream();
			foreach (KeyValuePair<int, byte[]> item in sortedDictionary)
			{
				memoryStream.Write(item.Value);
			}
			_ppmAll = memoryStream.ToArray();
		}
		IndexTileParts();
	}

	private void ApplyMarker(J2kParams p, int m, byte[] seg)
	{
		switch (m)
		{
		case 65362:
		{
			int num3 = seg[0];
			p.Sop = (num3 & 2) != 0;
			p.Eph = (num3 & 4) != 0;
			p.Prog = seg[1];
			p.Layers = (seg[2] << 8) | seg[3];
			p.Mct = seg[4];
			J2kCompCoding j2kCompCoding = (p.CodDefault = ParseSp(seg, 5, (num3 & 1) != 0));
			p.HasCod = true;
			for (int i = 0; i < Csiz; i++)
			{
				if (!p.CodExplicit[i])
				{
					p.Cod[i] = j2kCompCoding.Clone();
				}
			}
			if (p.Layers < 1)
			{
				throw Bad("zero layers");
			}
			break;
		}
		case 65363:
		{
			int o = 0;
			int num4 = ((Csiz < 257) ? seg[o++] : ((seg[o++] << 8) | seg[o++]));
			int num5 = seg[o++];
			if (num4 < Csiz)
			{
				p.Cod[num4] = ParseSp(seg, o, (num5 & 1) != 0);
				p.CodExplicit[num4] = true;
			}
			break;
		}
		case 65372:
		{
			J2kQuant j2kQuant = (p.QcdDefault = ParseQ(seg, 0, seg.Length));
			for (int j = 0; j < Csiz; j++)
			{
				if (!p.QcdExplicit[j])
				{
					p.Qcd[j] = j2kQuant.Clone();
				}
			}
			break;
		}
		case 65373:
		{
			int num10 = 0;
			int num11 = ((Csiz < 257) ? seg[num10++] : ((seg[num10++] << 8) | seg[num10++]));
			if (num11 < Csiz)
			{
				p.Qcd[num11] = ParseQ(seg, num10, seg.Length - num10);
				p.QcdExplicit[num11] = true;
			}
			break;
		}
		case 65374:
		{
			int num6 = 0;
			int num7 = ((Csiz < 257) ? seg[num6++] : ((seg[num6++] << 8) | seg[num6++]));
			int num8 = seg[num6++];
			int num9 = seg[num6++];
			if (num7 < Csiz && num8 == 0)
			{
				p.Roi[num7] = num9;
			}
			break;
		}
		case 65375:
		{
			int num = 0;
			List<J2kPoc> list = new List<J2kPoc>();
			int num2 = ((Csiz < 257) ? 1 : 2);
			while (num < seg.Length)
			{
				J2kPoc j2kPoc = new J2kPoc
				{
					Rs = seg[num++]
				};
				j2kPoc.Cs = ((num2 == 1) ? seg[num++] : ((seg[num++] << 8) | seg[num++]));
				j2kPoc.Lye = (seg[num++] << 8) | seg[num++];
				j2kPoc.Re = seg[num++];
				j2kPoc.Ce = ((num2 == 1) ? seg[num++] : ((seg[num++] << 8) | seg[num++]));
				if (j2kPoc.Ce == 0)
				{
					j2kPoc.Ce = ((num2 == 1) ? 256 : 16384);
				}
				j2kPoc.Prog = seg[num++];
				list.Add(j2kPoc);
			}
			p.Poc = ((p.Poc == null) ? list.ToArray() : p.Poc.Concat(list).ToArray());
			break;
		}
		}
	}

	private J2kCompCoding ParseSp(byte[] seg, int o, bool precincts)
	{
		J2kCompCoding j2kCompCoding = new J2kCompCoding
		{
			Levels = seg[o++]
		};
		if (j2kCompCoding.Levels > 32)
		{
			throw Bad("too many decomposition levels");
		}
		j2kCompCoding.Xcb = (seg[o++] & 0xF) + 2;
		j2kCompCoding.Ycb = (seg[o++] & 0xF) + 2;
		j2kCompCoding.Style = seg[o++];
		j2kCompCoding.Transform = seg[o++];
		if (j2kCompCoding.Xcb > 10 || j2kCompCoding.Ycb > 10 || j2kCompCoding.Xcb + j2kCompCoding.Ycb > 12)
		{
			throw Bad("bad code-block size");
		}
		j2kCompCoding.PPx = new int[j2kCompCoding.Levels + 1];
		j2kCompCoding.PPy = new int[j2kCompCoding.Levels + 1];
		for (int i = 0; i <= j2kCompCoding.Levels; i++)
		{
			if (precincts)
			{
				int num = seg[o++];
				j2kCompCoding.PPx[i] = num & 0xF;
				j2kCompCoding.PPy[i] = num >> 4;
			}
			else
			{
				j2kCompCoding.PPx[i] = 15;
				j2kCompCoding.PPy[i] = 15;
			}
			if (i > 0 && (j2kCompCoding.PPx[i] == 0 || j2kCompCoding.PPy[i] == 0))
			{
				throw Bad("bad precinct size");
			}
		}
		return j2kCompCoding;
	}

	private J2kQuant ParseQ(byte[] seg, int o, int len)
	{
		int num = o + len;
		int num2 = seg[o++];
		J2kQuant j2kQuant = new J2kQuant
		{
			Style = (num2 & 0x1F),
			Guard = num2 >> 5
		};
		List<int> list = new List<int>();
		List<int> list2 = new List<int>();
		if (j2kQuant.Style == 0)
		{
			while (o < num)
			{
				list.Add(seg[o++] >> 3);
				list2.Add(0);
			}
		}
		else
		{
			while (o + 1 < num)
			{
				int num3 = (seg[o++] << 8) | seg[o++];
				list.Add(num3 >> 11);
				list2.Add(num3 & 0x7FF);
			}
		}
		j2kQuant.Exp = list.ToArray();
		j2kQuant.Mant = list2.ToArray();
		if (j2kQuant.Exp.Length == 0)
		{
			throw Bad("empty quantisation marker");
		}
		return j2kQuant;
	}

	private void IndexTileParts()
	{
		long num = _s.Position;
		long codestreamEnd = _codestreamEnd;
		long num4;
		List<(long, long)> value;
		for (int i = 0; num + 12 <= codestreamEnd; value.Add((num, num4)), i++, num += num4)
		{
			_s.Position = num;
			switch (RdU16())
			{
			default:
				Truncated = true;
				break;
			case 65424:
			{
				RdU16();
				int num2 = RdU16();
				long num3 = (uint)RdU32();
				RdU8();
				RdU8();
				if (num2 >= _tilesX * _tilesY)
				{
					throw Bad("tile index out of range");
				}
				num4 = ((num3 == 0L) ? (codestreamEnd - num) : num3);
				if (num4 < 14)
				{
					throw Bad("bad tile-part length");
				}
				if (num + num4 > codestreamEnd)
				{
					num4 = codestreamEnd - num;
					Truncated = true;
				}
				if (!_tileParts.TryGetValue(num2, out value))
				{
					value = (_tileParts[num2] = new List<(long, long)>());
				}
				continue;
			}
			case 65497:
				break;
			}
			break;
		}
		if (_ppmAll == null)
		{
			return;
		}
		int num5 = 0;
		foreach (long item in (from x in _tileParts.SelectMany<KeyValuePair<int, List<(long, long)>>, long>((KeyValuePair<int, List<(long pos, long len)>> kv) => kv.Value.Select(((long pos, long len) v) => v.pos))
			orderby x
			select x).ToList())
		{
			if (num5 + 4 > _ppmAll.Length)
			{
				break;
			}
			int val = (_ppmAll[num5] << 24) | (_ppmAll[num5 + 1] << 16) | (_ppmAll[num5 + 2] << 8) | _ppmAll[num5 + 3];
			num5 += 4;
			val = Math.Min(val, _ppmAll.Length - num5);
			_ppmByPart[item] = Compat.Slice(_ppmAll, num5, num5 + val);
			num5 += val;
		}
	}

	private Tile LoadTile(int index)
	{
		Tile tile = new Tile
		{
			Index = index
		};
		int num = index % _tilesX;
		int num2 = index / _tilesX;
		tile.X0 = Math.Max(XTOsiz + num * XTsiz, XOsiz);
		tile.X1 = Math.Min(XTOsiz + (num + 1) * XTsiz, Xsiz);
		tile.Y0 = Math.Max(YTOsiz + num2 * YTsiz, YOsiz);
		tile.Y1 = Math.Min(YTOsiz + (num2 + 1) * YTsiz, Ysiz);
		J2kParams j2kParams = new J2kParams(Csiz)
		{
			Prog = _main.Prog,
			Layers = _main.Layers,
			Mct = _main.Mct,
			Sop = _main.Sop,
			Eph = _main.Eph,
			HasCod = true,
			Poc = _main.Poc
		};
		for (int i = 0; i < Csiz; i++)
		{
			j2kParams.Cod[i] = _main.Cod[i].Clone();
			j2kParams.Qcd[i] = _main.Qcd[i].Clone();
			j2kParams.Roi[i] = _main.Roi[i];
		}
		MemoryStream memoryStream = new MemoryStream();
		MemoryStream memoryStream2 = new MemoryStream();
		bool flag = false;
		bool flag2 = true;
		foreach (var (num3, num4) in _tileParts[index])
		{
			_s.Position = num3 + 12;
			long num5 = num3 + num4;
			J2kParams j2kParams2 = new J2kParams(Csiz);
			j2kParams2.CodDefault = null;
			while (true)
			{
				int num6 = RdU16();
				if (num6 == 65427)
				{
					break;
				}
				int num7 = RdU16() - 2;
				byte[] array = new byte[num7];
				if (_s.Read(array, 0, num7) < num7)
				{
					throw Bad("tile-part header ends early");
				}
				if (num6 == 65377)
				{
					flag = true;
					memoryStream2.Write(array, 1, array.Length - 1);
				}
				else if (flag2 || num6 == 65375)
				{
					ApplyTileMarker(j2kParams, j2kParams2, num6, array);
				}
			}
			if (_ppmByPart.TryGetValue(num3, out byte[] value))
			{
				flag = true;
				memoryStream2.Write(value);
			}
			long num8 = num5 - _s.Position;
			if (num8 > 0)
			{
				byte[] array2 = new byte[num8];
				int num9 = _s.Read(array2, 0, array2.Length);
				memoryStream.Write(array2, 0, num9);
				if (num9 < num8)
				{
					Truncated = true;
				}
			}
			flag2 = false;
		}
		tile.P = j2kParams;
		tile.Body = memoryStream.ToArray();
		tile.Packed = (flag ? memoryStream2.ToArray() : null);
		BuildTile(tile);
		return tile;
	}

	private void ApplyTileMarker(J2kParams tp, J2kParams scratch, int m, byte[] seg)
	{
		switch (m)
		{
		case 65362:
		{
			int num = seg[0];
			tp.Sop = (num & 2) != 0;
			tp.Eph = (num & 4) != 0;
			tp.Prog = seg[1];
			tp.Layers = (seg[2] << 8) | seg[3];
			tp.Mct = seg[4];
			J2kCompCoding j2kCompCoding = ParseSp(seg, 5, (num & 1) != 0);
			for (int j = 0; j < Csiz; j++)
			{
				if (!tp.CodExplicit[j])
				{
					tp.Cod[j] = j2kCompCoding.Clone();
				}
			}
			break;
		}
		case 65372:
		{
			J2kQuant j2kQuant = ParseQ(seg, 0, seg.Length);
			for (int i = 0; i < Csiz; i++)
			{
				if (!tp.QcdExplicit[i])
				{
					tp.Qcd[i] = j2kQuant.Clone();
				}
			}
			break;
		}
		default:
			ApplyMarker(tp, m, seg);
			break;
		}
	}

	private void BuildTile(Tile t)
	{
		t.C = new J2kTileComp[Csiz];
		for (int i = 0; i < Csiz; i++)
		{
			J2kTileComp j2kTileComp = new J2kTileComp
			{
				Cc = t.P.Cod[i],
				Q = t.P.Qcd[i],
				Roi = t.P.Roi[i]
			};
			j2kTileComp.X0 = CeilDiv(t.X0, XR[i]);
			j2kTileComp.X1 = CeilDiv(t.X1, XR[i]);
			j2kTileComp.Y0 = CeilDiv(t.Y0, YR[i]);
			j2kTileComp.Y1 = CeilDiv(t.Y1, YR[i]);
			int levels = j2kTileComp.Cc.Levels;
			j2kTileComp.Res = new J2kRes[levels + 1];
			for (int j = 0; j <= levels; j++)
			{
				int n = levels - j;
				J2kRes j2kRes = new J2kRes
				{
					X0 = Ceil2(j2kTileComp.X0, n),
					X1 = Ceil2(j2kTileComp.X1, n),
					Y0 = Ceil2(j2kTileComp.Y0, n),
					Y1 = Ceil2(j2kTileComp.Y1, n),
					PPx = j2kTileComp.Cc.PPx[j],
					PPy = j2kTileComp.Cc.PPy[j]
				};
				j2kRes.Pw = ((j2kRes.X1 > j2kRes.X0) ? (Ceil2(j2kRes.X1, j2kRes.PPx) - (j2kRes.X0 >> j2kRes.PPx)) : 0);
				j2kRes.Ph = ((j2kRes.Y1 > j2kRes.Y0) ? (Ceil2(j2kRes.Y1, j2kRes.PPy) - (j2kRes.Y0 >> j2kRes.PPy)) : 0);
				int num = ((j == 0) ? 1 : 3);
				j2kRes.Bands = new J2kBand[num];
				for (int k = 0; k < num; k++)
				{
					int num2 = ((j != 0) ? (k + 1) : 0);
					int num3 = ((j == 0) ? levels : (levels - j + 1));
					int num4 = ((num2 == 1 || num2 == 3) ? 1 : 0);
					int num5 = ((num2 == 2 || num2 == 3) ? 1 : 0);
					J2kBand j2kBand = new J2kBand
					{
						Orient = num2
					};
					if (j == 0)
					{
						j2kBand.X0 = j2kRes.X0;
						j2kBand.X1 = j2kRes.X1;
						j2kBand.Y0 = j2kRes.Y0;
						j2kBand.Y1 = j2kRes.Y1;
					}
					else
					{
						long num6 = 1L << num3 - 1;
						j2kBand.X0 = (int)(j2kTileComp.X0 - num6 * num4 + (1L << num3) - 1 >> num3);
						j2kBand.X1 = (int)(j2kTileComp.X1 - num6 * num4 + (1L << num3) - 1 >> num3);
						j2kBand.Y0 = (int)(j2kTileComp.Y0 - num6 * num5 + (1L << num3) - 1 >> num3);
						j2kBand.Y1 = (int)(j2kTileComp.Y1 - num6 * num5 + (1L << num3) - 1 >> num3);
					}
					int num7 = ((j != 0) ? (3 * (j - 1) + 1 + (num2 - 1)) : 0);
					J2kQuant q = j2kTileComp.Q;
					int num9;
					int num8;
					if (q.Style == 1)
					{
						num8 = q.Exp[0] - ((j != 0) ? (j - 1) : 0);
						num9 = q.Mant[0];
						num8 = ((j != 0) ? (q.Exp[0] - (j - 1)) : q.Exp[0]);
					}
					else
					{
						if (num7 >= q.Exp.Length)
						{
							throw Bad("too few quantisation values");
						}
						num8 = q.Exp[num7];
						num9 = q.Mant[num7];
					}
					j2kBand.Mb = q.Guard + num8 - 1;
					if (j2kTileComp.Cc.Transform == 1)
					{
						j2kBand.Step = 1.0;
					}
					else
					{
						j2kBand.Step = (1.0 + (double)num9 / 2048.0) * Math.Pow(2.0, Prec[i] + num2 switch
						{
							3 => 2, 
							0 => 0, 
							_ => 1, 
						} - num8);
					}
					int num10 = Math.Min(j2kTileComp.Cc.Xcb, (j == 0) ? j2kRes.PPx : (j2kRes.PPx - 1));
					int num11 = Math.Min(j2kTileComp.Cc.Ycb, (j == 0) ? j2kRes.PPy : (j2kRes.PPy - 1));
					j2kBand.Prec = new J2kPrecBand[j2kRes.Pw * j2kRes.Ph];
					for (int l = 0; l < j2kRes.Ph; l++)
					{
						for (int m = 0; m < j2kRes.Pw; m++)
						{
							long num12 = (long)(j2kRes.X0 >> j2kRes.PPx) + (long)m << j2kRes.PPx;
							long num13 = (long)(j2kRes.Y0 >> j2kRes.PPy) + (long)l << j2kRes.PPy;
							long val = ((j == 0) ? num12 : (num12 / 2));
							long val2 = ((j == 0) ? (num12 + (1L << j2kRes.PPx)) : ((num12 + (1L << j2kRes.PPx)) / 2));
							long val3 = ((j == 0) ? num13 : (num13 / 2));
							long val4 = ((j == 0) ? (num13 + (1L << j2kRes.PPy)) : ((num13 + (1L << j2kRes.PPy)) / 2));
							int num14 = (int)Math.Max(j2kBand.X0, val);
							int num15 = (int)Math.Min(j2kBand.X1, val2);
							int num16 = (int)Math.Max(j2kBand.Y0, val3);
							int num17 = (int)Math.Min(j2kBand.Y1, val4);
							J2kPrecBand j2kPrecBand = new J2kPrecBand();
							if (num15 > num14 && num17 > num16)
							{
								int num18 = num14 >> num10;
								int num19 = Ceil2(num15, num10);
								int num20 = num16 >> num11;
								int num21 = Ceil2(num17, num11);
								j2kPrecBand.Cw = num19 - num18;
								j2kPrecBand.Ch = num21 - num20;
								j2kPrecBand.Blocks = new J2kCblk[j2kPrecBand.Cw * j2kPrecBand.Ch];
								for (int num22 = 0; num22 < j2kPrecBand.Ch; num22++)
								{
									for (int num23 = 0; num23 < j2kPrecBand.Cw; num23++)
									{
										j2kPrecBand.Blocks[num22 * j2kPrecBand.Cw + num23] = new J2kCblk
										{
											X0 = Math.Max(num14, num18 + num23 << num10),
											X1 = Math.Min(num15, num18 + num23 + 1 << num10),
											Y0 = Math.Max(num16, num20 + num22 << num11),
											Y1 = Math.Min(num17, num20 + num22 + 1 << num11)
										};
									}
								}
								j2kPrecBand.Incl = new J2kTagTree(j2kPrecBand.Cw, j2kPrecBand.Ch);
								j2kPrecBand.Zbp = new J2kTagTree(j2kPrecBand.Cw, j2kPrecBand.Ch);
							}
							j2kBand.Prec[l * j2kRes.Pw + m] = j2kPrecBand;
						}
					}
					j2kRes.Bands[k] = j2kBand;
				}
				j2kTileComp.Res[j] = j2kRes;
			}
			t.C[i] = j2kTileComp;
		}
	}

	private IEnumerable<(int l, int r, int c, int p)> Sequence(Tile t)
	{
		J2kPoc[] poc = t.P.Poc;
		List<J2kPoc> list = ((poc != null && poc.Length > 0) ? poc.ToList() : new List<J2kPoc>());
		int maxRes = t.C.Max((J2kTileComp c) => c.Cc.Levels + 1);
		if (list.Count == 0)
		{
			list.Add(new J2kPoc
			{
				Rs = 0,
				Cs = 0,
				Lye = t.P.Layers,
				Re = maxRes,
				Ce = Csiz,
				Prog = t.P.Prog
			});
		}
		HashSet<(int, int, int, int)> seen = new HashSet<(int, int, int, int)>();
		foreach (J2kPoc item in list)
		{
			int re = Math.Min(item.Re, maxRes);
			int ce = Math.Min(item.Ce, Csiz);
			int le = Math.Min(item.Lye, t.P.Layers);
			foreach (var item2 in Volume(t, item.Prog, item.Rs, re, item.Cs, ce, le))
			{
				if (seen.Add(item2))
				{
					yield return item2;
				}
			}
		}
	}

	private IEnumerable<(int l, int r, int c, int p)> Volume(Tile t, int prog, int rs, int re, int cs, int ce, int le)
	{
		Tile t2 = t;
		switch (prog)
		{
		case 0:
		{
			for (int l = 0; l < le; l++)
			{
				for (int r5 = rs; r5 < re; r5++)
				{
					for (int c2 = cs; c2 < ce; c2++)
					{
						if (r5 < t2.C[c2].Res.Length)
						{
							J2kRes rr = t2.C[c2].Res[r5];
							for (int p = 0; p < rr.Pw * rr.Ph; p++)
							{
								yield return (l: l, r: r5, c: c2, p: p);
							}
						}
					}
				}
			}
			yield break;
		}
		case 1:
		{
			for (int l = rs; l < re; l++)
			{
				for (int r5 = 0; r5 < le; r5++)
				{
					for (int c2 = cs; c2 < ce; c2++)
					{
						if (l < t2.C[c2].Res.Length)
						{
							J2kRes rr = t2.C[c2].Res[l];
							for (int p = 0; p < rr.Pw * rr.Ph; p++)
							{
								yield return (l: r5, r: l, c: c2, p: p);
							}
						}
					}
				}
			}
			yield break;
		}
		}
		long dx = long.MaxValue;
		long dy = long.MaxValue;
		for (int n = 0; n < Csiz; n++)
		{
			for (int num = 0; num < t2.C[n].Res.Length; num++)
			{
				int num2 = t2.C[n].Cc.Levels - num;
				dx = Math.Min(dx, (long)XR[n] << t2.C[n].Res[num].PPx + num2);
				dy = Math.Min(dy, (long)YR[n] << t2.C[n].Res[num].PPy + num2);
			}
		}
		switch (prog)
		{
		case 2:
		{
			for (int l = rs; l < re; l++)
			{
				for (long y2 = t2.Y0; y2 < t2.Y1; y2 += dy - y2 % dy)
				{
					for (long x2 = t2.X0; x2 < t2.X1; x2 += dx - x2 % dx)
					{
						for (int r5 = cs; r5 < ce; r5++)
						{
							foreach (var item in At(l, r5, y2, x2))
							{
								yield return item;
							}
						}
					}
				}
			}
			yield break;
		}
		case 3:
		{
			for (long y2 = t2.Y0; y2 < t2.Y1; y2 += dy - y2 % dy)
			{
				for (long x2 = t2.X0; x2 < t2.X1; x2 += dx - x2 % dx)
				{
					for (int l = cs; l < ce; l++)
					{
						for (int r5 = rs; r5 < re; r5++)
						{
							foreach (var item2 in At(r5, l, y2, x2))
							{
								yield return item2;
							}
						}
					}
				}
			}
			yield break;
		}
		}
		for (int l = cs; l < ce; l++)
		{
			for (long y2 = t2.Y0; y2 < t2.Y1; y2 += dy - y2 % dy)
			{
				for (long x2 = t2.X0; x2 < t2.X1; x2 += dx - x2 % dx)
				{
					for (int r5 = rs; r5 < re; r5++)
					{
						foreach (var item3 in At(r5, l, y2, x2))
						{
							yield return item3;
						}
					}
				}
			}
		}
		IEnumerable<(int l, int r, int c, int p)> At(int r, int c, long y, long x)
		{
			J2kTileComp j2kTileComp = t2.C[c];
			if (r < j2kTileComp.Res.Length)
			{
				J2kRes rr3 = j2kTileComp.Res[r];
				int num3 = j2kTileComp.Cc.Levels - r;
				if (rr3.Pw != 0 && rr3.Ph != 0)
				{
					long num4 = rr3.PPx + num3;
					long num5 = rr3.PPy + num3;
					bool num6 = y % ((long)YR[c] << (int)num5) == 0L || (y == t2.Y0 && ((long)rr3.Y0 << num3) % (1L << (int)num5) != 0);
					bool flag = x % ((long)XR[c] << (int)num4) == 0L || (x == t2.X0 && ((long)rr3.X0 << num3) % (1L << (int)num4) != 0);
					if (num6 && flag)
					{
						int pi = (int)(((x + ((long)XR[c] << num3) - 1) / ((long)XR[c] << num3) >> rr3.PPx) - (rr3.X0 >> rr3.PPx));
						int pj = (int)(((y + ((long)YR[c] << num3) - 1) / ((long)YR[c] << num3) >> rr3.PPy) - (rr3.Y0 >> rr3.PPy));
						if (pi >= 0 && pj >= 0 && pi < rr3.Pw && pj < rr3.Ph)
						{
							for (int l2 = 0; l2 < le; l2++)
							{
								yield return (l: l2, r: r, c: c, p: pi + pj * rr3.Pw);
							}
						}
					}
				}
			}
		}
	}

	private void ReadPackets(Tile t)
	{
		byte[] body = t.Body;
		int num = 0;
		int num2 = 0;
		byte[] packed = t.Packed;
		foreach (var (num3, num4, num5, num6) in Sequence(t))
		{
			if (num >= body.Length && packed == null)
			{
				Truncated = true;
				break;
			}
			try
			{
				J2kTileComp j2kTileComp = t.C[num5];
				J2kRes j2kRes = j2kTileComp.Res[num4];
				if (t.P.Sop && num + 6 <= body.Length && body[num] == byte.MaxValue && body[num + 1] == 145)
				{
					num += 6;
				}
				byte[] array = packed ?? body;
				J2kBitReader j2kBitReader = new J2kBitReader(array, (packed != null) ? num2 : num);
				List<(J2kCblk, int, List<(J2kSeg, int, int)>)> list = new List<(J2kCblk, int, List<(J2kSeg, int, int)>)>();
				if (j2kBitReader.Bit() != 0)
				{
					J2kBand[] bands = j2kRes.Bands;
					foreach (J2kBand j2kBand in bands)
					{
						J2kPrecBand j2kPrecBand = j2kBand.Prec[num6];
						if (j2kPrecBand.Blocks.Length == 0)
						{
							continue;
						}
						for (int j = 0; j < j2kPrecBand.Ch; j++)
						{
							for (int k = 0; k < j2kPrecBand.Cw; k++)
							{
								J2kCblk cb = j2kPrecBand.Blocks[j * j2kPrecBand.Cw + k];
								if ((cb.Included ? j2kBitReader.Bit() : (j2kPrecBand.Incl.Decode(j2kBitReader, k, j, num3 + 1) ? 1 : 0)) == 0)
								{
									continue;
								}
								if (!cb.Included)
								{
									int l;
									for (l = 1; !j2kPrecBand.Zbp.Decode(j2kBitReader, k, j, l); l++)
									{
									}
									cb.NumBps = j2kBand.Mb + 1 - l;
									cb.Included = true;
									cb.Lblock = 3;
								}
								int num7 = ((j2kBitReader.Bit() == 0) ? 1 : ((j2kBitReader.Bit() == 0) ? 2 : 0));
								if (num7 == 0)
								{
									int num8 = j2kBitReader.Bits(2);
									if (num8 != 3)
									{
										num7 = 3 + num8;
									}
									else
									{
										num8 = j2kBitReader.Bits(5);
										num7 = ((num8 != 31) ? (6 + num8) : (37 + j2kBitReader.Bits(7)));
									}
								}
								while (j2kBitReader.Bit() != 0)
								{
									cb.Lblock++;
								}
								List<(J2kSeg, int, int)> list2 = new List<(J2kSeg, int, int)>();
								int style = j2kTileComp.Cc.Style;
								J2kSeg j2kSeg;
								if (cb.Segs.Count != 0)
								{
									List<J2kSeg> segs = cb.Segs;
									j2kSeg = segs[segs.Count - 1];
								}
								else
								{
									j2kSeg = NewSeg();
								}
								J2kSeg j2kSeg2 = j2kSeg;
								if (j2kSeg2.Passes == j2kSeg2.MaxPasses && cb.Segs.Count > 0 && j2kSeg2.Passes > 0)
								{
									j2kSeg2 = NewSeg();
								}
								int num9 = num7;
								while (num9 > 0)
								{
									int num10 = Math.Min(j2kSeg2.MaxPasses - j2kSeg2.Passes - PendingPasses(list2, j2kSeg2), num9);
									int num11 = 31 - Compat.LeadingZeroCount((uint)num10);
									int item = j2kBitReader.Bits(cb.Lblock + num11);
									list2.Add((j2kSeg2, item, num10));
									num9 -= num10;
									if (num9 > 0)
									{
										j2kSeg2 = NewSeg();
									}
								}
								list.Add((cb, num7, list2));
								J2kSeg NewSeg()
								{
									J2kSeg j2kSeg3 = new J2kSeg();
									bool flag = cb.Segs.Count == 0;
									int maxPasses;
									if ((style & 4) == 0)
									{
										if ((style & 1) == 0)
										{
											maxPasses = 109;
										}
										else if (!flag)
										{
											List<J2kSeg> segs2 = cb.Segs;
											if (segs2[segs2.Count - 1].MaxPasses != 1)
											{
												List<J2kSeg> segs3 = cb.Segs;
												if (segs3[segs3.Count - 1].MaxPasses != 10)
												{
													maxPasses = 1;
													goto IL_0082;
												}
											}
											maxPasses = 2;
										}
										else
										{
											maxPasses = 10;
										}
									}
									else
									{
										maxPasses = 1;
									}
									goto IL_0082;
									IL_0082:
									j2kSeg3.MaxPasses = maxPasses;
									cb.Segs.Add(j2kSeg3);
									return j2kSeg3;
								}
							}
						}
					}
				}
				j2kBitReader.Align();
				int num12 = j2kBitReader.Pos;
				if (t.P.Eph && num12 + 2 <= array.Length && array[num12] == byte.MaxValue && array[num12 + 1] == 146)
				{
					num12 += 2;
				}
				if (packed != null)
				{
					num2 = num12;
				}
				else
				{
					num = num12;
				}
				foreach (var item5 in list)
				{
					foreach (var item6 in item5.Item3)
					{
						J2kSeg item2 = item6.Item1;
						int item3 = item6.Item2;
						int item4 = item6.Item3;
						int num13 = item3;
						if (num + num13 > body.Length)
						{
							num13 = Math.Max(0, body.Length - num);
							Truncated = true;
						}
						item2.Pieces.Add((num, num13));
						item2.Passes += item4;
						num += num13;
					}
				}
			}
			catch (InvalidDataException)
			{
				Truncated = true;
				break;
			}
		}
	}

	private static int PendingPasses(List<(J2kSeg seg, int len, int passes)> parts, J2kSeg seg)
	{
		int num = 0;
		foreach (var part in parts)
		{
			if (part.seg == seg)
			{
				num += part.passes;
			}
		}
		return num;
	}

	private static Rect Clip(int x0, int y0, int x1, int y1, int bx0, int by0, int bx1, int by1)
	{
		return new Rect
		{
			X0 = Math.Max(x0, bx0),
			Y0 = Math.Max(y0, by0),
			X1 = Math.Min(x1, bx1),
			Y1 = Math.Min(y1, by1)
		};
	}

	private (float[]? f, int[]? i, Rect rect) ReconstructTileComp(Tile t, int c, Rect region)
	{
		J2kTileComp j2kTileComp = t.C[c];
		int levels = j2kTileComp.Cc.Levels;
		bool flag = j2kTileComp.Cc.Transform == 1;
		Rect[] array = new Rect[levels + 1];
		Rect[] array2 = new Rect[levels + 1];
		array[levels] = Clip(region.X0, region.Y0, region.X1, region.Y1, j2kTileComp.Res[levels].X0, j2kTileComp.Res[levels].Y0, j2kTileComp.Res[levels].X1, j2kTileComp.Res[levels].Y1);
		for (int num = levels; num >= 1; num--)
		{
			J2kRes j2kRes = j2kTileComp.Res[num];
			Rect rect = array[num];
			array2[num] = (rect.Empty ? rect : Clip(rect.X0 - 5, rect.Y0 - 5, rect.X1 + 5, rect.Y1 + 5, j2kRes.X0, j2kRes.Y0, j2kRes.X1, j2kRes.Y1));
			J2kRes j2kRes2 = j2kTileComp.Res[num - 1];
			Rect rect2 = array2[num];
			array[num - 1] = (rect2.Empty ? new Rect() : Clip(rect2.X0 + 1 >> 1, rect2.Y0 + 1 >> 1, rect2.X1 + 1 >> 1, rect2.Y1 + 1 >> 1, j2kRes2.X0, j2kRes2.Y0, j2kRes2.X1, j2kRes2.Y1));
		}
		(float[], int[]) tuple = DecodeBand(t, c, 0, 0, array[0]);
		(float[], int[], Rect) result = (tuple.Item1, tuple.Item2, array[0]);
		for (int i = 1; i <= levels; i++)
		{
			Rect e = array2[i];
			J2kRes rs = j2kTileComp.Res[i];
			if (e.Empty)
			{
				result = (flag ? null : new float[0], flag ? new int[0] : null, new Rect());
				continue;
			}
			int w = e.W;
			int h = e.H;
			(float[], int[]) tuple2 = DecodeBand(t, c, i, 1, BandRect(1));
			(float[], int[]) tuple3 = DecodeBand(t, c, i, 2, BandRect(2));
			(float[], int[]) tuple4 = DecodeBand(t, c, i, 3, BandRect(3));
			Rect[] array3 = new Rect[4]
			{
				result.Item3,
				BandRect(1),
				BandRect(2),
				BandRect(3)
			};
			if (flag)
			{
				int[] array4 = new int[w * h];
				Interleave(array4, e, result.Item2, result.Item3, 0, 0);
				Interleave(array4, e, tuple2.Item2, array3[1], 1, 0);
				Interleave(array4, e, tuple3.Item2, array3[2], 0, 1);
				Interleave(array4, e, tuple4.Item2, array3[3], 1, 1);
				Synth53(array4, w, h, e.X0, e.Y0);
				Rect rect3 = array[i];
				int[] array5 = new int[rect3.W * rect3.H];
				for (int j = 0; j < rect3.H; j++)
				{
					Array.Copy(array4, (rect3.Y0 - e.Y0 + j) * w + (rect3.X0 - e.X0), array5, j * rect3.W, rect3.W);
				}
				result = (null, array5, rect3);
			}
			else
			{
				float[] array6 = new float[w * h];
				Interleave(array6, e, result.Item1, result.Item3, 0, 0);
				Interleave(array6, e, tuple2.Item1, array3[1], 1, 0);
				Interleave(array6, e, tuple3.Item1, array3[2], 0, 1);
				Interleave(array6, e, tuple4.Item1, array3[3], 1, 1);
				Synth97(array6, w, h, e.X0, e.Y0);
				Rect rect4 = array[i];
				float[] array7 = new float[rect4.W * rect4.H];
				for (int k = 0; k < rect4.H; k++)
				{
					Array.Copy(array6, (rect4.Y0 - e.Y0 + k) * w + (rect4.X0 - e.X0), array7, k * rect4.W, rect4.W);
				}
				result = (array7, null, rect4);
			}
			Rect BandRect(int orient)
			{
				bool num2 = orient == 1 || orient == 3;
				bool flag2 = orient == 2 || orient == 3;
				J2kBand j2kBand = rs.Bands[orient - 1];
				int x = (num2 ? (e.X0 >> 1) : (e.X0 + 1 >> 1));
				int x2 = (num2 ? (e.X1 >> 1) : (e.X1 + 1 >> 1));
				int y = (flag2 ? (e.Y0 >> 1) : (e.Y0 + 1 >> 1));
				int y2 = (flag2 ? (e.Y1 >> 1) : (e.Y1 + 1 >> 1));
				return Clip(x, y, x2, y2, j2kBand.X0, j2kBand.Y0, j2kBand.X1, j2kBand.Y1);
			}
		}
		return result;
	}

	private static void Interleave<T>(T[] dst, Rect e, T[] src, Rect sr, int px, int py)
	{
		int w = e.W;
		for (int i = sr.Y0; i < sr.Y1; i++)
		{
			int num = 2 * i + py;
			if (num < e.Y0 || num >= e.Y1)
			{
				continue;
			}
			for (int j = sr.X0; j < sr.X1; j++)
			{
				int num2 = 2 * j + px;
				if (num2 >= e.X0 && num2 < e.X1)
				{
					dst[(num - e.Y0) * w + (num2 - e.X0)] = src[(i - sr.Y0) * sr.W + (j - sr.X0)];
				}
			}
		}
	}

	private (float[]? f, int[]? i) DecodeBand(Tile t, int c, int r, int bandIdx, Rect region)
	{
		J2kTileComp j2kTileComp = t.C[c];
		J2kBand j2kBand = j2kTileComp.Res[r].Bands[(r != 0) ? (bandIdx - 1) : 0];
		bool flag = j2kTileComp.Cc.Transform == 1;
		float[] array = (flag ? null : new float[region.W * region.H]);
		int[] array2 = (flag ? new int[region.W * region.H] : null);
		if (region.Empty)
		{
			return (f: array, i: array2);
		}
		J2kPrecBand[] prec = j2kBand.Prec;
		for (int i = 0; i < prec.Length; i++)
		{
			J2kCblk[] blocks = prec[i].Blocks;
			foreach (J2kCblk j2kCblk in blocks)
			{
				if (j2kCblk.X1 <= region.X0 || j2kCblk.X0 >= region.X1 || j2kCblk.Y1 <= region.Y0 || j2kCblk.Y0 >= region.Y1 || !j2kCblk.Included || j2kCblk.TotalPassesDecoded() == 0)
				{
					continue;
				}
				int num = j2kCblk.X1 - j2kCblk.X0;
				int h = j2kCblk.Y1 - j2kCblk.Y0;
				List<(byte[], int, int, int)> list = new List<(byte[], int, int, int)>();
				foreach (J2kSeg seg in j2kCblk.Segs)
				{
					if (seg.Passes == 0)
					{
						continue;
					}
					int num2 = seg.Pieces.Sum(((int off, int len) p) => p.len);
					byte[] array3 = new byte[num2];
					int num3 = 0;
					foreach (var (srcOffset, num4) in seg.Pieces)
					{
						Buffer.BlockCopy(t.Body, srcOffset, array3, num3, num4);
						num3 += num4;
					}
					list.Add((array3, 0, num2, seg.Passes));
				}
				int[] array4 = _t1.Decode(num, h, j2kBand.Orient, j2kCblk.NumBps, j2kTileComp.Roi, j2kTileComp.Cc.Style, list);
				CodeBlocksDecoded++;
				int roi = j2kTileComp.Roi;
				for (int k = Math.Max(j2kCblk.Y0, region.Y0); k < Math.Min(j2kCblk.Y1, region.Y1); k++)
				{
					for (int l = Math.Max(j2kCblk.X0, region.X0); l < Math.Min(j2kCblk.X1, region.X1); l++)
					{
						int num5 = array4[(k - j2kCblk.Y0) * num + (l - j2kCblk.X0)];
						if (roi > 0)
						{
							int num6 = Math.Abs(num5);
							if (num6 >= 1 << roi)
							{
								num6 >>= roi;
								num5 = ((num5 < 0) ? (-num6) : num6);
							}
						}
						int num7 = (k - region.Y0) * region.W + (l - region.X0);
						if (flag)
						{
							array2[num7] = num5 / 2;
						}
						else
						{
							array[num7] = (float)((double)num5 * j2kBand.Step * 0.5);
						}
					}
				}
			}
		}
		return (f: array, i: array2);
	}

	private static int Mirror(int i, int a, int b)
	{
		int num = b - a;
		if (num == 1)
		{
			return a;
		}
		int num2 = 2 * (num - 1);
		int num3 = (i - a) % num2;
		if (num3 < 0)
		{
			num3 += num2;
		}
		if (num3 >= num)
		{
			num3 = num2 - num3;
		}
		return a + num3;
	}

	private static void Synth53(int[] a, int w, int h, int x0, int y0)
	{
		int[] buf = new int[Math.Max(w, h) + 8];
		for (int i = 0; i < h; i++)
		{
			Lift53(a, i * w, 1, w, x0, buf);
		}
		for (int j = 0; j < w; j++)
		{
			Lift53(a, j, w, h, y0, buf);
		}
	}

	private static void Lift53(int[] a, int off, int stride, int n, int abs0, int[] buf)
	{
		if (n == 1)
		{
			if (((uint)abs0 & (true ? 1u : 0u)) != 0)
			{
				a[off] /= 2;
			}
			return;
		}
		int num = abs0 + n;
		for (int i = abs0 - 4; i < num + 4; i++)
		{
			buf[i - abs0 + 4] = a[off + (Mirror(i, abs0, num) - abs0) * stride];
		}
		for (int j = abs0 - 3; j < num + 3; j++)
		{
			if ((j & 1) == 0)
			{
				buf[j - abs0 + 4] -= buf[j - abs0 + 3] + buf[j - abs0 + 5] + 2 >> 2;
			}
		}
		for (int k = abs0 - 2; k < num + 2; k++)
		{
			if (((uint)k & (true ? 1u : 0u)) != 0)
			{
				buf[k - abs0 + 4] += buf[k - abs0 + 3] + buf[k - abs0 + 5] >> 1;
			}
		}
		for (int l = abs0; l < num; l++)
		{
			a[off + (l - abs0) * stride] = buf[l - abs0 + 4];
		}
	}

	private static void Synth97(float[] a, int w, int h, int x0, int y0)
	{
		float[] buf = new float[Math.Max(w, h) + 8];
		for (int i = 0; i < h; i++)
		{
			Lift97(a, i * w, 1, w, x0, buf);
		}
		for (int j = 0; j < w; j++)
		{
			Lift97(a, j, w, h, y0, buf);
		}
	}

	private static void Lift97(float[] a, int off, int stride, int n, int abs0, float[] buf)
	{
		if (n == 1)
		{
			if (((uint)abs0 & (true ? 1u : 0u)) != 0)
			{
				a[off] /= 2f;
			}
			return;
		}
		int num = abs0 + n;
		for (int i = abs0 - 4; i < num + 4; i++)
		{
			float num2 = a[off + (Mirror(i, abs0, num) - abs0) * stride];
			buf[i - abs0 + 4] = (((i & 1) == 0) ? (num2 * 1.2301741f) : (num2 * 0.8128931f));
		}
		for (int j = abs0 - 3; j < num + 3; j++)
		{
			if ((j & 1) == 0)
			{
				buf[j - abs0 + 4] -= 0.44350687f * (buf[j - abs0 + 3] + buf[j - abs0 + 5]);
			}
		}
		for (int k = abs0 - 2; k < num + 2; k++)
		{
			if (((uint)k & (true ? 1u : 0u)) != 0)
			{
				buf[k - abs0 + 4] -= 0.8829111f * (buf[k - abs0 + 3] + buf[k - abs0 + 5]);
			}
		}
		for (int l = abs0 - 1; l < num + 1; l++)
		{
			if ((l & 1) == 0)
			{
				buf[l - abs0 + 4] -= -0.052980117f * (buf[l - abs0 + 3] + buf[l - abs0 + 5]);
			}
		}
		for (int m = abs0; m < num; m++)
		{
			if (((uint)m & (true ? 1u : 0u)) != 0)
			{
				buf[m - abs0 + 4] -= -1.5861343f * (buf[m - abs0 + 3] + buf[m - abs0 + 5]);
			}
			a[off + (m - abs0) * stride] = buf[m - abs0 + 4];
		}
	}

	public int[][] Decode(int x0, int y0, int w, int h)
	{
		int[][] array = new int[Csiz][];
		for (int i = 0; i < Csiz; i++)
		{
			array[i] = new int[(long)w * (long)h];
		}
		TilesDecoded = 0;
		CodeBlocksDecoded = 0;
		CodeBlocksTotal = 0;
		int num = x0 + XOsiz;
		int num2 = y0 + YOsiz;
		int num3 = num + w;
		int num4 = num2 + h;
		int num5 = (num - XTOsiz) / XTsiz;
		int num6 = (num3 - 1 - XTOsiz) / XTsiz;
		int num7 = (num2 - YTOsiz) / YTsiz;
		int num8 = (num4 - 1 - YTOsiz) / YTsiz;
		for (int j = num7; j <= num8; j++)
		{
			for (int k = num5; k <= num6; k++)
			{
				int num9 = j * _tilesX + k;
				if (!_tileParts.ContainsKey(num9))
				{
					continue;
				}
				Tile tile = LoadTile(num9);
				ReadPackets(tile);
				TilesDecoded++;
				J2kTileComp[] c = tile.C;
				for (int l = 0; l < c.Length; l++)
				{
					J2kRes[] res = c[l].Res;
					for (int m = 0; m < res.Length; m++)
					{
						J2kBand[] bands = res[m].Bands;
						for (int n = 0; n < bands.Length; n++)
						{
							J2kPrecBand[] prec = bands[n].Prec;
							foreach (J2kPrecBand j2kPrecBand in prec)
							{
								CodeBlocksTotal += j2kPrecBand.Blocks.Length;
							}
						}
					}
				}
				int num11 = Math.Max(num, tile.X0);
				int num12 = Math.Min(num3, tile.X1);
				int num13 = Math.Max(num2, tile.Y0);
				int num14 = Math.Min(num4, tile.Y1);
				if (num12 <= num11 || num14 <= num13)
				{
					continue;
				}
				(float[], int[], Rect)[] array2 = new(float[], int[], Rect)[Csiz];
				for (int num15 = 0; num15 < Csiz; num15++)
				{
					J2kTileComp j2kTileComp = tile.C[num15];
					Rect rect = new Rect
					{
						X0 = FloorDiv(num11, XR[num15]),
						X1 = FloorDiv(num12 - 1, XR[num15]) + 1,
						Y0 = FloorDiv(num13, YR[num15]),
						Y1 = FloorDiv(num14 - 1, YR[num15]) + 1
					};
					rect = Clip(rect.X0, rect.Y0, rect.X1, rect.Y1, j2kTileComp.X0, j2kTileComp.Y0, j2kTileComp.X1, j2kTileComp.Y1);
					array2[num15] = ReconstructTileComp(tile, num15, rect);
				}
				if (tile.P.Mct != 0 && Csiz >= 3)
				{
					ApplyMct(tile, array2);
				}
				for (int num16 = 0; num16 < Csiz; num16++)
				{
					(float[], int[], Rect) tuple = array2[num16];
					float[] item = tuple.Item1;
					int[] item2 = tuple.Item2;
					Rect item3 = tuple.Item3;
					int num17 = 1 << Prec[num16] - 1;
					int num18 = (1 << Prec[num16]) - 1;
					if (item3.Empty)
					{
						continue;
					}
					for (int num19 = num13; num19 < num14; num19++)
					{
						int num20 = Compat.Clamp(FloorDiv(num19, YR[num16]), item3.Y0, item3.Y1 - 1);
						for (int num21 = num11; num21 < num12; num21++)
						{
							int num22 = Compat.Clamp(FloorDiv(num21, XR[num16]), item3.X0, item3.X1 - 1);
							int num23 = (num20 - item3.Y0) * item3.W + (num22 - item3.X0);
							int num24 = ((item2 != null) ? item2[num23] : ((int)Math.Round(item[num23], MidpointRounding.AwayFromZero)));
							num24 += num17;
							array[num16][(long)(num19 - num2) * (long)w + (num21 - num)] = ((num24 >= 0) ? ((num24 > num18) ? num18 : num24) : 0);
						}
					}
				}
			}
		}
		return array;
	}

	private void ApplyMct(Tile tile, (float[]? f, int[]? i, Rect rect)[] r)
	{
		if (r[0].rect.W != r[1].rect.W || r[0].rect.W != r[2].rect.W || r[0].rect.H != r[1].rect.H || r[0].rect.H != r[2].rect.H)
		{
			return;
		}
		int num = r[0].rect.W * r[0].rect.H;
		if (r[0].i != null && r[1].i != null && r[2].i != null)
		{
			int[] item = r[0].i;
			int[] item2 = r[1].i;
			int[] item3 = r[2].i;
			for (int i = 0; i < num; i++)
			{
				int num2 = item[i] - (item3[i] + item2[i] >> 2);
				int num3 = item3[i] + num2;
				int num4 = item2[i] + num2;
				item[i] = num3;
				item2[i] = num2;
				item3[i] = num4;
			}
		}
		else if (r[0].f != null && r[1].f != null && r[2].f != null)
		{
			float[] item4 = r[0].f;
			float[] item5 = r[1].f;
			float[] item6 = r[2].f;
			for (int j = 0; j < num; j++)
			{
				float num5 = item4[j];
				float num6 = item5[j];
				float num7 = item6[j];
				item4[j] = num5 + 1.402f * num7;
				item5[j] = num5 - 0.34413f * num6 - 0.71414f * num7;
				item6[j] = num5 + 1.772f * num6;
			}
		}
	}
}
