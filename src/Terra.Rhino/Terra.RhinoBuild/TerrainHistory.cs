using Rhino.Commands;
using Rhino.DocObjects;

namespace Terra.RhinoBuild;

public static class TerrainHistory
{
	public const int ValJobId = 1;

	public const int ValJobJson = 2;

	public const int ValAoiCurve = 3;

	public const int ValPart = 4;

	public const int ValVersion = 5;

	public const int Version = 1;

	public static HistoryRecord Create(Command cmd, string jobId, string jobJson, ObjRef aoiCurve, string part)
	{
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Expected O, but got Unknown
		HistoryRecord val = new HistoryRecord(cmd, 1);
		val.SetString(1, jobId);
		val.SetString(2, jobJson);
		val.SetObjRef(3, aoiCurve);
		val.SetString(4, part);
		return val;
	}
}
