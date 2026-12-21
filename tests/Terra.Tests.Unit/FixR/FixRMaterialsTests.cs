using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Materials;
using Terra.Render;
using Xunit;

namespace Terra.Tests.FixR;

/// <summary>QC-8 M1: 72 of the 82 library materials had an index of refraction of 1.0, so the renderer (and glTF/USD viewers) saw no Fresnel reflection on any wall, roof, floor or soil.</summary>
public class FixRMaterialsTests
{
	private static SceneMaterial Mapped(string id) => new MaterialBank(new RenderScene()).Map(MaterialLibrary.Get(id), null, 16);

	public static IEnumerable<object[]> OpaqueDielectrics()
	{
		foreach (PbrMaterial m in MaterialLibrary.All)
		{
			if (m.Metallic < 0.5 && m.Transparency < 0.01)
			{
				yield return new object[] { m.Id };
			}
		}
	}

	[Theory]
	[MemberData(nameof(OpaqueDielectrics))]
	public void EveryOpaqueNonMetalReflectsAtNormalIncidenceAndMoreAtGrazingAngles(string id)
	{
		SceneMaterial s = Mapped(id);
		double f0 = Bsdf.FresnelDielectric(1.0, s.Ior);
		double f60 = Bsdf.FresnelDielectric(Math.Cos(60.0 * Math.PI / 180.0), s.Ior);
		double f85 = Bsdf.FresnelDielectric(Math.Cos(85.0 * Math.PI / 180.0), s.Ior);
		Assert.True(s.Ior >= 1.3 && s.Ior <= 2.5, id + " index " + s.Ior);
		Assert.True(f0 >= 0.017, id + " Fresnel at 0 degrees " + f0);
		Assert.True(f60 > f0 && f85 > f60, id + " rises with the angle");
		Assert.True(f85 >= 0.2, id + " Fresnel at 85 degrees " + f85);
	}

	[Theory]
	[InlineData("granite-polished")]
	[InlineData("marble-white")]
	[InlineData("tile-ceramic")]
	[InlineData("asphalt-new")]
	[InlineData("brick-red")]
	[InlineData("plaster-white")]
	[InlineData("paint-white")]
	[InlineData("wood-oak-planks")]
	public void TheMaterialsNamedByTheAuditNowHaveAbout4PercentReflectanceAtNormalIncidence(string id)
	{
		SceneMaterial s = Mapped(id);
		double f0 = Bsdf.FresnelDielectric(1.0, s.Ior);
		Assert.InRange(f0, 0.035, 0.07);
		Assert.True(Bsdf.FresnelDielectric(Math.Cos(85.0 * Math.PI / 180.0), s.Ior) > 0.3);
	}

	[Fact]
	public void GlassWaterAndIceKeepTheirOwnIndices()
	{
		Assert.Equal(1.52, Mapped("glass-clear").Ior, 6);
		Assert.Equal(1.33, Mapped("water-calm").Ior, 6);
		Assert.Equal(1.31, Mapped("ice").Ior, 6);
	}

	[Fact]
	public void AHandMadeMaterialWithAnIndexOfOneStillReflectsBecauseOneIsVacuum()
	{
		PbrMaterial custom = new PbrMaterial { Id = "custom-matt", Ior = 1.0, Roughness = 0.9 };
		SceneMaterial s = new MaterialBank(new RenderScene()).Map(custom, null, 16);
		Assert.Equal(1.5, s.Ior, 6);
	}

	[Fact]
	public void NoLibraryRowIsLeftAtAnIndexOfOne()
	{
		Assert.DoesNotContain(MaterialLibrary.All, m => m.Ior <= 1.0 + 1e-9);
	}

	[Fact]
	public void MetalsUseTheConductorPathSoTheyKeepTheirBaseColourReflectance()
	{
		foreach (PbrMaterial m in MaterialLibrary.All.Where(x => x.Metallic >= 0.85))
		{
			SceneMaterial s = Mapped(m.Id);
			Assert.True(s.Metallic >= 0.85, m.Id);
			Assert.True(s.Base_Luma() > 0.1, m.Id + " a metal reflects its base colour");
		}
	}
}

internal static class SceneMaterialExt
{
	public static double Base_Luma(this SceneMaterial s) => s.BaseColor.Luma;
}
