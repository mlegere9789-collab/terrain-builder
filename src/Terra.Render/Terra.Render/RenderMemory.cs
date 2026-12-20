using System;
using System.Globalization;
using Terra.Core;

namespace Terra.Render;

/// <summary>
/// The memory a picture needs, worked out before anything is allocated. A picture keeps its linear radiance (3 floats per pixel), a denoised picture also the albedo, normal and depth
/// guides and two work images, and the file writers hold an 8-bit copy and the encoded data. A plan that does not fit is refused with a message that says how wide a picture of
/// the same shape can be.
/// </summary>
public static class RenderMemory
{
	/// <summary>Bytes per pixel that every picture needs: radiance 12, the 8-bit copy 3, the PNG scan lines and encoded data about 6.</summary>
	public const int BytesPerPixel = 21;

	/// <summary>Extra bytes per pixel of the Radiance HDR file.</summary>
	public const int HdrBytesPerPixel = 4;

	/// <summary>Extra bytes per pixel when the picture is denoised: albedo 12, normal 12, depth 4, two work images 24.</summary>
	public const int DenoiseBytesPerPixel = 52;

	/// <summary>The share of the available memory a picture may use (the scene, the rays and the rest of the program need the remainder).</summary>
	public const double Share = 0.6;

	private static long _override;

	/// <summary>For tests and for a person who wants to limit the render: when above zero, the memory (bytes) taken as available instead of what the computer reports.</summary>
	public static long AvailableOverride
	{
		get { return System.Threading.Interlocked.Read(ref _override); }
		set { System.Threading.Interlocked.Exchange(ref _override, value); }
	}

	/// <summary>Bytes the picture of the plan needs.</summary>
	public static long Bytes(QualityPlan plan, bool hdr = false)
	{
		long px = (long)plan.Width * plan.Height;
		long per = BytesPerPixel + (hdr ? HdrBytesPerPixel : 0) + (plan.Denoise && plan.DenoiseStrength > 0.0 ? DenoiseBytesPerPixel : 0);
		return px * per;
	}

	/// <summary>The memory the program may count on: the limit of the process (container or setting) or the free physical memory, and in a 32-bit process at most 1 GB.</summary>
	public static long Available()
	{
		long over = AvailableOverride;
		if (over > 0)
		{
			return over;
		}
		long total;
#if NET7_0_OR_GREATER
		total = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
		if (total <= 0)
		{
			total = 8L << 30;
		}
#else
		total = Environment.Is64BitProcess ? (8L << 30) : (1L << 30);
#endif
		if (!Environment.Is64BitProcess)
		{
			total = Math.Min(total, 1L << 30);
		}
		return total;
	}

	/// <summary>The widest picture of the shape (<paramref name="aspect"/> = width / height) that fits in the share of the available memory.</summary>
	public static int LargestWidth(QualityPlan plan, bool hdr = false)
	{
		double aspect = plan.Height > 0 ? (double)plan.Width / plan.Height : 1.0;
		long per = BytesPerPixel + (hdr ? HdrBytesPerPixel : 0) + (plan.Denoise && plan.DenoiseStrength > 0.0 ? DenoiseBytesPerPixel : 0);
		double pixels = Available() * Share / per;
		double width = Math.Sqrt(pixels * aspect);
		return (int)Math.Max(16.0, Math.Min(16384.0, Math.Floor(width / 16.0) * 16.0));
	}

	/// <summary>Null when the picture fits, otherwise E1156 (before anything is allocated).</summary>
	public static Msg Check(QualityPlan plan, bool hdr = false)
	{
		long need = Bytes(plan, hdr);
		long have = (long)(Available() * Share);
		if (need <= have)
		{
			return null;
		}
		return RenderInputMessages.E1156(Describe(need), Describe(have), LargestWidth(plan, hdr));
	}

	/// <summary>"640 MB", "5.6 GB".</summary>
	public static string Describe(long bytes)
	{
		double gb = bytes / 1e9;
		return gb >= 1.0 ? gb.ToString("0.#", CultureInfo.InvariantCulture) + " GB" : Math.Max(1.0, Math.Round(bytes / 1e6)).ToString("0", CultureInfo.InvariantCulture) + " MB";
	}
}
