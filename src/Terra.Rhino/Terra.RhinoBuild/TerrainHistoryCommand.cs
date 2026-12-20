using System;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace Terra.RhinoBuild;

public abstract class TerrainHistoryCommand : Command
{
	public static Func<RhinoDoc, string, string, Curve, string, Mesh?>? Rebuilder { get; set; }

	/// <summary>Set by the rebuilder when it chose not to start a build because the previous one is still running (Rhino called again from the message loop). The replay then reports success and leaves the object as it is; the next position of the curve updates it.</summary>
	public static bool LastReplaySkipped { get; set; }

	protected override bool ReplayHistory(ReplayHistoryData replay)
	{
		string arg = default(string);
		string arg2 = default(string);
		string arg3 = default(string);
		if (!replay.TryGetString(1, out arg) || !replay.TryGetString(2, out arg2) || !replay.TryGetString(4, out arg3))
		{
			return false;
		}
		ObjRef rhinoObjRef = replay.GetRhinoObjRef(3);
		Curve val = ((rhinoObjRef != null) ? rhinoObjRef.Curve() : null);
		if (val == null || Rebuilder == null)
		{
			return false;
		}
		LastReplaySkipped = false;
		Mesh val2 = Rebuilder(replay.Document ?? RhinoDoc.ActiveDoc, arg, arg2, val, arg3);
		if (val2 == null)
		{
			return LastReplaySkipped;
		}
		if (replay.Results.Length == 0)
		{
			return false;
		}
		return replay.Results[0].UpdateToMesh(val2, (ObjectAttributes)null);
	}
}
