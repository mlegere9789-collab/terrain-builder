using System.Text.RegularExpressions;
using Xunit;

namespace Terra.Tests.FixK;

/// <summary>
/// QC-6 m-5: scripts/repro-check.sh tested a tree copied without .git, while scripts/package.sh builds inside a git clone, where the SDK embeds the untracked generated sources and a source-link record in the .pdb: the two gave other
/// bytes for the same code, so the check did not test the bytes that ship. The sound fix is to make the output independent of git (no source link, no embedded untracked sources, no repository query) AND to make the check compare
/// a git clone with a source archive. The one real run of the script is recorded in docs/NEUTRALITY_REVIEW.md's companion, docs/TESTING.md; here the settings and the script are pinned.
/// </summary>
public sealed class ReproducibleBuildTests
{
	[Fact]
	public void TheBuildDoesNotDependOnGitMetadata()
	{
		string props = KTestKit.ReadRepo("Directory.Build.props");
		foreach (string setting in new[] { "EmbedUntrackedSources", "EnableSourceLink", "EnableSourceControlManagerQueries", "PublishRepositoryUrl" })
		{
			Assert.Matches("<" + setting + ">false</" + setting + ">", props);
		}
		Assert.Contains("<Deterministic>true</Deterministic>", props);
	}

	[Fact]
	public void TheReproCheckComparesAGitCloneWithASourceArchiveByDefault()
	{
		string sh = KTestKit.ReadRepo("scripts/repro-check.sh");
		Assert.Contains("git clone", sh);
		Assert.Contains("git archive", sh);
		Assert.Matches(@"(?s)first.*git clone.*second.*git archive|git clone.*git archive", sh);
		// the first directory is a clone (it has .git, as in scripts/package.sh), the second an archive (no .git)
		Assert.Contains("[ -d \"$A/.git\" ]", sh);
		Assert.Contains("[ ! -e \"$B/.git\" ]", sh);
		Assert.Contains("--worktree", sh);
	}

	[Fact]
	public void ThePackageScriptStatesWhereItBuildsAndTheDocumentsSayWhatIsReproducible()
	{
		string testing = KTestKit.ReadRepo("docs/TESTING.md");
		Assert.Contains("repro-check", testing);
		Assert.Matches("(?is)git clone.{0,400}source archive|source archive.{0,400}git clone", testing);
		string pkg = KTestKit.ReadRepo("scripts/package.sh");
		Assert.Contains("repro-check", pkg);
	}
}
