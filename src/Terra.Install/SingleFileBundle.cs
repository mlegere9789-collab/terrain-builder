using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Terra.Install;

/// <summary>What a .NET single-file program (such as terra.exe) holds inside itself, read from its bundle manifest (QC-6 m-8).</summary>
public sealed class BundleInfo
{
	public int FormatMajor { get; set; }

	public int Assemblies { get; set; }

	/// <summary>The file names of the managed assemblies the bundle holds (for example <c>System.Private.CoreLib.dll</c>, <c>Terra.Core.dll</c>).</summary>
	public List<string> AssemblyNames { get; } = new List<string>();

	/// <summary>Entries of kind "native binary": the only entries the host would write to disk (under %TEMP%\.net\ or DOTNET_BUNDLE_EXTRACT_BASE_DIR) when the program was built with IncludeNativeLibrariesForSelfExtract.</summary>
	public List<string> NativeBinaries { get; } = new List<string>();

	public int Other { get; set; }

	/// <summary>Entries stored compressed (EnableCompressionInSingleFile): the host decompresses them into memory.</summary>
	public int Compressed { get; set; }
}

/// <summary>
/// Reads the manifest of a .NET single-file bundle (format 6, .NET 6 to 8): a 32-byte signature that the bundler patches into the host, with the offset of the manifest in the 8 bytes before it; the manifest lists every file
/// with its kind (assembly, native binary, deps.json, runtimeconfig.json, symbols), its size and its compressed size. Nothing is run and nothing is extracted.
/// </summary>
public static class SingleFileBundle
{
	private static readonly byte[] Signature =
	{
		0x8b, 0x12, 0x02, 0xb9, 0x6a, 0x61, 0x20, 0x38, 0x72, 0x7b, 0x93, 0x02, 0x14, 0xd7, 0xa0, 0x32,
		0x13, 0xf5, 0xb9, 0xe6, 0xef, 0xae, 0x33, 0x18, 0xee, 0x3b, 0x2d, 0xce, 0x24, 0xb3, 0x6a, 0xae
	};

	/// <summary>The bundle of the file, or null when the file is not a single-file program or its manifest has a format that is not understood.</summary>
	public static BundleInfo Read(string path)
	{
		long sigAt = FindSignature(path);
		if (sigAt < 8)
		{
			return null;
		}
		using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
		using (BinaryReader r = new BinaryReader(fs, Encoding.UTF8))
		{
			fs.Position = sigAt - 8;
			long header = r.ReadInt64();
			if (header <= 0 || header >= fs.Length)
			{
				return null;
			}
			fs.Position = header;
			uint major = r.ReadUInt32();
			r.ReadUInt32();
			int count = r.ReadInt32();
			if (major < 6 || major > 10 || count < 0 || count > 100000)
			{
				return null;
			}
			ReadString(r);
			r.ReadInt64();
			r.ReadInt64();
			r.ReadInt64();
			r.ReadInt64();
			r.ReadUInt64();
			BundleInfo info = new BundleInfo { FormatMajor = (int)major };
			for (int i = 0; i < count; i++)
			{
				r.ReadInt64();
				r.ReadInt64();
				long compressed = r.ReadInt64();
				byte type = r.ReadByte();
				string name = ReadString(r);
				if (compressed > 0)
				{
					info.Compressed++;
				}
				switch (type)
				{
				case 1:
					info.Assemblies++;
					info.AssemblyNames.Add(name);
					break;
				case 2:
					info.NativeBinaries.Add(name);
					break;
				default:
					info.Other++;
					break;
				}
			}
			return info;
		}
	}

	private static string ReadString(BinaryReader r)
	{
		int length = 0;
		int shift = 0;
		while (true)
		{
			byte b = r.ReadByte();
			length |= (b & 0x7f) << shift;
			shift += 7;
			if ((b & 0x80) == 0)
			{
				break;
			}
			if (shift > 28)
			{
				throw new InvalidDataException("bad length in the bundle manifest");
			}
		}
		return Encoding.UTF8.GetString(r.ReadBytes(length));
	}

	/// <summary>The position of the last occurrence of the bundle signature, or -1 (read in blocks; the whole file is never held in memory).</summary>
	private static long FindSignature(string path)
	{
		const int Block = 1 << 20;
		long found = -1;
		using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
		{
			byte[] buffer = new byte[Block + Signature.Length];
			long baseOffset = 0;
			int carry = 0;
			while (true)
			{
				int got = fs.Read(buffer, carry, Block);
				if (got <= 0)
				{
					break;
				}
				int total = carry + got;
				for (int i = 0; i + Signature.Length <= total; i++)
				{
					if (buffer[i] != Signature[0])
					{
						continue;
					}
					int k = 1;
					while (k < Signature.Length && buffer[i + k] == Signature[k])
					{
						k++;
					}
					if (k == Signature.Length)
					{
						found = baseOffset + i;
					}
				}
				carry = Math.Min(Signature.Length - 1, total);
				Array.Copy(buffer, total - carry, buffer, 0, carry);
				baseOffset += total - carry;
			}
		}
		return found;
	}
}
