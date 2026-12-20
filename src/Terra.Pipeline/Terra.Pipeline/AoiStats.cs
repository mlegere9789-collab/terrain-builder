using System;
using System.Runtime.CompilerServices;
using Terra.Core;

namespace Terra.Pipeline;

public sealed record AoiStats(string Name, GridWindow Window, long NodeCount, long ValidNodes, long NodataNodes, double Min, double Max, double Mean, double AreaM2, double NodeAreaM2, long ExactFaces, long EstimatedFaces, string FacesBasis, bool ClippedToData)
{
	public string Describe()
	{
		return FormattableString.Invariant(FormattableStringFactory.Create("{0}: {1:N0} nodes ({2:N0} with data, {3:N0} nodata), area {4:F1} m2, heights {5:F3} to {6:F3} m (mean {7:F3} m), about {8:N0} faces ({9}){10}", Name, NodeCount, ValidNodes, NodataNodes, AreaM2, Min, Max, Mean, EstimatedFaces, FacesBasis, ClippedToData ? "; the area extends beyond the data and was clipped" : ""));
	}
}
