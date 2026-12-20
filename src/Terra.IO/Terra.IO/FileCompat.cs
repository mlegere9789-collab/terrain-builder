using System.IO;
using Microsoft.Win32.SafeHandles;

namespace Terra.IO;

internal static class FileCompat
{
	public static SafeFileHandle OpenHandle(string path, FileMode mode, FileAccess access, FileShare share, FileOptions options)
	{
		return File.OpenHandle(path, mode, access, share, options, 0L);
	}
}
