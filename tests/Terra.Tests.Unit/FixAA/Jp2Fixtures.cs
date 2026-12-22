using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Terra.Tests.Fix;

namespace Terra.Tests.FixAA;

/// <summary>The JPEG 2000 files of tests/data/jp2 and what OpenJPEG decoded from them (tools/jp2fixtures).</summary>
internal static class Jp2Fixtures
{
	public static string Dir => SourceTree.Path_("tests/data/jp2");

	public static string Codec(string name) => Path.Combine(Dir, "codec", name);

	private static readonly object Gate = new object();
	private static int[] _expected;
	private static JsonDocument _manifest;

	public static JsonElement Manifest
	{
		get
		{
			lock (Gate)
			{
				if (_manifest == null)
				{
					_manifest = JsonDocument.Parse(File.ReadAllText(Codec("manifest.json")));
				}
				return _manifest.RootElement;
			}
		}
	}

	public static IEnumerable<string> Names => Manifest.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal);

	public static int[] Expected()
	{
		lock (Gate)
		{
			if (_expected == null)
			{
				using (FileStream fs = File.OpenRead(Codec("expected.bin.gz")))
				using (GZipStream gz = new GZipStream(fs, CompressionMode.Decompress))
				using (MemoryStream ms = new MemoryStream())
				{
					gz.CopyTo(ms);
					byte[] b = ms.ToArray();
					_expected = new int[b.Length / 4];
					Buffer.BlockCopy(b, 0, _expected, 0, b.Length);
				}
			}
			return _expected;
		}
	}

	public static string NewTemp(string tag)
	{
		string d = Path.Combine(Path.GetTempPath(), "terra-jp2-" + tag + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		Directory.CreateDirectory(d);
		return d;
	}

	public static void CopyDir(string from, string to)
	{
		Directory.CreateDirectory(to);
		foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
		foreach (string f in Directory.GetFiles(to)) File.SetAttributes(f, FileAttributes.Normal);
	}
}
