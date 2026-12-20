using System.Collections.Generic;
using System.Linq;

namespace Terra.Core;

public sealed record DataSummaryResult(IReadOnlyList<string> Headline, IReadOnlyList<TileLine> Tiles, IReadOnlyList<FailureRow> Failures)
{
	public string ToText()
	{
		return string.Join("\n", Headline.Concat(Failures.Select((FailureRow f) => f.Text)));
	}
}
