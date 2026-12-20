using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Terra.Pipeline;

public sealed record GuardAdvice(GuardLevel Level, string En, string Fr, IReadOnlyList<GuardFix> Fixes)
{
	public bool BlocksBuild => Level == GuardLevel.Red;

	public static GuardAdvice Ok { get; } = new GuardAdvice(GuardLevel.Ok, "", "", Array.Empty<GuardFix>());


	public string Text(bool french)
	{
		if (!french)
		{
			return En;
		}
		return Fr;
	}

	[CompilerGenerated]
	private GuardAdvice(GuardAdvice original)
	{
		Level = original.Level;
		En = original.En;
		Fr = original.Fr;
		Fixes = original.Fixes;
	}
}
