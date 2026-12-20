using System.IO;
using Microsoft.Win32.SafeHandles;

namespace Terra.IO;

internal static class FileCompat
{
	public static SafeFileHandle OpenHandle(string path, FileMode mode, FileAccess access, FileShare share, FileOptions options)
	{
#if NETFRAMEWORK
		FileStream fileStream = new FileStream(path, mode, access, share, 1, options);
		Terra.Polyfills.RandomAccess.Register(fileStream.SafeFileHandle, fileStream);
		return fileStream.SafeFileHandle;
#else
		return File.OpenHandle(path, mode, access, share, options, 0L);
#endif
	}
}
