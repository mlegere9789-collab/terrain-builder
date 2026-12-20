using System.Collections.Generic;

namespace Terra.Style;

public sealed record RampValidation(IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings)
{
	public bool IsValid => Errors.Count == 0;
}
