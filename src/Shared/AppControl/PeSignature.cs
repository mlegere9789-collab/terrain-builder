using System;
using System.IO;

namespace Terra.AppControl
{
	/// <summary>What the header of a Windows program file says about its Authenticode signature.</summary>
	internal enum SignatureState
	{
		/// <summary>Not a readable Windows (PE) file.</summary>
		NotPe,

		/// <summary>A PE file with no certificate table: no Authenticode signature is attached.</summary>
		Unsigned,

		/// <summary>A PE file with a certificate table (an Authenticode signature block). This only says that a signature is attached. It does not say that the signature is valid, that the certificate chain is trusted, or that an App Control policy allows it: only the signing tool's verify step and the policy can tell.</summary>
		Signed
	}

	/// <summary>
	/// Reads the certificate-table entry of the PE header, so that a package and the plug-in itself can say honestly whether a file carries an Authenticode signature.
	/// It uses the base class library only, so it can run even when the other Terra assemblies could not be loaded. The same source file is compiled into the plug-in and into the package tools.
	/// </summary>
	internal static class PeSignature
	{
		private const int CertificateDirectory = 4;

		/// <summary>The state for the first bytes of a file (at least the PE headers) and the full length of the file.</summary>
		public static SignatureState Inspect(byte[] header, long fileLength)
		{
			if (header == null || header.Length < 0x40 || header[0] != (byte)'M' || header[1] != (byte)'Z')
			{
				return SignatureState.NotPe;
			}
			int lfanew = BitConverter.ToInt32(header, 0x3C);
			if (lfanew < 0x40 || lfanew > header.Length - 24)
			{
				return SignatureState.NotPe;
			}
			if (header[lfanew] != (byte)'P' || header[lfanew + 1] != (byte)'E' || header[lfanew + 2] != 0 || header[lfanew + 3] != 0)
			{
				return SignatureState.NotPe;
			}
			int optional = lfanew + 24;
			if (optional + 2 > header.Length)
			{
				return SignatureState.NotPe;
			}
			ushort magic = BitConverter.ToUInt16(header, optional);
			int dirStart;
			if (magic == 0x10B)
			{
				dirStart = optional + 96;
			}
			else if (magic == 0x20B)
			{
				dirStart = optional + 112;
			}
			else
			{
				return SignatureState.NotPe;
			}
			// the data directories follow the optional header's fixed fields; their count (NumberOfRvaAndSizes) is the last fixed field, 4 bytes before them
			if (dirStart > header.Length)
			{
				return SignatureState.NotPe;
			}
			uint count = BitConverter.ToUInt32(header, dirStart - 4);
			int entry = dirStart + CertificateDirectory * 8;
			if (count <= CertificateDirectory || entry + 8 > header.Length)
			{
				return SignatureState.Unsigned;
			}
			uint offset = BitConverter.ToUInt32(header, entry);
			uint size = BitConverter.ToUInt32(header, entry + 4);
			// the "address" of the certificate table is a file offset (not an RVA); a real table lies inside the file
			if (offset == 0 || size < 8 || (long)offset + size > fileLength)
			{
				return SignatureState.Unsigned;
			}
			return SignatureState.Signed;
		}

		public static SignatureState Inspect(byte[] wholeFile)
		{
			return wholeFile == null ? SignatureState.NotPe : Inspect(wholeFile, wholeFile.Length);
		}

		/// <summary>The state of a file on disk (reads only the first 4 KB). A file that cannot be read is NotPe.</summary>
		public static SignatureState InspectFile(string path)
		{
			try
			{
				using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				{
					byte[] head = new byte[(int)Math.Min(4096, fs.Length)];
					int read = 0;
					while (read < head.Length)
					{
						int n = fs.Read(head, read, head.Length - read);
						if (n <= 0)
						{
							break;
						}
						read += n;
					}
					if (read < head.Length)
					{
						Array.Resize(ref head, read);
					}
					return Inspect(head, fs.Length);
				}
			}
			catch (IOException)
			{
				return SignatureState.NotPe;
			}
			catch (UnauthorizedAccessException)
			{
				return SignatureState.NotPe;
			}
		}

		/// <summary>True for the files this project builds and that a policy would have to allow: Terra*.dll, TerrainBuilder*.dll/.rhp/.gha and the terra command-line tool. Third-party libraries (System.*, Microsoft.*, Polyfill and so on) are not ours to sign.</summary>
		public static bool IsTerraBinary(string fileName)
		{
			if (string.IsNullOrEmpty(fileName))
			{
				return false;
			}
			string name = Path.GetFileName(fileName);
			string ext = Path.GetExtension(name).ToLowerInvariant();
			if (ext != ".dll" && ext != ".rhp" && ext != ".gha" && ext != ".exe")
			{
				return false;
			}
			return name.StartsWith("Terra", StringComparison.OrdinalIgnoreCase) || name.StartsWith("TerrainBuilder", StringComparison.OrdinalIgnoreCase);
		}
	}
}
