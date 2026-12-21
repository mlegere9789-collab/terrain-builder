using System;
using System.Globalization;
using System.IO;
using System.Threading;

namespace Terra.Core;

/// <summary>A compressed part of an input file asked for more memory than the file may use (a decompression bomb, or a damaged size field).</summary>
public sealed class InflateLimitException : IOException
{
	public InflateLimitException(string message) : base(message) { }
}

/// <summary>
/// What the compressed parts of ONE input file may inflate to in all (QC10-05): the smaller of an absolute limit and a multiple of the file's own size. A deflate stream can
/// expand 1,032 times, so a 0.5 MB file could ask for 0.5 GB per array and 2 GB in all; every reader that inflates data of a file it did not write takes its sizes from the
/// budget BEFORE it allocates, so the answer to a hostile file is a refusal, not an out-of-memory error in the host program.
/// </summary>
public sealed class InflateBudget
{
	/// <summary>The most any one file may inflate to in all: 512 MiB (a larger terrain is read from tiles, not from one compressed array).</summary>
	public const long AbsoluteMaxBytes = 512L * 1024 * 1024;

	/// <summary>The largest expansion ratio of the data of a file, as a multiple of its own size. Real terrain, mesh and image data compress 2 to 20 times; 64 leaves room for flat parts.</summary>
	public const long MaxRatio = 64;

	/// <summary>Added to the ratio limit so that a small honest file (a few KB) is not refused for a few MB of flat data.</summary>
	public const long SlackBytes = 8L * 1024 * 1024;

	/// <summary>Added to the ratio limit of ONE compressed part (a strip, a tile, a chunk): flat data of an ordinary tile (a 2048 x 2048 tile of sea level) compresses a thousand times.</summary>
	public const long PartSlackBytes = 32L * 1024 * 1024;

	/// <summary>The most one compressed part (a strip, a tile, a chunk, a stream) of <paramref name="compressedBytes"/> bytes may inflate to: <see cref="MaxRatio"/> times its size plus <see cref="PartSlackBytes"/>, at most <see cref="AbsoluteMaxBytes"/>.</summary>
	public static long PartLimit(long compressedBytes)
	{
		long c = compressedBytes < 0 ? 0 : compressedBytes;
		return Math.Min(AbsoluteMaxBytes, c > (AbsoluteMaxBytes / MaxRatio) ? AbsoluteMaxBytes : c * MaxRatio + PartSlackBytes);
	}

	/// <summary>The text of the refusal of one part.</summary>
	public static string PartRefusal(long asked, long compressedBytes, string what)
	{
		return string.Format(CultureInfo.InvariantCulture, "{0} claims {1:0.#} MB of data in {2:0.###} MB of compressed bytes; at most {3:0.#} MB ({4} times its size plus {5} MB, never more than {6} MB) is read from one compressed part - the size field is wrong or the file is a decompression bomb",
			what, asked / 1048576.0, compressedBytes / 1048576.0, PartLimit(compressedBytes) / 1048576.0, MaxRatio, PartSlackBytes / 1048576, AbsoluteMaxBytes / 1048576);
	}

	private long _used;
	private readonly string _file;

	/// <summary>Everything the file may inflate to, in bytes.</summary>
	public long LimitBytes { get; }

	public long UsedBytes => Interlocked.Read(ref _used);

	/// <param name="fileBytes">The size of the file on disk (or of the part that holds the compressed data).</param>
	/// <param name="fileName">The name shown in the refusal.</param>
	public InflateBudget(long fileBytes, string fileName = "")
	{
		long byRatio = fileBytes < 0 ? 0 : (fileBytes > (long.MaxValue - SlackBytes) / MaxRatio ? long.MaxValue : fileBytes * MaxRatio + SlackBytes);
		LimitBytes = Math.Min(AbsoluteMaxBytes, byRatio);
		_file = fileName ?? "";
	}

	/// <summary>True and counted when <paramref name="bytes"/> more may be inflated; false (nothing counted) when that would pass the limit.</summary>
	public bool TryTake(long bytes)
	{
		if (bytes < 0)
		{
			return false;
		}
		while (true)
		{
			long used = Interlocked.Read(ref _used);
			if (bytes > LimitBytes - used)
			{
				return false;
			}
			if (Interlocked.CompareExchange(ref _used, used + bytes, used) == used)
			{
				return true;
			}
		}
	}

	/// <summary>Counts <paramref name="bytes"/> or throws <see cref="InflateLimitException"/> saying what was asked for and what the file may use.</summary>
	public void Take(long bytes, string what)
	{
		if (!TryTake(bytes))
		{
			throw new InflateLimitException(Refusal(bytes, what));
		}
	}

	/// <summary>The text of the refusal.</summary>
	public string Refusal(long asked, string what)
	{
		return string.Format(CultureInfo.InvariantCulture, "{0}: {1} would inflate to {2:0.#} MB, but a file of this size may expand to {3:0.#} MB in all (at most {4} times its size and {5} MB); the size field is wrong or the file is a decompression bomb",
			_file.Length > 0 ? _file : "the file", what, asked / 1048576.0, LimitBytes / 1048576.0, MaxRatio, AbsoluteMaxBytes / 1048576);
	}

	/// <summary>
	/// Inflates exactly <paramref name="expected"/> bytes from <paramref name="source"/> into one new array, after counting them against the budget; fewer bytes than expected are an error
	/// (<see cref="InvalidDataException"/>); a stream that holds more is read no further than expected.
	/// </summary>
	public byte[] Read(Stream source, long expected, string what)
	{
		if (expected < 0 || expected > int.MaxValue)
		{
			throw new InflateLimitException(Refusal(expected, what));
		}
		Take(expected, what);
		byte[] result = new byte[expected];
		int got = 0;
		while (got < result.Length)
		{
			int n = source.Read(result, got, result.Length - got);
			if (n <= 0)
			{
				break;
			}
			got += n;
		}
		if (got < result.Length)
		{
			throw new InvalidDataException(what + " inflates to only " + got.ToString(CultureInfo.InvariantCulture) + " bytes, not the " + expected.ToString(CultureInfo.InvariantCulture) + " it declares");
		}
		return result;
	}

	/// <summary>
	/// Copies <paramref name="source"/> to <paramref name="destination"/> and stops with <see cref="InflateLimitException"/> as soon as more than <paramref name="limit"/> bytes have come out
	/// (nothing beyond the limit is written). Returns the number of bytes copied.
	/// </summary>
	public static long CopyLimited(Stream source, Stream destination, long limit, string what)
	{
		byte[] buffer = new byte[65536];
		long total = 0;
		int n;
		while ((n = source.Read(buffer, 0, buffer.Length)) > 0)
		{
			if (total + n > limit)
			{
				throw new InflateLimitException(string.Format(CultureInfo.InvariantCulture, "{0} inflates beyond {1:0.#} MB (the most one compressed part may expand to); the size field is wrong or the file is a decompression bomb", what, limit / 1048576.0));
			}
			destination.Write(buffer, 0, n);
			total += n;
		}
		return total;
	}
}
