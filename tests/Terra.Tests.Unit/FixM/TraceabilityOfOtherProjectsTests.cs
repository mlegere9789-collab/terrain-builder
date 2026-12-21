using System;
using System.Linq;
using Terra.Tests.Global;
using Xunit;

namespace Terra.Tests.FixM;

/// <summary>The property, golden-dataset and Rhino-structure tests live in their own assemblies; the traceability gate finds them in their sources and demands a row for each.</summary>
public class TraceabilityOfOtherProjectsTests
{
	[Fact]
	public void TheGateSeesTheTestsOfThePropertyGoldenAndRhinoProjects()
	{
		var other = TraceabilityGateTests.OtherProjectTests();
		Assert.True(other.Count >= 75, "tests found in the other projects: " + other.Count);
		Assert.Contains("Terra.Tests.Golden.Gd2AnalyticTests.TheBuiltSolid_ReproducesEveryNodeToTheBit_HasEulerTwo_AndTheExactIntegralWithinItsBound", other);
		Assert.Contains("Terra.Tests.Property.GeometryPropertyTests.Translation_OfTheGridInPlan_NeverChangesTheModelsShape", other);
		Assert.Contains("Terra.Tests.Rhino.RhinoLayerStructureTests.TheOwnerRunSteps_AreNumberedWithoutGaps_AndEachSaysWhatToDoAndWhatToSendBack", other);
		Assert.True(TraceabilityGateTests.AllTests().IsSupersetOf(other), "the gate's list of tests includes them, so a missing row fails the build");
		Assert.Empty(other.Where(t => !t.StartsWith("Terra.Tests.", StringComparison.Ordinal)));
	}
}
