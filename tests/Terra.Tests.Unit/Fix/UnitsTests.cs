using System;
using System.Linq;
using Rhino;
using Terra.RhinoBuild;
using Terra.RhinoFlora;
using Terra.RhinoSun;
using Xunit;

namespace Terra.Tests.Fix;

/// <summary>AUD-2 m-11: one table for the model units (no raw RhinoMath.UnitScale anywhere), the same answer for every module and for unitless documents.</summary>
public class UnitsTests
{
	[Fact]
	public void ModelUnitScale_noFileOfTheRhinoLayerCallsTheRhinoScaleHelper()
	{
		var bad = SourceTree.RhinoLayer().Where(f => SourceTree.Code(f).Contains("RhinoMath.UnitScale")).Select(SourceTree.Name).ToList();
		Assert.True(bad.Count == 0, "raw RhinoMath.UnitScale in: " + string.Join(", ", bad));
	}

	[Theory]
	[InlineData(UnitSystem.Meters, 1.0, 1.0, 1000.0)]
	[InlineData(UnitSystem.Millimeters, 0.001, 1000.0, 1.0)]
	[InlineData(UnitSystem.Centimeters, 0.01, 100.0, 10.0)]
	[InlineData(UnitSystem.Kilometers, 1000.0, 0.001, 1000000.0)]
	[InlineData(UnitSystem.Feet, 0.3048, 1.0 / 0.3048, 304.8)]
	[InlineData(UnitSystem.Inches, 0.0254, 1.0 / 0.0254, 25.4)]
	[InlineData(UnitSystem.Yards, 0.9144, 1.0 / 0.9144, 914.4)]
	[InlineData(UnitSystem.Miles, 1609.344, 1.0 / 1609.344, 1609344.0)]
	[InlineData(UnitSystem.Microns, 1e-6, 1e6, 0.001)]
	public void TheTableGivesTheSameMetresAndMillimetresForEveryCaller(UnitSystem us, double metresPerUnit, double unitsPerMetre, double mmPerUnit)
	{
		Assert.Equal(metresPerUnit, RhinoUnits.MetresPerUnit(us), 12);
		Assert.Equal(unitsPerMetre, RhinoUnits.UnitsPerMetre(us, out bool assumed), 9);
		Assert.False(assumed);
		Assert.Equal(mmPerUnit, RhinoUnits.MillimetresPerUnit(us), 9);
		Assert.Equal(metresPerUnit, RhinoSunUnits.MetresPerUnit(us), 12);
		Assert.Equal(metresPerUnit, 1.0 / FloraUnitsPerMetre(us), 12);
	}

	private static double FloraUnitsPerMetre(UnitSystem us) => 1.0 / Terra.Flora.FloraUnits.MetresPerUnit(us.ToString());

	[Theory]
	[InlineData(UnitSystem.None)]
	[InlineData(UnitSystem.Unset)]
	[InlineData(UnitSystem.Angstroms)]
	[InlineData(UnitSystem.Nanometers)]
	public void ADocumentWithoutAUsableLengthUnitIsMetresAssumed_forEveryCaller_notAScaleOfOneBillion(UnitSystem us)
	{
		Assert.Equal(1.0, RhinoUnits.UnitsPerMetre(us, out bool assumed));
		Assert.True(assumed);
		Assert.Equal(1000.0, RhinoUnits.MillimetresPerUnit(us)); // the old raw call gave 1 (None) or 1e6-1e9 (Angstroms, Nanometers) here
	}

	[Fact]
	public void EveryUnitSystemGivesAPositiveFiniteAnswerAndTheShellsAgree()
	{
		foreach (UnitSystem us in Enum.GetValues(typeof(UnitSystem)))
		{
			double m = RhinoUnits.MetresPerUnit(us);
			Assert.True(m > 0.0 && !double.IsInfinity(m) && !double.IsNaN(m), us.ToString());
			double u = RhinoUnits.UnitsPerMetre(us, out _);
			Assert.True(u > 0.0 && !double.IsInfinity(u), us.ToString());
			Assert.Equal(m, RhinoSunUnits.MetresPerUnit(us), 15);
		}
	}

	[Fact]
	public void TheBuildWarnsWhenTheDocumentHasNoLengthUnit()
	{
		string run = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/BuildRunner.cs"));
		Assert.Contains("RhinoUnits.UnitsPerMetre(doc, out bool unitsAssumed)", run);
		Assert.Contains("Loc.F(\"units.assumed\"", run);
		foreach (string lang in new[] { "en", "fr" })
		{
			Assert.Contains("{0}", Terra.Core.Localization.Table(lang)["units.assumed"]);
		}
	}
}
