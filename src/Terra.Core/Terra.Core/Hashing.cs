using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Terra.Core;

public static class Hashing
{
	public static string Sha256File(string path, Action<double>? progress = null)
	{
		using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
		using IncrementalHash incrementalHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		byte[] array = new byte[1048576];
		long num = 0L;
		long num2 = Math.Max(1L, fileStream.Length);
		int num3;
		while ((num3 = fileStream.Read(array, 0, array.Length)) > 0)
		{
			Cancel.Poll();
			incrementalHash.AppendData(array, 0, num3);
			num += num3;
			progress?.Invoke((double)num / (double)num2);
		}
		return Compat.ToHexString(incrementalHash.GetHashAndReset()).ToLowerInvariant();
	}

	public static string GeometryHash(ReadOnlySpan<double> vertices, ReadOnlySpan<int> triangles)
	{
		using IncrementalHash incrementalHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		incrementalHash.AppendData(MemoryMarshal.AsBytes(vertices));
		incrementalHash.AppendData(MemoryMarshal.AsBytes(triangles));
		return Compat.ToHexString(incrementalHash.GetHashAndReset()).ToLowerInvariant();
	}
}
