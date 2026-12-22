using System;
using System.IO;

namespace Terra.IO.Jp2;

/// <summary>
/// A JPEG 2000 image (a JP2 file or a raw codestream .j2k/.j2c): the boxes and the codestream together. Opening reads the boxes and the codestream's tile-part index (once per file; large files keep it
/// in a small cache); <see cref="ReadWindow"/> then decodes only what a window needs. Pure managed code.
/// </summary>
public sealed class Jp2Image : IDisposable
{
	private readonly Stream _stream;
	private readonly bool _ownsStream;

	public Jp2Container Container { get; }
	public J2kCodestream Codestream { get; }
	public string Name { get; }

	public int Width => Codestream.Width;
	public int Height => Codestream.Height;
	public int Components => Codestream.Components;

	private Jp2Image(Stream s, bool owns, string name, bool header, J2kOptions options)
	{
		_stream = s;
		_ownsStream = owns;
		Name = name ?? "";
		Container = Jp2Container.Parse(s);
		Codestream = header ? J2kCodestream.OpenHeader(s, Container.CodestreamStart, Container.CodestreamEnd, Name) : J2kCodestream.Open(s, Container.CodestreamStart, Container.CodestreamEnd, Name, options);
	}

	/// <summary>Opens a file for decoding; the returned object owns the file handle.</summary>
	public static Jp2Image Open(string path, J2kOptions options = null)
	{
		FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.RandomAccess);
		try
		{
			return new Jp2Image(fs, true, path, false, options);
		}
		catch
		{
			fs.Dispose();
			throw;
		}
	}

	public static Jp2Image Open(Stream s, string name, J2kOptions options = null)
	{
		return new Jp2Image(s, false, name, false, options);
	}

	/// <summary>Reads only the boxes and the main header (fast, no index): to describe a file in a list.</summary>
	public static Jp2Image OpenHeader(string path)
	{
		FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.RandomAccess);
		try
		{
			return new Jp2Image(fs, true, path, true, null);
		}
		catch
		{
			fs.Dispose();
			throw;
		}
	}

	/// <summary>Decodes a window of one component; <paramref name="reduce"/> drops that many resolution levels (the window is then in samples of the reduced grid).</summary>
	public int[] ReadWindow(int comp, int x0, int y0, int w, int h, int reduce = 0)
	{
		return Codestream.Decode(comp, x0, y0, w, h, reduce);
	}

	public int[] ReadAll(int comp, int reduce = 0)
	{
		return ReadWindow(comp, 0, 0, Codestream.ComponentWidth(comp, reduce), Codestream.ComponentHeight(comp, reduce), reduce);
	}

	public void Dispose()
	{
		Codestream.Dispose();
		if (_ownsStream) _stream.Dispose();
	}
}
