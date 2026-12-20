using System;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace Terra.RhinoBuild;

public abstract class TerrainHistoryCommand : Command
{
	public static Func<RhinoDoc, string, string, Curve, string, Mesh?>? Rebuilder { get; set; }

	protected override bool ReplayHistory(ReplayHistoryData replay)
	{
		string arg = default(string);
		string arg2 = default(string);
		string arg3 = default(string);
		if (!replay.TryGetString(1, ref arg) || !replay.TryGetString(2, ref arg2) || !replay.TryGetString(4, ref arg3))
		{
			return false;
		}
		ObjRef rhinoObjRef = replay.GetRhinoObjRef(3);
		Curve val = ((rhinoObjRef != null) ? rhinoObjRef.Curve() : null);
		if (val == null || Rebuilder == null)
		{
			return false;
		}
		Mesh val2 = Rebuilder(replay.Document ?? RhinoDoc.ActiveDoc, arg, arg2, val, arg3);
		if (val2 == null)
		{
			return false;
		}
		if (replay.Results.Length == 0)
		{
			return false;
		}
		return replay.Results[0].UpdateToMesh(val2, (ObjectAttributes)null);
	}
}
