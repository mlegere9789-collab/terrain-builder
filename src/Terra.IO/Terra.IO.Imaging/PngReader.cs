using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Terra.IO.Imaging;

public sealed class PngReader : IRasterSource, IDisposable
{
	private sealed class IdatStream : Stream
	{
		private readonly Stream _s;

		private int _left;

		private bool _done;

		public override bool CanRead => true;

		public override bool CanSeek => false;

		public override bool CanWrite => false;

		public override long Length
		{
			get
			{
				throw new NotSupportedException();
			}
		}

		public override long Position
		{
			get
			{
				throw new NotSupportedException();
			}
			set
			{
				throw new NotSupportedException();
			}
		}

		public IdatStream(Stream s, long start)
		{
			_s = s;
			_s.Position = start;
		}

		public override int Read(byte[] buffer, int offset, int count)
		{
			while (_left == 0)
			{
				if (_done)
				{
					return 0;
				}
				byte[] array = new byte[8];
				if (_s.Read(array, 0, 8) < 8)
				{
					_done = true;
					return 0;
				}
				int num = (array[0] << 24) | (array[1] << 16) | (array[2] << 8) | array[3];
				if (array[4] != 73 || array[5] != 68 || array[6] != 65 || array[7] != 84)
				{
					_done = true;
					return 0;
				}
				_left = num;
				if (num == 0)
				{
					_s.Seek(4L, SeekOrigin.Current);
				}
			}
			int num2 = _s.Read(buffer, offset, Math.Min(count, _left));
			if (num2 <= 0)
			{
				_done = true;
				return 0;
			}
			_left -= num2;
			if (_left == 0)
			{
				_s.Seek(4L, SeekOrigin.Current);
			}
			return num2;
		}

		public override void Flush()
		{
		}

		public override long Seek(long o, SeekOrigin so)
		{
			throw new NotSupportedException();
		}

		public override void SetLength(long v)
		{
			throw new NotSupportedException();
		}

		public override void Write(byte[] b, int o, int c)
		{
			throw new NotSupportedException();
		}
	}

	private readonly Stream _fs;

	private readonly string _path;

	private int _w;

	private int _h;

	private int _depth;

	private int _ctype;

	private int _interlace;

	private int _channels;

	private byte[]? _plte;

	private byte[]? _trnsPal;

	private int[]? _key;

	private long _idatStart;

	private static readonly int[] Ax = new int[7] { 0, 4, 0, 2, 0, 1, 0 };

	private static readonly int[] Ay = new int[7] { 0, 0, 4, 0, 2, 0, 1 };

	private static readonly int[] Sx = new int[7] { 8, 8, 4, 4, 2, 2, 1 };

	private static readonly int[] Sy = new int[7] { 8, 8, 8, 4, 4, 2, 2 };

	public int Orientation => 1;

	public int Width => _w;

	public int Height => _h;

	public string Format => "PNG";

	public bool HasAlpha
	{
		get
		{
			int ctype = _ctype;
			bool flag = ((ctype == 4 || ctype == 6) ? true : false);
			if (!flag && _trnsPal == null)
			{
				return _key != null;
			}
			return true;
		}
	}

	public GeoTags? Tags => null;

	public PngReader(Stream fs, string path)
	{
		_fs = fs;
		_path = path;
		byte[] array = new byte[8];
		fs.ReadExactly(array);
		bool flag = false;
		long position;
		while (true)
		{
			position = fs.Position;
			byte[] array2 = new byte[8];
			if (fs.Read(array2, 0, 8) < 8)
			{
				throw Raster.Bad(path, "PNG ends before the image data");
			}
			int num = (array2[0] << 24) | (array2[1] << 16) | (array2[2] << 8) | array2[3];
			string @string = Encoding.ASCII.GetString(array2, 4, 4);
			if (num < 0 || num > fs.Length - fs.Position)
			{
				throw Raster.Bad(path, "bad PNG chunk length");
			}
			if (@string == "IDAT")
			{
				break;
			}
			byte[] array3 = new byte[num];
			fs.ReadExactly(array3);
			fs.Seek(4L, SeekOrigin.Current);
			switch (@string)
			{
			case "IHDR":
			{
				if (array3.Length < 13)
				{
					throw Raster.Bad(path, "bad PNG header (IHDR shorter than 13 bytes)");
				}
				_w = (array3[0] << 24) | (array3[1] << 16) | (array3[2] << 8) | array3[3];
				_h = (array3[4] << 24) | (array3[5] << 16) | (array3[6] << 8) | array3[7];
				_depth = array3[8];
				_ctype = array3[9];
				_interlace = array3[12];
				flag = true;
				if (_w <= 0 || _h <= 0 || array3[10] != 0 || array3[11] != 0 || _interlace > 1)
				{
					throw Raster.Bad(path, "bad PNG header");
				}
				_channels = _ctype switch
				{
					0 => 1, 
					2 => 3, 
					3 => 1, 
					4 => 2, 
					6 => 4, 
					_ => throw Raster.Bad(path, "bad PNG colour type"), 
				};
				bool flag3;
				switch (_ctype)
				{
				case 0:
				{
					bool flag2;
					switch (_depth)
					{
					case 1:
					case 2:
					case 4:
					case 8:
					case 16:
						flag2 = true;
						break;
					default:
						flag2 = false;
						break;
					}
					flag3 = flag2;
					break;
				}
				case 3:
				{
					int depth = _depth;
					bool flag2 = (((uint)(depth - 1) <= 1u || depth == 4 || depth == 8) ? true : false);
					flag3 = flag2;
					break;
				}
				default:
				{
					int depth = _depth;
					bool flag2 = ((depth == 8 || depth == 16) ? true : false);
					flag3 = flag2;
					break;
				}
				}
				if (!flag3)
				{
					throw Raster.Bad(path, "bad PNG bit depth");
				}
				break;
			}
			case "PLTE":
				_plte = array3;
				break;
			case "tRNS":
				if (_ctype == 3)
				{
					_trnsPal = array3;
				}
				else if (_ctype == 0 && array3.Length >= 2)
				{
					_key = new int[1] { (array3[0] << 8) | array3[1] };
				}
				else if (_ctype == 2 && array3.Length >= 6)
				{
					_key = new int[3]
					{
						(array3[0] << 8) | array3[1],
						(array3[2] << 8) | array3[3],
						(array3[4] << 8) | array3[5]
					};
				}
				break;
			case "IEND":
				throw Raster.Bad(path, "PNG has no image data");
			}
		}
		_idatStart = position;
		if (!flag)
		{
			throw Raster.Bad(path, "PNG has no header");
		}
		if (_ctype == 3 && _plte == null)
		{
			throw Raster.Bad(path, "palette PNG without palette");
		}
		if ((((long)_w * (long)_channels * _depth + 7) / 8 + 1) * _h > 1100 * fs.Length + 4096)
		{
			throw Raster.Bad(path, "PNG size is impossible for the length of the file");
		}
	}

	public void ReadRgba(int x0, int y0, int w, int h, byte[] dst)
	{
		byte[] dst2 = dst;
		Raster.CheckWindow(this, x0, y0, w, h, dst2);
		ZLibStream z = new ZLibStream(new IdatStream(_fs, _idatStart), CompressionMode.Decompress);
		int bpp;
		try
		{
			bpp = Math.Max(1, _channels * _depth / 8);
			try
			{
				if (_interlace == 0)
				{
					Pass(0, 0, 1, 1, _w, _h);
					return;
				}
				for (int i = 0; i < 7; i++)
				{
					Pass(Ax[i], Ay[i], Sx[i], Sy[i], (_w - Ax[i] + Sx[i] - 1) / Sx[i], (_h - Ay[i] + Sy[i] - 1) / Sy[i]);
				}
			}
			catch (InvalidDataException ex)
			{
				throw Raster.Bad(_path, ex.Message);
			}
		}
		finally
		{
			if (z != null)
			{
				((IDisposable)z).Dispose();
			}
		}
		void Pass(int px0, int py0, int dx, int dy, int pw, int ph)
		{
			if (pw > 0 && ph > 0)
			{
				int num = (int)(((long)pw * (long)_channels * _depth + 7) / 8);
				byte[] array = new byte[num];
				byte[] array2 = new byte[num];
				for (int j = 0; j < ph; j++)
				{
					int num2 = z.ReadByte();
					if (num2 < 0)
					{
						throw Raster.Bad(_path, "PNG data ends early");
					}
					z.ReadExactly(array, 0, num);
					Unfilter(num2, array, array2, bpp);
					int num3 = py0 + j * dy;
					if (num3 >= y0 && num3 < y0 + h)
					{
						Emit(array, pw, px0, dx, num3, x0, w, y0, dst2);
					}
					byte[] array3 = array2;
					array2 = array;
					array = array3;
				}
			}
		}
	}

	private static void Unfilter(int ft, byte[] cur, byte[] prev, int bpp)
	{
		int num = cur.Length;
		switch (ft)
		{
		case 1:
		{
			for (int l = bpp; l < num; l++)
			{
				cur[l] += cur[l - bpp];
			}
			break;
		}
		case 2:
		{
			for (int j = 0; j < num; j++)
			{
				cur[j] += prev[j];
			}
			break;
		}
		case 3:
		{
			for (int k = 0; k < num; k++)
			{
				cur[k] = (byte)(cur[k] + (((k >= bpp) ? cur[k - bpp] : 0) + prev[k] >> 1));
			}
			break;
		}
		case 4:
		{
			for (int i = 0; i < num; i++)
			{
				int num2 = ((i >= bpp) ? cur[i - bpp] : 0);
				int num3 = prev[i];
				int num4 = ((i >= bpp) ? prev[i - bpp] : 0);
				int num5 = num2 + num3 - num4;
				int num6 = Math.Abs(num5 - num2);
				int num7 = Math.Abs(num5 - num3);
				int num8 = Math.Abs(num5 - num4);
				cur[i] = (byte)(cur[i] + ((num6 <= num7 && num6 <= num8) ? num2 : ((num7 <= num8) ? num3 : num4)));
			}
			break;
		}
		default:
			throw new InvalidDataException("bad PNG filter type");
		case 0:
			break;
		}
	}

	private int Sample(byte[] row, int index)
	{
		switch (_depth)
		{
		case 8:
			return row[index];
		case 16:
			return (row[2 * index] << 8) | row[2 * index + 1];
		default:
		{
			int num = index * _depth;
			return (row[num >> 3] >> 8 - _depth - (num & 7)) & ((1 << _depth) - 1);
		}
		}
	}

	private static byte To8(int v, int depth)
	{
		return depth switch
		{
			8 => (byte)v, 
			16 => (byte)((v * 255 + 32767) / 65535), 
			_ => (byte)(v * 255 / ((1 << depth) - 1)), 
		};
	}

	private void Emit(byte[] row, int pw, int px0, int dx, int y, int wx0, int ww, int wy0, byte[] dst)
	{
		for (int i = 0; i < pw; i++)
		{
			int num = px0 + i * dx;
			if (num < wx0 || num >= wx0 + ww)
			{
				continue;
			}
			long num2 = ((long)(y - wy0) * (long)ww + (num - wx0)) * 4;
			byte b = byte.MaxValue;
			byte b2;
			byte b3;
			byte b4;
			switch (_ctype)
			{
			case 0:
			{
				int num4 = Sample(row, i);
				b2 = (b3 = (b4 = To8(num4, _depth)));
				if (_key != null && num4 == _key[0])
				{
					b = 0;
				}
				break;
			}
			case 2:
			{
				int num5 = Sample(row, 3 * i);
				int num6 = Sample(row, 3 * i + 1);
				int num7 = Sample(row, 3 * i + 2);
				b2 = To8(num5, _depth);
				b3 = To8(num6, _depth);
				b4 = To8(num7, _depth);
				if (_key != null && num5 == _key[0] && num6 == _key[1] && num7 == _key[2])
				{
					b = 0;
				}
				break;
			}
			case 3:
			{
				int num3 = Sample(row, i);
				if (num3 * 3 + 2 >= _plte.Length)
				{
					b2 = (b3 = (b4 = 0));
				}
				else
				{
					b2 = _plte[num3 * 3];
					b3 = _plte[num3 * 3 + 1];
					b4 = _plte[num3 * 3 + 2];
				}
				if (_trnsPal != null)
				{
					b = ((num3 < _trnsPal.Length) ? _trnsPal[num3] : byte.MaxValue);
				}
				break;
			}
			case 4:
				b2 = (b3 = (b4 = To8(Sample(row, 2 * i), _depth)));
				b = To8(Sample(row, 2 * i + 1), _depth);
				break;
			default:
				b2 = To8(Sample(row, 4 * i), _depth);
				b3 = To8(Sample(row, 4 * i + 1), _depth);
				b4 = To8(Sample(row, 4 * i + 2), _depth);
				b = To8(Sample(row, 4 * i + 3), _depth);
				break;
			}
			dst[num2] = b2;
			dst[num2 + 1] = b3;
			dst[num2 + 2] = b4;
			dst[num2 + 3] = b;
		}
	}

	public void Dispose()
	{
		_fs.Dispose();
	}
}
