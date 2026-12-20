using Xunit;

namespace Terra.Tests;

/// <summary>
/// Tests that compare a calculated time with a measured one must not share the processor with the other tests: the suite runs its test classes in parallel,
/// and a ratio measured while a dozen other classes are busy says nothing. A collection with parallelisation disabled is run alone, after the parallel ones.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimingCollection
{
	public const string Name = "Timing (runs alone)";
}

/// <summary>
/// The interface language (<c>Localization.French</c>) is one flag for the whole process. A test that switches it must run when no other test is running,
/// otherwise a class that happens to read a message in the same instant sees French. Every class that assigns the flag carries <c>[Collection("Localization")]</c>;
/// the guard <c>GlobalSuiteGuardTests</c> keeps it that way.
/// </summary>
[CollectionDefinition("Localization", DisableParallelization = true)]
public sealed class LocalizationCollection
{
}
