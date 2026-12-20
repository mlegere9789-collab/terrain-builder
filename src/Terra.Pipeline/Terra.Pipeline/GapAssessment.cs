using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.Pipeline;

public sealed record GapAssessment(VoidReport Report, GapAction Action, double MaxFillDistance, Aoi? SuggestedArea, QuickNote Note)
{
	public bool Blocks => Action == GapAction.Block;

	public IReadOnlyList<string> Settings
	{
		get
		{
			if (Action != GapAction.Fill)
			{
				return Array.Empty<string>();
			}
			return new string[3]
			{
				"Surface.Nodata=Idw",
				"Surface.MaxFillDistance=" + MaxFillDistance.ToString("R", CultureInfo.InvariantCulture),
				"Style.Masks.Layer=true"
			};
		}
	}
}
