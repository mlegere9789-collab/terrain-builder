using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Install;
using Terra.Tests.Fix;
using Terra.Tests.FixN;
using Xunit;

namespace Terra.Tests.FixW;

/// <summary>
/// What the signature reader (scripts/signing/verify_authenticode.py) really checks, with three small test files that were signed with throwaway keys (tests/signing/fixtures, made by
/// tests/signing/make_fixtures.sh), and with the .NET Framework libraries that Microsoft signed. The wording of every message says what is checked and what is not.
/// </summary>
public sealed class FixWSigningTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-wsig-" + Guid.NewGuid().ToString("N").Substring(0, 8));

	public FixWSigningTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		WKit.Delete(_dir);
	}

	private static string Fixture(string name) => SourceTree.Path_("tests/signing/fixtures/" + name);

	private static (int code, string output) Verify(params string[] args) => FixWScriptTests.Run("python3", new[] { "-I", SourceTree.Path_("scripts/signing/verify_authenticode.py") }.Concat(args));

	[Py3Fact]
	public void ASignatureWithACertificateChain_IsReadBack_SignerChainAndCalculation()
	{
		var r = Verify("--details", Fixture("signed_chain.dll"));
		Assert.True(r.code == 0, r.output);
		Assert.Contains("signature block OK (sha256 digest matches the file, NOT timestamped)", r.output);
		Assert.Contains("signer: CN=Terra throwaway publisher (test only), O=Not a real publisher", r.output);
		Assert.Contains("certificates in the block: 2; chain read: CN=Terra throwaway publisher (test only), O=Not a real publisher -> CN=Terra throwaway intermediate CA (test only)", r.output);
		Assert.Contains("whose issuer (CN=Terra throwaway root CA (test only, trusted by nobody)) is not in the block", r.output);
		Assert.Contains("signature calculation verified with the signer's public key (sha256, RSA)", r.output);
		Assert.Contains("Windows builds the rest from its own store, and trusts the signature only if that ends at a root it trusts (not checked here)", r.output);
		var ts = Verify("--require-timestamp", "--details", Fixture("signed_chain_timestamped.dll"));
		Assert.True(ts.code == 0, ts.output);
		Assert.Contains("timestamped", ts.output);
		var notTs = Verify("--require-timestamp", Fixture("signed_chain.dll"));
		Assert.Equal(1, notTs.code);
		Assert.Contains("no timestamp", notTs.output);
	}

	[Py3Fact]
	public void ASelfSignedSignature_HasNoCertificateInItsBlock_AndTheOutputSaysThatItIsNotTheSamePromise()
	{
		var r = Verify("--details", Fixture("signed_selfsigned.dll"));
		Assert.Equal(0, r.code);
		Assert.Contains("details not read: no certificate came with the signature", r.output);
		Assert.DoesNotContain("signature calculation verified", r.output);
	}

	private string Mutated(string fixture, Action<byte[]> edit)
	{
		byte[] data = File.ReadAllBytes(Fixture(fixture));
		edit(data);
		string path = Path.Combine(_dir, Guid.NewGuid().ToString("N").Substring(0, 6) + ".dll");
		File.WriteAllBytes(path, data);
		return path;
	}

	private static int IndexOf(byte[] data, byte[] pattern, int start)
	{
		for (int i = start; i + pattern.Length <= data.Length; i++)
		{
			int k = 0;
			while (k < pattern.Length && data[i + k] == pattern[k]) k++;
			if (k == pattern.Length) return i;
		}
		return -1;
	}

	[Py3Fact]
	public void AChangedSignatureValue_ACertificateThatDoesNotBelong_AndAChangedFile_AreEachRefusedForTheirOwnReason()
	{
		// the RSA signature of the signer (2048 bits: OCTET STRING 04 82 01 00) after the signed attributes
		string badSig = Mutated("signed_chain.dll", d =>
		{
			int at = IndexOf(d, new byte[] { 0x04, 0x82, 0x01, 0x00 }, d.Length / 2);
			Assert.True(at > 0);
			d[at + 30] ^= 0x01;
		});
		var a = Verify(badSig);
		Assert.Equal(1, a.code);
		Assert.Contains("does not verify with the public key of the signer's certificate", a.output);
		// a byte inside the intermediate certificate's signature: the chain does not belong together (the first certificate's signature value is a BIT STRING 03 82 01 01 00)
		string badChain = Mutated("signed_chain.dll", d =>
		{
			// the signature value of the signer's own certificate follows its subject name (its to-be-signed part comes first in a certificate)
			int name = IndexOf(d, System.Text.Encoding.ASCII.GetBytes("Terra throwaway publisher"), 0);
			Assert.True(name > 0);
			int at = IndexOf(d, new byte[] { 0x03, 0x82, 0x01, 0x01, 0x00 }, name);
			Assert.True(at > 0);
			d[at + 40] ^= 0x01;
		});
		var b = Verify(badChain);
		Assert.Equal(1, b.code);
		Assert.Contains("is not signed by", b.output);
		// a changed byte of the program itself
		string badFile = Mutated("signed_chain.dll", d => d[400] ^= 0x01);
		var c = Verify(badFile);
		Assert.Equal(1, c.code);
		Assert.Contains("the file was changed after it was signed", c.output);
	}

	[Py3Fact]
	public void AnExpiredCertificateWithoutATimestampFails_WithOneItPasses_AndOneNotYetValidFails()
	{
		long future = new DateTimeOffset(2060, 1, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
		long past = new DateTimeOffset(2001, 1, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
		var expired = Verify("--now", future.ToString(), Fixture("signed_chain.dll"));
		Assert.Equal(1, expired.code);
		Assert.Contains("expired", expired.output);
		Assert.Contains("no timestamp", expired.output);
		var stamped = Verify("--now", future.ToString(), "--details", Fixture("signed_chain_timestamped.dll"));
		Assert.True(stamped.code == 0, stamped.output);
		Assert.Contains("today is outside; the timestamp's time is not read here", stamped.output);
		var early = Verify("--now", past.ToString(), Fixture("signed_chain.dll"));
		Assert.Equal(1, early.code);
		Assert.Contains("not valid yet", early.output);
	}

	[Net48BuiltFact]
	public void TheNet48LibrariesThatMicrosoftSigned_AreReadWithoutAnyError_ByTheSameCode()
	{
		string folder = SourceTree.Path_("src/Terra.Plugin/bin/Release/net48");
		var files = PackageContents.Net48Support.Select(n => Path.Combine(folder, n + ".dll")).Where(File.Exists).ToList();
		Assert.Equal(PackageContents.Net48Support.Length, files.Count);
		foreach (string f in files)
		{
			var r = Verify("--details", f);
			Assert.True(r.code == 0, f + ": " + r.output);
			Assert.Contains("signer: O=Microsoft Corporation", r.output);
			Assert.Contains("signature calculation verified with the signer's public key", r.output);
		}
	}

	[Fact]
	public void TheWordsOfTheScriptsAndTheGuide_SayWhatIsReadBackAndWhatIsNot()
	{
		string sh = SourceTree.Read("scripts/sign_binaries.sh");
		Assert.DoesNotContain("each passed its verify step", sh);
		Assert.Contains("reading each one back showed a signature block that belongs to its content", sh);
		Assert.Contains("NOT a check that Windows trusts it", sh);
		Assert.Contains("NOT checked here: whether Windows trusts the certificate, revocation", sh);
		string py = SourceTree.Read("scripts/signing/verify_authenticode.py");
		Assert.Contains("What it does NOT check, and says so in its output", py);
		string doc = SourceTree.Read("docs/SIGNING_SETUP.md").Replace('\u00a0', ' ');
		Assert.DoesNotContain("each passed its verify step", doc);
		Assert.Contains("What it does not check:** that Windows trusts the certificate", doc);
		Assert.Contains("(its validity and your policy's trust are not checked here)", doc);
		Assert.Contains("Ce qu'elle ne vérifie pas :", doc);
		// the package check says the same thing about P13
		Assert.Contains("its validity and your policy's trust are not checked here", SourceTree.Read("src/Terra.Install/PackageSigning.cs"));
	}
}

/// <summary>A fact that needs the net48 build of the plug-in (the ten Microsoft libraries sit next to it) and Python 3: skipped with the reason otherwise.</summary>
public sealed class Net48BuiltFactAttribute : FactAttribute
{
	public Net48BuiltFactAttribute()
	{
		string folder = SourceTree.Path_("src/Terra.Plugin/bin/Release/net48");
		if (!PackageContents.Net48Support.All(n => File.Exists(Path.Combine(folder, n + ".dll"))))
		{
			Skip = "skipped: the net48 build of the plug-in is not in src/Terra.Plugin/bin/Release/net48 (build the solution first)";
		}
		else if (RefPyEnv.Run("python3", new[] { "--version" }, 20).code != 0)
		{
			Skip = "skipped: python3 is needed";
		}
	}
}
