using System.IO;
using System.Linq;
using System.Text;
using Terra.Install;
using Xunit;

namespace Terra.Tests.FixK;

/// <summary>QC-6 m-8: what a single-file program extracts at start-up is read from its bundle manifest, so the statement of docs/APP_CONTROL.md section 6 is checked against the file that ships.</summary>
public sealed class SingleFileBundleTests
{
	private static readonly byte[] Signature =
	{
		0x8b, 0x12, 0x02, 0xb9, 0x6a, 0x61, 0x20, 0x38, 0x72, 0x7b, 0x93, 0x02, 0x14, 0xd7, 0xa0, 0x32,
		0x13, 0xf5, 0xb9, 0xe6, 0xef, 0xae, 0x33, 0x18, 0xee, 0x3b, 0x2d, 0xce, 0x24, 0xb3, 0x6a, 0xae
	};

	/// <summary>A file with a host stub, the offset and the signature the bundler patches in, some payload and a version-6 manifest holding the given entries (type, name, compressed).</summary>
	private static string Make(string dir, params (byte Type, string Name, bool Compressed)[] entries)
	{
		string path = Path.Combine(dir, "prog.exe");
		using (FileStream fs = new FileStream(path, FileMode.Create))
		using (BinaryWriter w = new BinaryWriter(fs, Encoding.UTF8))
		{
			w.Write(new byte[] { (byte)'M', (byte)'Z' });
			w.Write(new byte[3_000_000]);                // the host stub, longer than one read block
			long offsetAt = fs.Position;
			w.Write(0L);                                 // the header offset, patched below
			w.Write(Signature);
			w.Write(new byte[5000]);                     // the files of the bundle
			long header = fs.Position;
			w.Write(6u);
			w.Write(0u);
			w.Write(entries.Length);
			WriteString(w, "BundleIdForTest=");
			w.Write(0L); w.Write(0L); w.Write(0L); w.Write(0L);
			w.Write(0UL);
			foreach (var e in entries)
			{
				w.Write(100L);
				w.Write(1000L);
				w.Write(e.Compressed ? 500L : 0L);
				w.Write(e.Type);
				WriteString(w, e.Name);
			}
			fs.Position = offsetAt;
			w.Write(header);
		}
		return path;
	}

	private static void WriteString(BinaryWriter w, string s)
	{
		byte[] b = Encoding.UTF8.GetBytes(s);
		w.Write((byte)b.Length);
		w.Write(b);
	}

	[Fact]
	public void TheManifestIsReadAndTheKindsOfFilesAreCounted()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-bundle-" + System.Guid.NewGuid().ToString("N").Substring(0, 8));
		Directory.CreateDirectory(dir);
		try
		{
			string path = Make(dir, (1, "Terra.Core.dll", true), (1, "System.Runtime.dll", true), (1, "Terra.Cli.dll", false), (3, "terra.deps.json", false), (4, "terra.runtimeconfig.json", false));
			BundleInfo info = SingleFileBundle.Read(path);
			Assert.NotNull(info);
			Assert.Equal(3, info.Assemblies);
			Assert.Empty(info.NativeBinaries);
			Assert.Equal(2, info.Other);
			Assert.Equal(2, info.Compressed);
			string withNative = Make(dir, (1, "Terra.Core.dll", true), (2, "clrjit.dll", false));
			BundleInfo n = SingleFileBundle.Read(withNative);
			Assert.Equal(new[] { "clrjit.dll" }, n.NativeBinaries.ToArray());
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void AFileThatIsNotASingleFileProgramHasNoBundle()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-bundle-" + System.Guid.NewGuid().ToString("N").Substring(0, 8));
		Directory.CreateDirectory(dir);
		try
		{
			string path = Path.Combine(dir, "plain.exe");
			File.WriteAllBytes(path, new byte[] { (byte)'M', (byte)'Z', 1, 2, 3, 4 });
			Assert.Null(SingleFileBundle.Read(path));
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheOfflineFolderCheckReportsWhatTheProgramExtractsAndRefusesANativeBinary()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-bundle-" + System.Guid.NewGuid().ToString("N").Substring(0, 8));
		Directory.CreateDirectory(dir);
		try
		{
			// the same checker the package script runs: terra.exe with only managed assemblies is a note, one with a native binary is an error
			Directory.CreateDirectory(Path.Combine(dir, "good"));
			Directory.CreateDirectory(Path.Combine(dir, "bad"));
			File.Move(Make(Path.Combine(dir, "good"), (1, "Terra.Core.dll", true), (4, "terra.runtimeconfig.json", false)), Path.Combine(dir, "good", "terra.exe"));
			File.Move(Make(Path.Combine(dir, "bad"), (1, "Terra.Core.dll", true), (2, "clrjit.dll", false)), Path.Combine(dir, "bad", "terra.exe"));
			var good = OfflineFolderChecker.Check(Path.Combine(dir, "good"), new string[0], requireExe: true);
			var bad = OfflineFolderChecker.Check(Path.Combine(dir, "bad"), new string[0], requireExe: true);
			Assert.Contains(good, f => f.Code == "F10" && !f.Error && f.Text.Contains("nothing is extracted"));
			Assert.DoesNotContain(good, f => f.Code == "F11");
			Assert.Contains(bad, f => f.Code == "F11" && f.Error && f.Text.Contains("clrjit.dll"));
		}
		finally { Directory.Delete(dir, true); }
	}
}
