using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Terra.Render;

/// <summary>
/// Builds a looping animated GIF (GIF89a) from RGB frames of one size, with code of this repository only. One palette of at most 256 colours serves all frames (median cut over every pixel
/// of every frame), so that colours do not flicker; no dithering, so smooth skies may show bands. Frames are held compressed until <see cref="Build"/>.
/// </summary>
public sealed class GifBuilder
{
	private const int Bins = 1 << 15;

	private readonly int _w, _h;

	private readonly List<byte[]> _frames = new List<byte[]>();

	private readonly long[] _count = new long[Bins], _r = new long[Bins], _g = new long[Bins], _b = new long[Bins];

	public GifBuilder(int width, int height)
	{
		if (width < 1 || height < 1 || width > 65535 || height > 65535)
		{
			throw new ArgumentOutOfRangeException(nameof(width));
		}
		_w = width;
		_h = height;
	}

	public int Count => _frames.Count;

	private static int Bin(byte r, byte g, byte b)
	{
		return (r >> 3) << 10 | (g >> 3) << 5 | (b >> 3);
	}

	/// <summary>Adds a frame: 8-bit RGB, top row first.</summary>
	public void Add(byte[] rgb)
	{
		if (rgb == null || rgb.Length != _w * _h * 3)
		{
			throw new ArgumentException("The frame does not have the size of the animation.");
		}
		for (int i = 0; i < rgb.Length; i += 3)
		{
			int k = Bin(rgb[i], rgb[i + 1], rgb[i + 2]);
			_count[k]++;
			_r[k] += rgb[i];
			_g[k] += rgb[i + 1];
			_b[k] += rgb[i + 2];
		}
		using MemoryStream ms = new MemoryStream();
		using (DeflateStream z = new DeflateStream(ms, CompressionLevel.Fastest, true))
		{
			z.Write(rgb, 0, rgb.Length);
		}
		_frames.Add(ms.ToArray());
	}

	/// <summary>The GIF file. Each frame is shown for 1/fps seconds rounded to the hundredth of a second of the format (at least 2); the animation loops forever.</summary>
	public byte[] Build(double fps)
	{
		if (_frames.Count == 0)
		{
			throw new InvalidOperationException("An animation needs at least one frame.");
		}
		byte[] map = new byte[Bins];
		byte[] palette = Palette(map);
		int delay = (int)Math.Max(2, Math.Min(65535, Math.Round(100.0 / Math.Max(0.01, fps))));
		using MemoryStream o = new MemoryStream();
		foreach (char c in "GIF89a")
		{
			o.WriteByte((byte)c);
		}
		Word(o, _w);
		Word(o, _h);
		o.Write(new byte[] { 0xF7, 0, 0 }, 0, 3);
		o.Write(palette, 0, palette.Length);
		byte[] loop = { 0x21, 0xFF, 11, (byte)'N', (byte)'E', (byte)'T', (byte)'S', (byte)'C', (byte)'A', (byte)'P', (byte)'E', (byte)'2', (byte)'.', (byte)'0', 3, 1, 0, 0, 0 };
		o.Write(loop, 0, loop.Length);
		byte[] rgb = new byte[_w * _h * 3];
		byte[] index = new byte[_w * _h];
		foreach (byte[] packed in _frames)
		{
			using (DeflateStream z = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress))
			{
				int got = 0;
				while (got < rgb.Length)
				{
					int n = z.Read(rgb, got, rgb.Length - got);
					if (n <= 0)
					{
						throw new InvalidDataException("A frame could not be read back.");
					}
					got += n;
				}
			}
			for (int i = 0; i < index.Length; i++)
			{
				index[i] = map[Bin(rgb[3 * i], rgb[3 * i + 1], rgb[3 * i + 2])];
			}
			o.Write(new byte[] { 0x21, 0xF9, 4, 0x04 }, 0, 4);
			Word(o, delay);
			o.Write(new byte[] { 0, 0, 0x2C }, 0, 3);
			Word(o, 0);
			Word(o, 0);
			Word(o, _w);
			Word(o, _h);
			o.WriteByte(0);
			Lzw(o, index);
		}
		o.WriteByte(0x3B);
		return o.ToArray();
	}

	private static void Word(Stream o, int v)
	{
		o.WriteByte((byte)v);
		o.WriteByte((byte)(v >> 8));
	}

	/// <summary>Median cut over the colour bins that occur: 256 boxes, each shown as the mean of its pixels. Fills the bin-to-index map.</summary>
	private byte[] Palette(byte[] map)
	{
		List<int> used = new List<int>();
		for (int k = 0; k < Bins; k++)
		{
			if (_count[k] > 0)
			{
				used.Add(k);
			}
		}
		List<List<int>> boxes = new List<List<int>> { used };
		while (boxes.Count < 256)
		{
			int best = -1, bestShift = 0;
			long bestScore = 0;
			for (int i = 0; i < boxes.Count; i++)
			{
				if (boxes[i].Count < 2)
				{
					continue;
				}
				long pixels = 0;
				foreach (int k in boxes[i])
				{
					pixels += _count[k];
				}
				for (int shift = 0; shift <= 10; shift += 5)
				{
					int lo = 31, hi = 0;
					foreach (int k in boxes[i])
					{
						int v = (k >> shift) & 31;
						lo = Math.Min(lo, v);
						hi = Math.Max(hi, v);
					}
					long score = (hi - lo) * pixels;
					if (score > bestScore)
					{
						bestScore = score;
						best = i;
						bestShift = shift;
					}
				}
			}
			if (best < 0)
			{
				break;
			}
			List<int> box = boxes[best];
			int s = bestShift;
			box.Sort((a, b) => ((a >> s) & 31) != ((b >> s) & 31) ? ((a >> s) & 31).CompareTo((b >> s) & 31) : a.CompareTo(b));
			long total = 0, sum = 0;
			foreach (int k in box)
			{
				total += _count[k];
			}
			int cut = 0;
			while (cut < box.Count - 1 && sum + _count[box[cut]] <= total / 2)
			{
				sum += _count[box[cut++]];
			}
			cut = Math.Max(1, cut);
			boxes[best] = box.GetRange(0, cut);
			boxes.Add(box.GetRange(cut, box.Count - cut));
		}
		byte[] pal = new byte[768];
		for (int i = 0; i < boxes.Count; i++)
		{
			long n = 0, r = 0, g = 0, b = 0;
			foreach (int k in boxes[i])
			{
				n += _count[k];
				r += _r[k];
				g += _g[k];
				b += _b[k];
				map[k] = (byte)i;
			}
			pal[3 * i] = (byte)((r + n / 2) / n);
			pal[3 * i + 1] = (byte)((g + n / 2) / n);
			pal[3 * i + 2] = (byte)((b + n / 2) / n);
		}
		return pal;
	}

	/// <summary>The variable-width LZW of the GIF format, 8-bit symbols, written in sub-blocks of at most 255 bytes.</summary>
	private static void Lzw(Stream o, byte[] data)
	{
		const int Clear = 256, End = 257;
		o.WriteByte(8);
		byte[] block = new byte[255];
		int used = 0, bits = 0, size = 9, next = 258;
		uint acc = 0;
		Dictionary<int, int> table = new Dictionary<int, int>();

		void Flush()
		{
			if (used > 0)
			{
				o.WriteByte((byte)used);
				o.Write(block, 0, used);
				used = 0;
			}
		}
		void Put(byte v)
		{
			block[used++] = v;
			if (used == block.Length)
			{
				Flush();
			}
		}
		void Emit(int code)
		{
			acc |= (uint)code << bits;
			bits += size;
			while (bits >= 8)
			{
				Put((byte)acc);
				acc >>= 8;
				bits -= 8;
			}
		}

		Emit(Clear);
		int prefix = data[0];
		for (int i = 1; i < data.Length; i++)
		{
			int key = prefix << 8 | data[i];
			if (table.TryGetValue(key, out int code))
			{
				prefix = code;
				continue;
			}
			Emit(prefix);
			if (next < 4096)
			{
				if (next == 1 << size && size < 12)
				{
					size++;
				}
				table[key] = next++;
			}
			else
			{
				Emit(Clear);
				table.Clear();
				size = 9;
				next = 258;
			}
			prefix = data[i];
		}
		Emit(prefix);
		// the reader adds one more table entry for the last code, and may widen before the end code
		if (next == 1 << size && size < 12)
		{
			size++;
		}
		Emit(End);
		if (bits > 0)
		{
			Put((byte)acc);
		}
		Flush();
		o.WriteByte(0);
	}
}
