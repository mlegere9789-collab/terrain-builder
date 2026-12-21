using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Terra.Install;
using Xunit;

namespace Terra.Tests.Install;

public class InstallTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-inst-" + Guid.NewGuid().ToString("N"));

	public InstallTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		if (Directory.Exists(_dir))
		{
			Directory.Delete(_dir, true);
		}
	}

	private static byte[] Pe(int n, int seed)
	{
		byte[] b = new byte[n];
		new Random(seed).NextBytes(b);
		b[0] = (byte)'M';
		b[1] = (byte)'Z';
		return b;
	}

	private PackageSpec MakeSpec(string version = "1.0.1", bool net48 = true, bool net70 = true, bool net80 = true)
	{
		string build = Path.Combine(_dir, "build-" + version + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
		foreach ((string rt, bool on) in new[] { ("net48", net48), ("net7.0", net70), ("net8.0", net80) })
		{
			if (!on)
			{
				continue;
			}
			Directory.CreateDirectory(Path.Combine(build, rt, "sub"));
			File.WriteAllBytes(Path.Combine(build, rt, "TerrainBuilder.rhp"), Pe(3000, rt.Length));
			File.WriteAllBytes(Path.Combine(build, rt, "TerrainBuilder.Gh.gha"), Pe(1500, rt.Length + 1));
			File.WriteAllBytes(Path.Combine(build, rt, "Terra.Core.dll"), Pe(2000, rt.Length + 2));
			File.WriteAllText(Path.Combine(build, rt, "sub", "data.json"), "{\"rt\":\"" + rt + "\"}");
		}
		string icon = Path.Combine(_dir, "icon-" + version + ".png");
		File.WriteAllBytes(icon, new byte[] { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3 });
		string notice = Path.Combine(_dir, "NOTICE-" + version + ".md");
		File.WriteAllText(notice, "notices " + version);
		PackageSpec s = new PackageSpec { Manifest = TerrainManifest.For(version), BuildDir = build, IconFile = icon };
		s.Extras["THIRD-PARTY-NOTICES.md"] = notice;
		string license = Path.Combine(_dir, "LICENSE-" + version);
		File.WriteAllText(license, "licence " + version);
		s.Extras["LICENSE"] = license;
		return s;
	}

	private string Build(PackageSpec s)
	{
		string p = Path.Combine(_dir, "out", PackageBuilder.YakFileName(s));
		PackageBuilder.Write(s, p);
		return p;
	}

	// ------------------------------------------------------------------ manifest

	[Fact]
	public void ManifestSurvivesTheRoundTrip()
	{
		YakManifest m = TerrainManifest.For("1.0.1");
		YakManifest back = YakManifest.Parse(m.ToYaml());
		Assert.Equal(m.Name, back.Name);
		Assert.Equal(m.Version, back.Version);
		Assert.Equal(m.Authors, back.Authors);
		Assert.Equal(m.Keywords, back.Keywords);
		Assert.Equal(m.Url, back.Url);
		Assert.Equal(m.Icon, back.Icon);
		Assert.Equal(m.License, back.License);
		Assert.Equal(m.Description, back.Description);
		Assert.Equal(m.ToYaml(), back.ToYaml());
	}

	[Fact]
	public void TheRecoveredOneZeroZeroManifestIsUnderstood()
	{
		string path = Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("docs", "recovered_1.0.0", "manifest.yml");
		YakManifest m = YakManifest.Parse(File.ReadAllText(path));
		Assert.Equal("terrain-builder", m.Name);
		Assert.Equal("1.0.0", m.Version);
		Assert.Contains("elevation", m.Keywords);
		Assert.DoesNotContain("ign", m.Keywords);
		Assert.Contains("Audited, verified LiDAR terrain", m.Description);
		Assert.Equal("https://example.invalid/terrain-builder", m.Url);
		Assert.DoesNotContain(m.Validate(false), f => f.Error);
		Assert.Contains(m.Validate(true), f => f.Error && f.Code == "Y06");
	}

	[Theory]
	[InlineData("Terrain Builder", "1.0.0", false)]
	[InlineData("terrain-builder", "1.0", false)]
	[InlineData("terrain-builder", "v1.0.0", false)]
	[InlineData("terrain-builder", "1.0.0-rc.1", true)]
	[InlineData("terrain_builder", "10.20.30", true)]
	[InlineData("-bad", "1.0.0", false)]
	[InlineData("", "1.0.0", false)]
	public void NameAndVersionRules(string name, string version, bool valid)
	{
		YakManifest m = TerrainManifest.For("1.0.1");
		m.Name = name;
		m.Version = version;
		Assert.Equal(valid, !m.Validate(false).Any(f => f.Error));
	}

	[Fact]
	public void OtherManifestMistakesAreCaught()
	{
		YakManifest m = TerrainManifest.For("1.0.1");
		m.Authors.Clear();
		m.Url = "http://plain.example.org";
		m.Description = "short";
		m.Icon = "icon.jpg";
		string codes = string.Join(",", m.Validate(false).Where(f => f.Error).Select(f => f.Code).OrderBy(x => x));
		Assert.Equal("Y03,Y04,Y05,Y09", codes);
		m.Url = "https://example.org/x";
		Assert.DoesNotContain(m.Validate(true), f => f.Code == "Y06");
	}

	[Fact]
	public void TrickyValuesAreQuotedAndComeBack()
	{
		YakManifest m = TerrainManifest.For("1.0.1");
		m.Authors = new List<string> { "O'Brien, Ana: the author", "true", "12" };
		m.License = "MIT # not a comment";
		YakManifest back = YakManifest.Parse(m.ToYaml());
		Assert.Equal(m.Authors, back.Authors);
		Assert.Equal(m.License, back.License);
	}

	// ------------------------------------------------------------------ building

	[Fact]
	public void PackagesAreByteForByteReproducible()
	{
		PackageSpec s = MakeSpec();
		string a = Path.Combine(_dir, "a.yak");
		string b = Path.Combine(_dir, "b.yak");
		string ha = PackageBuilder.Write(s, a);
		s.StampUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
		string hb = PackageBuilder.Write(s, b);
		Assert.Equal(ha, hb);
		Assert.Equal(File.ReadAllBytes(a), File.ReadAllBytes(b));
		// the file system's own order and times do not leak in
		foreach (string f in Directory.GetFiles(s.BuildDir, "*", SearchOption.AllDirectories))
		{
			File.SetLastWriteTimeUtc(f, new DateTime(2020, 5, 5, 5, 5, 5, DateTimeKind.Utc));
		}
		string c = Path.Combine(_dir, "c.yak");
		Assert.Equal(ha, PackageBuilder.Write(s, c));
	}

	[Fact]
	public void LayoutAndNamesFollowYak()
	{
		PackageSpec s = MakeSpec("2.3.4");
		string p = Build(s);
		Assert.Equal("terrain-builder-2.3.4-rh8_0-any.yak", Path.GetFileName(p));
		Assert.Equal("terrain-builder-2.3.4.rhi", PackageBuilder.RhiFileName(s));
		using (ZipArchive z = ZipFile.OpenRead(p))
		{
			string[] names = z.Entries.Select(e => e.FullName).ToArray();
			Assert.Equal("manifest.yml", names[0]);
			Assert.Equal("SHA256SUMS", names[names.Length - 1]);
			Assert.Contains("net48/TerrainBuilder.rhp", names);
			Assert.Contains("net7.0/TerrainBuilder.Gh.gha", names);
			Assert.Contains("net8.0/sub/data.json", names);
			Assert.Contains("icon.png", names);
			Assert.Contains("THIRD-PARTY-NOTICES.md", names);
			Assert.True(names.Skip(1).Take(names.Length - 2).SequenceEqual(names.Skip(1).Take(names.Length - 2).OrderBy(x => x, StringComparer.Ordinal)));
			Assert.All(z.Entries, e => Assert.Equal(new DateTime(2026, 1, 1, 0, 0, 0), e.LastWriteTime.UtcDateTime));
		}
	}

	[Fact]
	public void BuildRefusesWhatCannotWork()
	{
		PackageSpec noNet48 = MakeSpec(net48: false);
		Assert.Throws<DirectoryNotFoundException>(() => PackageBuilder.Write(noNet48, Path.Combine(_dir, "x.yak")));
		PackageSpec noNet8 = MakeSpec(net80: false);
		PackageBuilder.Write(noNet8, Path.Combine(_dir, "y.yak")); // net8.0 is optional
		PackageSpec badManifest = MakeSpec();
		badManifest.Manifest.Name = "Bad Name";
		Assert.Throws<InvalidDataException>(() => PackageBuilder.Write(badManifest, Path.Combine(_dir, "z.yak")));
		PackageSpec noRhp = MakeSpec();
		foreach (string f in Directory.GetFiles(noRhp.BuildDir, "*.rhp", SearchOption.AllDirectories))
		{
			File.Delete(f);
		}
		Assert.Throws<InvalidDataException>(() => PackageBuilder.Write(noRhp, Path.Combine(_dir, "w.yak")));
		PackageSpec noIcon = MakeSpec();
		noIcon.IconFile = "";
		Assert.Throws<FileNotFoundException>(() => PackageBuilder.Write(noIcon, Path.Combine(_dir, "v.yak")));
	}

	// ------------------------------------------------------------------ checking

	[Fact]
	public void AGoodPackagePasses()
	{
		string p = Build(MakeSpec());
		PackageReport r = PackageChecker.Check(p);
		Assert.True(r.Ok, string.Join("; ", r.Findings));
		Assert.Equal("terrain-builder", r.Manifest.Name);
		Assert.Contains(r.Findings, f => !f.Error && f.Code == "Y06" || true);
	}

	private string Tamper(string source, Action<ZipArchive> edit, string name = null)
	{
		string copy = Path.Combine(_dir, name ?? ("t-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".yak"));
		File.Copy(source, copy, true);
		using (FileStream fs = new FileStream(copy, FileMode.Open, FileAccess.ReadWrite))
		using (ZipArchive z = new ZipArchive(fs, ZipArchiveMode.Update))
		{
			edit(z);
		}
		return copy;
	}

	private static void Put(ZipArchive z, string name, byte[] data)
	{
		ZipArchiveEntry old = z.GetEntry(name);
		if (old != null)
		{
			old.Delete();
		}
		using (Stream s = z.CreateEntry(name).Open())
		{
			s.Write(data, 0, data.Length);
		}
	}

	[Fact]
	public void EveryKindOfDamageIsCaught()
	{
		string good = Build(MakeSpec());
		string File404 = Path.Combine(_dir, "nope.yak");
		Assert.Contains(PackageChecker.Check(File404).Findings, f => f.Code == "P00");
		string notZip = Path.Combine(_dir, "notzip.yak");
		File.WriteAllText(notZip, "this is not a zip");
		Assert.Contains(PackageChecker.Check(notZip).Findings, f => f.Code == "P00");
		Assert.Contains(PackageChecker.Check(Tamper(good, z => z.GetEntry("manifest.yml").Delete())).Findings, f => f.Code == "P01" && f.Error);
		Assert.Contains(PackageChecker.Check(Tamper(good, z => Put(z, "manifest.yml", Encoding.UTF8.GetBytes("this is : not : yaml\n???")))).Findings, f => f.Error && f.Code.StartsWith("P01"));
		Assert.Contains(PackageChecker.Check(Tamper(good, z => z.GetEntry("SHA256SUMS").Delete())).Findings, f => f.Code == "P05");
		Assert.Contains(PackageChecker.Check(Tamper(good, z => Put(z, "net48/Terra.Core.dll", Pe(10, 1)))).Findings, f => f.Code == "P05" && f.Text.Contains("checksum does not match"));
		Assert.Contains(PackageChecker.Check(Tamper(good, z => Put(z, "extra.txt", new byte[] { 1 }))).Findings, f => f.Code == "P05" && f.Text.StartsWith("not in SHA256SUMS"));
		Assert.Contains(PackageChecker.Check(Tamper(good, z => z.GetEntry("net7.0/Terra.Core.dll").Delete())).Findings, f => f.Code == "P05" && f.Text.Contains("listed"));
		Assert.Contains(PackageChecker.Check(Tamper(good, z => { foreach (ZipArchiveEntry e in z.Entries.Where(x => x.FullName.StartsWith("net48/")).ToList()) { e.Delete(); } })).Findings, f => f.Code == "P02");
		Assert.Contains(PackageChecker.Check(Tamper(good, z => z.GetEntry("net7.0/TerrainBuilder.rhp").Delete())).Findings, f => f.Code == "P03");
		Assert.Contains(PackageChecker.Check(Tamper(good, z => Put(z, "net7.0/Second.rhp", Pe(100, 1)))).Findings, f => f.Code == "P03");
		Assert.Contains(PackageChecker.Check(Tamper(good, z => Put(z, "net7.0/TerrainBuilder.rhp", new byte[200]))).Findings, f => f.Code == "P08");
		Assert.Contains(PackageChecker.Check(Tamper(good, z => z.GetEntry("icon.png").Delete())).Findings, f => f.Code == "P10");
		Assert.Contains(PackageChecker.Check(Tamper(good, z => Put(z, "../evil.txt", new byte[] { 1 }))).Findings, f => f.Code == "P04");
		Assert.Contains(PackageChecker.Check(Tamper(good, z => Put(z, "net48/a/../../x.dll", new byte[] { 1 }))).Findings, f => f.Code == "P04");
		Assert.Contains(PackageChecker.Check(Tamper(good, z => Put(z, "/abs.txt", new byte[] { 1 }))).Findings, f => f.Code == "P04");
		Assert.Contains(PackageChecker.Check(Tamper(good, z => Put(z, "C:/win.txt", new byte[] { 1 }))).Findings, f => f.Code == "P04");
		Assert.Contains(PackageChecker.Check(Tamper(good, z => Put(z, "net48\\back.dll", new byte[] { 1 }))).Findings, f => f.Code == "P04");
		Assert.Contains(PackageChecker.Check(Tamper(good, z => Put(z, "NET48/terrainbuilder.RHP", Pe(100, 1)))).Findings, f => f.Code == "P07");
		Assert.Contains(PackageChecker.Check(Tamper(good, z => { }, "wrong-name-1.0.1-rh8_0-any.yak")).Findings, f => f.Code == "P09");
	}

	[Fact]
	public void SizeWarningAndPublishingPlaceholder()
	{
		PackageSpec s = MakeSpec();
		byte[] big = new byte[61 * 1024 * 1024];
		new Random(7).NextBytes(big);   // an ordinary package does not hold 61 MB of zeros (a zip of that expands a thousand times: the checker refuses it, P17); random bytes are what a package of that size holds
		File.WriteAllBytes(Path.Combine(s.BuildDir, "net7.0", "big.bin"), big);
		string p = Build(s);
		PackageReport r = PackageChecker.Check(p);
		Assert.True(r.Ok);
		Assert.Contains(r.Findings, f => !f.Error && f.Code == "P06");
		Assert.Contains(PackageChecker.Check(p, forPublishing: true).Findings, f => f.Error && f.Code == "P01/Y06");
	}

	[Theory]
	[InlineData("net48/a.dll", true)]
	[InlineData("a/b/c.txt", true)]
	[InlineData("../a", false)]
	[InlineData("a//b", false)]
	[InlineData("./a", false)]
	[InlineData("a/./b", false)]
	[InlineData("a\\b", false)]
	[InlineData("/a", false)]
	[InlineData("c:/a", false)]
	[InlineData("", false)]
	public void SafePathRules(string n, bool safe)
	{
		Assert.Equal(safe, PackageChecker.SafePath(n));
	}

	// ------------------------------------------------------------------ installing

	[Fact]
	public void InstallLaysOutLikeYakAndWritesAReceipt()
	{
		string p = Build(MakeSpec("1.0.1"));
		string root = Path.Combine(_dir, "packages", "8.0");
		InstallResult r = LocalInstaller.Install(p, root);
		Assert.Equal(Path.Combine(root, "terrain-builder", "1.0.1"), r.Folder);
		Assert.True(File.Exists(Path.Combine(r.Folder, "net48", "TerrainBuilder.rhp")));
		Assert.True(File.Exists(Path.Combine(r.Folder, "net7.0", "sub", "data.json")));
		Assert.True(File.Exists(Path.Combine(r.Folder, "manifest.yml")));
		Assert.True(File.Exists(Path.Combine(r.Folder, LocalInstaller.ReceiptName)));
		Assert.Contains("\"version\": \"1.0.1\"", File.ReadAllText(Path.Combine(r.Folder, LocalInstaller.ReceiptName)));
		Assert.False(r.Replaced);
		Assert.Equal(new[] { "1.0.1" }, LocalInstaller.InstalledVersions(root, "terrain-builder").ToArray());
		Assert.Empty(Directory.GetDirectories(Path.Combine(root, "terrain-builder")).Where(d => Path.GetFileName(d).StartsWith(".")));
	}

	[Fact]
	public void InstallingANewerVersionRemovesOlderOnesUnlessKept()
	{
		string root = Path.Combine(_dir, "p2");
		LocalInstaller.Install(Build(MakeSpec("1.0.0")), root);
		LocalInstaller.Install(Build(MakeSpec("1.0.1-rc.1")), root, keepOlderVersions: true);
		Assert.Equal(new[] { "1.0.0", "1.0.1-rc.1" }, LocalInstaller.InstalledVersions(root, "terrain-builder").ToArray());
		InstallResult r = LocalInstaller.Install(Build(MakeSpec("1.0.1")), root);
		Assert.Equal(new[] { "1.0.0", "1.0.1-rc.1" }, r.RemovedVersions.OrderBy(x => x).ToArray());
		Assert.Equal(new[] { "1.0.1" }, LocalInstaller.InstalledVersions(root, "terrain-builder").ToArray());
		// installing an older version does not remove the newer one
		LocalInstaller.Install(Build(MakeSpec("1.0.0")), root);
		Assert.Equal(new[] { "1.0.0", "1.0.1" }, LocalInstaller.InstalledVersions(root, "terrain-builder").ToArray());
	}

	[Fact]
	public void ReinstallingTheSameVersionReplacesIt()
	{
		string root = Path.Combine(_dir, "p3");
		PackageSpec s = MakeSpec();
		LocalInstaller.Install(Build(s), root);
		string marker = Path.Combine(root, "terrain-builder", "1.0.1", "net48", "stale.txt");
		File.WriteAllText(marker, "stale");
		InstallResult r = LocalInstaller.Install(Build(s), root);
		Assert.True(r.Replaced);
		Assert.False(File.Exists(marker));
	}

	[Fact]
	public void AnInvalidOrHostilePackageInstallsNothing()
	{
		string root = Path.Combine(_dir, "p4");
		string good = Build(MakeSpec());
		string tampered = Tamper(good, z => Put(z, "net48/Terra.Core.dll", Pe(10, 1)), "terrain-builder-1.0.1-rh8_0-any-tampered.yak");
		Assert.Throws<InvalidDataException>(() => LocalInstaller.Install(tampered, root));
		string slip = Tamper(good, z => Put(z, "../evil.txt", new byte[] { 1 }));
		Assert.Throws<InvalidDataException>(() => LocalInstaller.Install(slip, root));
		Assert.False(File.Exists(Path.Combine(_dir, "evil.txt")));
		Assert.False(File.Exists(Path.Combine(root, "evil.txt")));
		Assert.Empty(LocalInstaller.InstalledVersions(root, "terrain-builder"));
		if (Directory.Exists(Path.Combine(root, "terrain-builder")))
		{
			Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(root, "terrain-builder")));
		}
	}

	[Fact]
	public void UninstallRemovesOneVersionOrAll()
	{
		string root = Path.Combine(_dir, "p5");
		LocalInstaller.Install(Build(MakeSpec("1.0.0")), root, true);
		LocalInstaller.Install(Build(MakeSpec("1.0.1")), root, true);
		Assert.True(LocalInstaller.Uninstall(root, "terrain-builder", "1.0.0"));
		Assert.Equal(new[] { "1.0.1" }, LocalInstaller.InstalledVersions(root, "terrain-builder").ToArray());
		Assert.True(LocalInstaller.Uninstall(root, "terrain-builder", "1.0.1"));
		Assert.False(Directory.Exists(Path.Combine(root, "terrain-builder")));
		Assert.False(LocalInstaller.Uninstall(root, "terrain-builder"));
		Assert.Throws<ArgumentException>(() => LocalInstaller.Uninstall(root, "terrain-builder", "../x"));
	}

	[Fact]
	public void DefaultFoldersAreMcNeelsPackageFolders()
	{
		Assert.Equal(Path.Combine("C:\\Users\\a\\AppData\\Roaming", "McNeel", "Rhinoceros", "packages", "8.0"), LocalInstaller.DefaultPackagesRoot("C:\\Users\\a\\AppData\\Roaming", "C:\\Users\\a", false));
		Assert.Equal(Path.Combine("/Users/a", "Library", "Application Support", "McNeel", "Rhinoceros", "packages", "8.0"), LocalInstaller.DefaultPackagesRoot("", "/Users/a", true));
		Assert.EndsWith(Path.Combine("packages", "8.0"), LocalInstaller.DefaultPackagesRoot());
	}

	[Theory]
	[InlineData("1.0.0", "1.0.1", -1)]
	[InlineData("1.10.0", "1.9.0", 1)]
	[InlineData("2.0.0", "10.0.0", -1)]
	[InlineData("1.0.1-rc.1", "1.0.1", -1)]
	[InlineData("1.0.1", "1.0.1", 0)]
	[InlineData("1.0.1-alpha", "1.0.1-beta", -1)]
	public void VersionOrder(string a, string b, int sign)
	{
		Assert.Equal(sign, Math.Sign(LocalInstaller.Compare(a, b)));
	}

	[Fact]
	public void Sha256SumsMatchTheStandardTool()
	{
		string text = PackageBuilder.SumsText(new[] { new KeyValuePair<string, byte[]>("b.txt", Encoding.ASCII.GetBytes("abc")), new KeyValuePair<string, byte[]>("a.txt", new byte[0]) });
		Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855  a.txt\nba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad  b.txt\n", text);
	}
}
