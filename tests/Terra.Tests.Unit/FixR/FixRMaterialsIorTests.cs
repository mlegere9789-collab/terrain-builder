using System.Collections.Generic;
using Terra.Materials;
using Terra.Render;
using Xunit;

namespace Terra.Tests.FixR;

/// <summary>QC-8 M1: the documented index classes (<see cref="MaterialIor"/>) of the material library.</summary>
public class FixRMaterialsIorTests
{
	[Fact]
	public void TheEffectiveIndexOfAnUnsetValueIsTheUsualDielectric()
	{
		PbrMaterial custom = new PbrMaterial { Id = "custom-matt", Ior = 1.0, Roughness = 0.9 };
		SceneMaterial s = new MaterialBank(new RenderScene()).Map(custom, null, 16);
		Assert.Equal(1.5, s.Ior, 6);
		Assert.Equal(1.5, MaterialIor.Effective(0.0), 6);
		Assert.Equal(1.7, MaterialIor.Effective(1.7), 6);
	}

	[Fact]
	public void TheDocumentedClassesCoverTheRangeAndGiveFourPercent()
	{
		Assert.DoesNotContain(MaterialLibrary.All, m => m.Ior <= 1.0 + 1e-9);
		foreach (KeyValuePair<string, double> c in MaterialIor.Classes)
		{
			Assert.InRange(c.Value, 1.3, 2.5);
		}
		Assert.True(MaterialIor.Classes.Count >= 15);
		Assert.Equal(0.04, MaterialIor.F0(1.5), 3);
	}

}
