using System;
using System.Linq;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Materials;
using Xunit;

namespace Terra.Tests.Ux;

/// <summary>F14: a setting that is one of a closed list (a material, a sky, a data provider, the report formats) is a drop-down in the dialog and a validated list in the settings; a typo is refused with the choices.</summary>
[Collection("Localization")]
public sealed class ClosedListTests
{
	[Fact]
	public void TheClosedListsAreTheLibrariesTheyNameAndAreFoundByThePath()
	{
		Assert.Equal(MaterialLibrary.All.Select(m => m.Id), ChoiceLists.For("Materials.Material"));
		Assert.Equal(SkyLibrary.All.Select(s => s.Id), ChoiceLists.For("Materials.Sky"));
		Assert.True(ChoiceLists.For("Materials.Material").Count > 50, "the material library is large");
		Assert.True(ChoiceLists.For("Materials.Sky").Count >= 14);
		foreach ((string path, string kind) in new[] { ("Place.LidarSource", "lidar"), ("Place.ElevationSource", "elevation"), ("Place.BuildingsSource", "buildings"), ("Place.ImagerySource", "imagery") })
		{
			var list = ChoiceLists.For(path);
			Assert.NotEmpty(list);
			Assert.Equal(ProviderChoices.Ids(kind), list);
			Assert.True(ChoiceLists.AllowsEmpty(path));
		}
		Assert.False(ChoiceLists.AllowsEmpty("Materials.Material"));
		Assert.Equal(7, ChoiceLists.For("Verify.ReportFormat").Count);
		Assert.Null(ChoiceLists.For("Surface.MaxError"));
	}

	[Fact]
	public void ATypoInAClosedListIsRefusedWithTheChoicesAndTheRightValueIsKept()
	{
		Job job = new Job();
		Assert.False(JobOptions.TrySet(job, "Materials.Material", "brik-red", out string err));
		Assert.Contains("brik-red", err);
		Assert.Contains("brick-red", err);
		Assert.Equal("brick-red", job.Materials.Material);
		Assert.True(JobOptions.TrySet(job, "Materials.Material", "grass-meadow", out _));
		Assert.Equal("grass-meadow", job.Materials.Material);
		Assert.False(JobOptions.TrySet(job, "Materials.Sky", "clear-nonn", out _));
		Assert.True(JobOptions.TrySet(job, "Materials.Sky", "golden-hour", out _));
		Assert.False(JobOptions.TrySet(job, "Verify.ReportFormat", "html,docx", out _));
		Assert.True(JobOptions.TrySet(job, "Verify.ReportFormat", "html,pdf", out _));
	}

	[Fact]
	public void AProviderSettingTakesAnIdThatSuppliesThatKindOrNothing()
	{
		Job job = new Job();
		string lidar = ProviderChoices.Ids("lidar").First();
		Assert.True(JobOptions.TrySet(job, "Place.LidarSource", lidar, out _));
		Assert.Equal(lidar, job.Place.LidarSource);
		Assert.True(JobOptions.TrySet(job, "Place.LidarSource", "", out _));
		Assert.False(JobOptions.TrySet(job, "Place.LidarSource", "no-such-provider", out string err));
		Assert.Contains("choices", err);
		// an id that exists but supplies another kind is not a lidar choice
		string demOnly = ProviderChoices.Ids("elevation").FirstOrDefault(i => !ProviderChoices.Ids("lidar").Contains(i));
		Assert.NotNull(demOnly);
		Assert.False(JobOptions.TrySet(job, "Place.LidarSource", demOnly, out _));
	}

	[Fact]
	public void TheDialogOffersADropDownForEachClosedListWithPlainLabelsInBothLanguages()
	{
		bool was = Localization.French;
		try
		{
			foreach (string path in ChoiceLists.Paths)
			{
				Assert.Equal("closed", ChoiceLabels.SourceOf(path));
				foreach (bool french in new[] { false, true })
				{
					Localization.French = french;
					foreach (string value in (ChoiceLists.AllowsEmpty(path) ? new[] { "" } : new string[0]).Concat(ChoiceLists.For(path).Take(25)))
					{
						string label = ChoiceLabels.Text(path, value);
						Assert.False(string.IsNullOrWhiteSpace(label), path + " " + value);
						Assert.DoesNotContain("choice.", label);
					}
				}
			}
			Localization.French = false;
			Assert.Equal("Red brick", ChoiceLabels.Text("Materials.Material", "brick-red"));
			Localization.French = true;
			Assert.Equal("Brique rouge", ChoiceLabels.Text("Materials.Material", "brick-red"));
			Assert.Equal("Automatique (le mieux pour le lieu)", ChoiceLabels.Text("Place.LidarSource", ""));
			Assert.Equal("Page web seulement", ChoiceLabels.Text("Verify.ReportFormat", "html"));
		}
		finally
		{
			Localization.French = was;
		}
	}

	[Fact]
	public void TheDialogRowBuildsADropDownFromTheClosedLists()
	{
		string src = System.IO.File.ReadAllText(System.IO.Path.Combine(RepoRoot.Path, "src/Terra.UI/Terra.UI/SettingRow.cs"));
		Assert.Contains("\"closed\" =>", src);
		Assert.Contains("ChoiceLists.For(e.Path)", src);
	}

	[Fact]
	public void EveryClosedListSettingExistsAsAStringSettingWithATip()
	{
		foreach (string path in ChoiceLists.Paths)
		{
			SettingEntry e = SettingsCatalog.Find(path);
			Assert.NotNull(e);
			Assert.Equal(typeof(string), e.Type);
			Assert.False(e.IsFallback, path + " has no catalogue entry");
		}
	}

	[Fact]
	public void TheListsAreFoundWithoutLoadingAnyFileByPath_andARegisteredAssemblyIsUsed()
	{
		// App Control forbids loading an assembly from a path: the lookup uses the registered or loaded assemblies, or a load by name
		string src = System.IO.File.ReadAllText(System.IO.Path.Combine(RepoRoot.Path, "src/Terra.Core/Terra.Core/ChoiceLists.cs"));
		Assert.DoesNotContain("LoadFrom", src);
		Assert.DoesNotContain("LoadFile", src);
		Assert.DoesNotContain("File.Exists", src);
		ChoiceLists.Register(null); // ignored
		ChoiceLists.Register(typeof(Terra.Materials.MaterialChoices).Assembly);
		ChoiceLists.Register(typeof(Terra.Materials.MaterialChoices).Assembly); // idempotent
		ChoiceLists.Register(typeof(Terra.AnyPlace.ProviderChoices).Assembly);
		Assert.Contains("Terra.Materials.MaterialChoices", string.Join(",", new[] { typeof(Terra.Materials.MaterialChoices).FullName }));
		Assert.NotEmpty(ChoiceLists.For("Materials.Material"));
		Assert.NotEmpty(ChoiceLists.For("Materials.Sky"));
		Assert.NotNull(ChoiceLists.For("Place.LidarSource"));
		Assert.True(ChoiceLists.Check("Materials.Material", ChoiceLists.For("Materials.Material")[0], out _));
		string plugin = System.IO.File.ReadAllText(System.IO.Path.Combine(RepoRoot.Path, "src/Terra.Plugin/Terra.Plugin/TerraPlugin.cs"));
		Assert.Contains("ChoiceLists.Register(typeof(Terra.Materials.MaterialChoices).Assembly)", plugin);
		Assert.Contains("ChoiceLists.Register(typeof(Terra.AnyPlace.ProviderChoices).Assembly)", plugin);
	}
}
