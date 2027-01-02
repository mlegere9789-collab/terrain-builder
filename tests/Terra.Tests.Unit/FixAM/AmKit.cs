using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Terra.Render;

namespace Terra.Tests.FixAM;

internal static class AmKit
{
	public static int Run(out string text, params string[] args)
	{
		StringWriter o = new StringWriter();
		int rc = RenderCommandLine.Run(new[] { "render" }.Concat(args).ToArray(), o, o);
		text = o.ToString();
		return rc;
	}

	/// <summary>The demo scene at a neutral southern-hemisphere place, draft quality.</summary>
	public static string[] Demo(string time, params string[] rest) => rest.Concat(new[] { "--demo", "--lat", "-33.05", "--lon", "-71.6", "--date", "2026-12-21", "--time", time, "--quality", "draft", "--threads", "2" }).ToArray();

	public static string Dir()
	{
		string d = Path.Combine(Path.GetTempPath(), "terra-am-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(d);
		return d;
	}

	/// <summary>Reads the 8-bit RGB PNG files this program writes.</summary>
	public static (byte[] Px, int W, int H) ReadPng(string file)
	{
		byte[] b = File.ReadAllBytes(file);
		int Int(int o) => b[o] << 24 | b[o + 1] << 16 | b[o + 2] << 8 | b[o + 3];
		int w = Int(16), h = Int(20);
		MemoryStream idat = new MemoryStream();
		for (int p = 8; p < b.Length; p += Int(p) + 12)
		{
			if (b[p + 4] == 'I' && b[p + 5] == 'D' && b[p + 6] == 'A' && b[p + 7] == 'T')
			{
				idat.Write(b, p + 8, Int(p));
			}
		}
		idat.Position = 0;
		MemoryStream raw = new MemoryStream();
		using (ZLibStream z = new ZLibStream(idat, CompressionMode.Decompress))
		{
			z.CopyTo(raw);
		}
		byte[] r = raw.ToArray(), px = new byte[w * h * 3];
		int stride = w * 3;
		for (int y = 0; y < h; y++)
		{
			int filter = r[y * (stride + 1)];
			for (int x = 0; x < stride; x++)
			{
				int a = x >= 3 ? px[y * stride + x - 3] : 0;
				int u = y > 0 ? px[(y - 1) * stride + x] : 0;
				int c = x >= 3 && y > 0 ? px[(y - 1) * stride + x - 3] : 0;
				int pa = Math.Abs(u - c), pb = Math.Abs(a - c), pc = Math.Abs(a + u - 2 * c);
				int predict = filter switch { 0 => 0, 1 => a, 2 => u, 3 => (a + u) / 2, _ => pa <= pb && pa <= pc ? a : pb <= pc ? u : c };
				px[y * stride + x] = (byte)(r[y * (stride + 1) + 1 + x] + predict);
			}
		}
		return (px, w, h);
	}

	/// <summary>A rectangle of a picture.</summary>
	public static byte[] Cut((byte[] Px, int W, int H) p, int x, int y, int w, int h)
	{
		byte[] o = new byte[w * h * 3];
		for (int row = 0; row < h; row++)
		{
			Array.Copy(p.Px, 3 * ((y + row) * p.W + x), o, 3 * row * w, 3 * w);
		}
		return o;
	}
}
