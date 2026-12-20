using System.Globalization;

namespace Terra.Surface;

public sealed record EdgeInterpolationInfo(int NewVertices, int NewTriangles, double Area, string Sides, double MaxGap)
{
	public string Describe()
	{
		return System.FormattableString.Invariant($"EDGE-INTERP: snap to nodes is off; the area edge ({Sides}) lies on the drawn line, {NewVertices:N0} border vertices have bilinearly interpolated heights (not source nodes), {NewTriangles:N0} strip triangles add {Area.ToString("F3", CultureInfo.InvariantCulture)} m2; the largest gap to the node grid is {MaxGap.ToString("F4", CultureInfo.InvariantCulture)} m. All source nodes stay exact (AC-1).");
	}
}
