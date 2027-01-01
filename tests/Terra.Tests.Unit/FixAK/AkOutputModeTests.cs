using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Render;
using Terra.Tests.RenderTests;
using Xunit;

namespace Terra.Tests.FixAK;

/// <summary>Fix round AK: panorama and cube map, batch of named views, walkthrough with its animated GIF. Rhino is not involved.</summary>
public sealed class AkOutputModeTests
{
	private static RenderCamera Pano() => new RenderCamera { Kind = CameraKind.Panorama, Eye = new V3(1, 2, 3), Target = new V3(1, 7, 3) };

	private static void Near(V3 a, V3 b, double tol = 1e-6) => Assert.True((a - b).Length < tol, a.X + "," + a.Y + "," + a.Z + " is not " + b.X + "," + b.Y + "," + b.Z);

	[Fact]
	public void PanoramaCentreLooksForward_AndTheSeamColumnsMeetBehind()
	{
		Near(PathTracer.PrimaryDirection(Pano(), 360, 180, 180, 90), new V3(0, 1, 0));
		// left and right edge are the same direction: straight back
		Near(PathTracer.PrimaryDirection(Pano(), 360, 180, 0, 90), new V3(0, -1, 0));
		Near(PathTracer.PrimaryDirection(Pano(), 360, 180, 360, 90), new V3(0, -1, 0));
		// in the picture: the first and the last column differ no more than any two neighbours
		RenderScene s = RenderTestKit.Scene(new SkySettings(), new V3(0.4, 0.3, 0.8));
		s.Camera = Pano();
		RenderResult r = RenderTestKit.Render(s, RenderTestKit.Linear(128, 64, 16, 1));
		double seam = 0, mid = 0;
		for (int y = 4; y < 28; y++)
		{
			seam += Math.Abs(r.Radiance[3 * (y * 128) + 1] - r.Radiance[3 * (y * 128 + 127) + 1]);
			mid += Math.Abs(r.Radiance[3 * (y * 128 + 63) + 1] - r.Radiance[3 * (y * 128 + 64) + 1]);
		}
		Assert.True(seam <= mid * 3 + 0.05 * 24 * r.MeanRadiance(), "seam " + seam + " mid " + mid);
	}

	[Fact]
	public void CubeFacesLookAlongTheSixAxes_AndShareTheirEdges()
	{
		List<CubeFace> f = CubeMap.Faces(Pano());
		Assert.Equal(CubeMap.Names, f.Select(x => x.Name).ToArray());
		V3[] look = { new V3(0, 1, 0), new V3(1, 0, 0), new V3(0, -1, 0), new V3(-1, 0, 0), new V3(0, 0, 1), new V3(0, 0, -1) };
		for (int i = 0; i < 6; i++)
		{
			Assert.Null(f[i].Camera.Problem());
			Near(PathTracer.PrimaryDirection(f[i].Camera, 100, 100, 50, 50), look[i]);
		}
		V3 Dir(int face, double x, double y) => PathTracer.PrimaryDirection(f[face].Camera, 100, 100, x, y);
		Near(Dir(0, 100, 30), Dir(1, 0, 30));   // front right edge = right left edge
		Near(Dir(3, 100, 70), Dir(0, 0, 70));   // left to front
		Near(Dir(4, 30, 100), Dir(0, 30, 0));   // bottom of up = top of front
		Near(Dir(5, 30, 0), Dir(0, 30, 100));   // top of down = bottom of front
	}

	private static List<Waypoint> Way() => new List<Waypoint>
	{
		new Waypoint { Eye = new V3(0, 0, 2), Target = new V3(0, 10, 2), FovDeg = 60 },
		new Waypoint { Eye = new V3(30, 0, 2), Target = new V3(30, 10, 2), FovDeg = 40 },
		new Waypoint { Eye = new V3(30, 5, 8), Target = new V3(0, 10, 2), FovDeg = 50 },
	};

	[Fact]
	public void WaypointPathHitsItsWaypoints_AndIsSmooth()
	{
		List<Waypoint> w = Way();
		int[] at = CameraPath.WaypointFrames(w, 40);
		Assert.Equal(0, at[0]);
		Assert.Equal(39, at[2]);
		List<Waypoint> f = CameraPath.Frames(w, 40);
		Assert.Equal(40, f.Count);
		for (int i = 0; i < 3; i++)
		{
			Near(f[at[i]].Eye, w[i].Eye);
			Near(f[at[i]].Target, w[i].Target);
			Assert.Equal(w[i].FovDeg, f[at[i]].FovDeg, 9);
		}
		Assert.True(Enumerable.Range(1, 39).All(i => (f[i].Eye - f[i - 1].Eye).Length < 3.0));
		Assert.Equal(new[] { 0, 1, 2 }, CameraPath.WaypointFrames(w, 3));
		Assert.Equal("render.out.fewFrames", Assert.Throws<CameraFileException>(() => CameraPath.Frames(w, 2)).Key);
	}

	[Theory]
	[InlineData("{\"views\":[{\"name\":\"../x\",\"view\":\"top\"}]}", "render.out.badName")]
	[InlineData("{\"views\":[{\"name\":\"a\",\"view\":\"top\"},{\"name\":\"A\",\"view\":\"top\"}]}", "render.out.badName")]
	[InlineData("{\"views\":[{\"name\":\"a\",\"view\":\"side\"}]}", "render.out.badView")]
	[InlineData("{\"views\":[{\"name\":\"a\",\"eye\":[0,0,0],\"target\":[0,0,0]}]}", "render.out.badCamera")]
	[InlineData("{\"views\":[]}", "render.out.badFile")]
	[InlineData("not json", "render.out.badFile")]
	public void BadViewFilesAreRefused(string json, string key)
	{
		Assert.Equal(key, Assert.Throws<CameraFileException>(() => CameraPath.ReadViews(json)).Key);
	}

	/// <summary>An independent GIF reader for the test: all frames as RGB.</summary>
	private static List<byte[]> DecodeGif(byte[] g, out int w, out int h, out int delay)
	{
		Assert.Equal("GIF89a", Encoding.ASCII.GetString(g, 0, 6));
		w = g[6] | g[7] << 8;
		h = g[8] | g[9] << 8;
		delay = 0;
		int p = 13;
		byte[] pal = new byte[3 * (2 << (g[10] & 7))];
		Array.Copy(g, p, pal, 0, pal.Length);
		p += pal.Length;
		List<byte[]> frames = new List<byte[]>();
		while (g[p] != 0x3B)
		{
			if (g[p] == 0x21)
			{
				if (g[p + 1] == 0xF9)
				{
					delay = g[p + 4] | g[p + 5] << 8;
				}
				for (p += 2; g[p] != 0; p += g[p] + 1) { }
				p++;
				continue;
			}
			Assert.Equal(0x2C, g[p]);
			p += 10;
			int min = g[p++];
			List<byte> data = new List<byte>();
			for (; g[p] != 0; p += g[p] + 1)
			{
				data.AddRange(new ArraySegment<byte>(g, p + 1, g[p]));
			}
			p++;
			int clear = 1 << min, size = min + 1, bit = 0;
			List<byte[]> table = new List<byte[]>();
			byte[] prev = null;
			List<byte> px = new List<byte>();
			while (true)
			{
				int code = 0;
				for (int i = 0; i < size; i++, bit++)
				{
					code |= (data[bit / 8] >> (bit % 8) & 1) << i;
				}
				if (code == clear)
				{
					table = Enumerable.Range(0, clear + 2).Select(i => new[] { (byte)i }).ToList();
					size = min + 1;
					prev = null;
					continue;
				}
				if (code == clear + 1)
				{
					break;
				}
				Assert.True(code <= table.Count, "bad code");
				byte[] entry = code < table.Count ? table[code] : prev.Append(prev[0]).ToArray();
				px.AddRange(entry);
				if (prev != null && table.Count < 4096)
				{
					table.Add(prev.Append(entry[0]).ToArray());
					if (table.Count == 1 << size && size < 12)
					{
						size++;
					}
				}
				prev = entry;
			}
			Assert.Equal(w * h, px.Count);
			frames.Add(px.SelectMany(i => new[] { pal[3 * i], pal[3 * i + 1], pal[3 * i + 2] }).ToArray());
		}
		return frames;
	}

	[Fact]
	public void GifDecodesBackToTheSameFrames()
	{
		// few colours: exact. Noise over many pixels: every LZW width and a table reset are passed.
		int w = 160, h = 120;
		Random rng = new Random(5);
		byte[][] colours = { new byte[] { 0, 0, 0 }, new byte[] { 255, 0, 0 }, new byte[] { 10, 200, 30 }, new byte[] { 250, 250, 250 } };
		List<byte[]> src = Enumerable.Range(0, 3).Select(n => Enumerable.Range(0, w * h).SelectMany(i => colours[rng.Next(4)]).ToArray()).ToList();
		GifBuilder b = new GifBuilder(w, h);
		src.ForEach(b.Add);
		byte[] gif = b.Build(12.5);
		List<byte[]> back = DecodeGif(gif, out int gw, out int gh, out int delay);
		Assert.Equal((w, h, 8, 3), (gw, gh, delay, back.Count));
		for (int i = 0; i < 3; i++)
		{
			Assert.Equal(src[i], back[i]);
		}
		// many colours: close, not exact
		byte[] grad = Enumerable.Range(0, w * h).SelectMany(i => new[] { (byte)(i % w), (byte)(i / w * 2), (byte)rng.Next(256) }).ToArray();
		GifBuilder c = new GifBuilder(w, h);
		c.Add(grad);
		byte[] one = DecodeGif(c.Build(24), out _, out _, out _)[0];
		Assert.True(grad.Zip(one, (x, y) => Math.Abs(x - y)).Average() < 20);
		// the reader of the program itself accepts the file too
		string file = Path.GetTempFileName();
		try
		{
			File.WriteAllBytes(file, gif);
			using FileStream fs = File.OpenRead(file);
			using Terra.IO.Imaging.GifReader r = new Terra.IO.Imaging.GifReader(fs, file);
			Assert.Equal((w, h), (r.Width, r.Height));
		}
		finally
		{
			File.Delete(file);
		}
	}

	private static int Run(out string text, params string[] args)
	{
		StringWriter o = new StringWriter();
		int rc = RenderCommandLine.Run(new[] { "render" }.Concat(args).ToArray(), o, o);
		text = o.ToString();
		return rc;
	}

	private static string[] Place(params string[] rest) => rest.Concat(new[] { "--demo", "--lat", "-33.05", "--lon", "-71.6", "--date", "2026-12-21", "--time", "15:00", "--quality", "draft", "--threads", "2" }).ToArray();

	private static (int, int) PngSize(string file)
	{
		byte[] b = File.ReadAllBytes(file);
		return (b[18] << 8 | b[19], b[22] << 8 | b[23]);
	}

	private static string Dir()
	{
		string d = Path.Combine(Path.GetTempPath(), "terra-ak-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(d);
		return d;
	}

	[Fact]
	public void CommandLinePanoramaWritesTheEquirectangleAndSixFaces()
	{
		string d = Dir();
		try
		{
			string pano = Path.Combine(d, "p.png"), cube = Path.Combine(d, "cube");
			Assert.True(Run(out string t, Place("panorama", "--width", "64", "--out", pano, "--cube", cube)) == 0, t);
			Assert.Equal((64, 32), PngSize(pano));
			// the default eye stands above the ground, not under it: a picture with daylight in it, not a black one
			Assert.True(new FileInfo(pano).Length > 1500, "the panorama is (nearly) one colour: " + new FileInfo(pano).Length);
			Assert.Equal(CubeMap.Names.Select(n => "cube_" + n + ".png").OrderBy(x => x), Directory.GetFiles(cube).Select(Path.GetFileName).OrderBy(x => x));
			Assert.Equal((16, 16), PngSize(Path.Combine(cube, "cube_up.png")));
			Assert.Equal(2, Run(out t, Place("panorama", "--aspect", "4:3", "--out", pano)));
			Assert.Equal(2, Run(out t, Place("panorama")));
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void CommandLineBatchWritesOnePicturePerNamedView()
	{
		string d = Dir();
		try
		{
			string views = Path.Combine(d, "v.json"), outDir = Path.Combine(d, "out");
			File.WriteAllText(views, "{\"views\":[{\"name\":\"from above\",\"view\":\"top\"},{\"name\":\"corner\",\"eye\":[-40,-40,20],\"target\":[0,0,2],\"fov\":50}]}");
			Assert.True(Run(out string t, Place("batch", "--width", "64", "--views", views, "--out", outDir)) == 0, t);
			Assert.Equal(new[] { "corner.png", "from above.png" }, Directory.GetFiles(outDir).Select(Path.GetFileName).OrderBy(x => x).ToArray());
			Assert.NotEqual(File.ReadAllBytes(Path.Combine(outDir, "corner.png")), File.ReadAllBytes(Path.Combine(outDir, "from above.png")));
			Assert.Contains("Scene extent", t);
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void CommandLineWalkthroughWritesNumberedFramesAndAGif()
	{
		string d = Dir();
		try
		{
			string path = Path.Combine(d, "path.json"), outDir = Path.Combine(d, "out");
			File.WriteAllText(path, "{\"waypoints\":[{\"eye\":[-40,-40,10],\"target\":[0,0,2]},{\"eye\":[40,-40,10],\"target\":[0,0,2]}]}");
			Assert.True(Run(out string t, Place("walkthrough", "--width", "64", "--frames", "4", "--fps", "5", "--path", path, "--out", outDir)) == 0, t);
			Assert.Equal(4, Directory.GetFiles(outDir, "frame_*.png").Length);
			Assert.True(File.Exists(Path.Combine(outDir, "frame_0004.png")));
			List<byte[]> frames = DecodeGif(File.ReadAllBytes(Path.Combine(outDir, "walkthrough.gif")), out int w, out int h, out int delay);
			Assert.Equal((4, 64, 36, 20), (frames.Count, w, h, delay));
			Assert.Equal(3, Run(out t, Place("walkthrough", "--frames", "1", "--path", path, "--out", outDir)));
			// a path file that does not exist
			Assert.Equal(3, Run(out t, Place("walkthrough", "--path", Path.Combine(d, "none.json"), "--out", outDir)));
		}
		finally { Directory.Delete(d, true); }
	}
}
