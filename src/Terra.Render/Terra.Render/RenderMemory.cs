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

	/// <summary>The share of the available memory a picture may use (the scene, its acceleration structure, the rays and the rest of the program need the remainder; the estimate of <see cref="Bytes"/> is the picture alone).</summary>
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

	/// <summary>The most memory ever counted on, however large the computer: a picture that needs more than <see cref="Share"/> of this is refused (the scene, its acceleration structure and the rays live in the rest).</summary>
	public const long CapBytes = 16L << 30;

	/// <summary>The least that is ever counted on: a small picture must still be possible on a computer that reports almost nothing free (it needs a few tens of megabytes).</summary>
	public const long FloorBytes = 256L << 20;

	/// <summary>
	/// The memory the program may count on: what is FREE now (the limit of the process, a container or the physical memory, less what is already in use by everything on the computer), at least
	/// <see cref="FloorBytes"/> and at most <see cref="CapBytes"/>, and in a 32-bit process at most 1 GB. The estimate of <see cref="Bytes"/> counts the picture only; the scene and its acceleration
	/// structure are not in it, which is why a picture may use <see cref="Share"/> of this and not all of it.
	/// </summary>
	public static long Available()
	{
		long over = AvailableOverride;
		if (over > 0)
		{
			return over;
		}
		long total;
		long inUse;
#if NET7_0_OR_GREATER
		// the figures of the garbage collector are those of its last collection: a light one makes them current
		GC.Collect(0, GCCollectionMode.Forced, true);
		GCMemoryInfo info = GC.GetGCMemoryInfo();
		total = info.TotalAvailableMemoryBytes;
		inUse = info.MemoryLoadBytes;
#else
		total = 0;
		inUse = 0;
		if (!WindowsFreeMemory(out total, out inUse))
		{
			total = Environment.Is64BitProcess ? (8L << 30) : (1L << 30);
			inUse = 0;
		}
#endif
		return FromFigures(total, inUse, Environment.Is64BitProcess);
	}

	/// <summary>The free memory from the total the process may use and what is in use now: the difference, between <see cref="FloorBytes"/> and <see cref="CapBytes"/> (1 GB in a 32-bit process). Unknown figures (zero or negative) count as 8 GB total and nothing in use; more in use than the total is nothing free.</summary>
	public static long FromFigures(long totalBytes, long inUseBytes, bool is64Bit)
	{
		long total = totalBytes > 0 ? totalBytes : (8L << 30);
		long use = inUseBytes > 0 ? Math.Min(inUseBytes, total) : 0;
		long free = total - use;
		long cap = is64Bit ? CapBytes : (1L << 30);
		return Math.Max(Math.Min(FloorBytes, cap), Math.Min(free, cap));
	}

#if !NET7_0_OR_GREATER
	[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Auto)]
	private sealed class MemoryStatusEx
	{
		public uint Length = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(MemoryStatusEx));
		public uint MemoryLoad;
		public ulong TotalPhys;
		public ulong AvailPhys;
		public ulong TotalPageFile;
		public ulong AvailPageFile;
		public ulong TotalVirtual;
		public ulong AvailVirtual;
		public ulong AvailExtendedVirtual;
	}

	[System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto, SetLastError = true)]
	[return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
	private static extern bool GlobalMemoryStatusEx([System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] MemoryStatusEx buffer);

	private static bool WindowsFreeMemory(out long total, out long inUse)
	{
		total = 0;
		inUse = 0;
		try
		{
			MemoryStatusEx m = new MemoryStatusEx();
			if (!GlobalMemoryStatusEx(m))
			{
				return false;
			}
			total = (long)Math.Min(m.TotalPhys, (ulong)long.MaxValue);
			inUse = total - (long)Math.Min(m.AvailPhys, (ulong)long.MaxValue);
			return total > 0;
		}
		catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is System.Runtime.InteropServices.COMException)
		{
			return false;
		}
	}
#endif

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

	/// <summary>"640 Mo", "5,6 Go" for a French reader (the units of the French text of the product), "640 MB", "5.6 GB" otherwise.</summary>
	public static string Describe(long bytes, bool french)
	{
		string text = Describe(bytes);
		return french ? FrFormat.FromInvariantNumber(text.Substring(0, text.Length - 3)) + (text.EndsWith("GB", StringComparison.Ordinal) ? " Go" : " Mo") : text;
	}

	/// <summary>"640 MB", "5.6 GB".</summary>
	public static string Describe(long bytes)
	{
		double gb = bytes / 1e9;
		return gb >= 1.0 ? gb.ToString("0.#", CultureInfo.InvariantCulture) + " GB" : Math.Max(1.0, Math.Round(bytes / 1e6)).ToString("0", CultureInfo.InvariantCulture) + " MB";
	}
}
