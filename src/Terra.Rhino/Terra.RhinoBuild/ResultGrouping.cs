using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.DocObjects;

namespace Terra.RhinoBuild;

public static class ResultGrouping
{
	public static string GroupName(string jobId)
	{
		return "Terrain " + jobId;
	}

	public static IEnumerable<Guid> JobObjectIds(RhinoDoc doc, string jobId)
	{
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Unknown result type (might be due to invalid IL or missing references)
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Expected O, but got Unknown
		string jobId2 = jobId;
		ObjectEnumeratorSettings val = new ObjectEnumeratorSettings
		{
			NormalObjects = true,
			LockedObjects = true,
			HiddenObjects = true,
			DeletedObjects = false,
			ActiveObjects = true,
			ReferenceObjects = true
		};
		return (from o in doc.Objects.GetObjectList(val)
			where o.Attributes.GetUserString("Terra.JobId") == jobId2 && !RhinoStamp.IsUserDrawn(o.Attributes.GetUserString("Terra.Kind"))
			select ((ModelComponent)o).Id).ToList();
	}

	public static int GroupAndLock(RhinoDoc doc, string jobId, bool group, bool lockThem)
	{
		List<Guid> list = JobObjectIds(doc, jobId).ToList();
		if (list.Count == 0)
		{
			return 0;
		}
		if (group)
		{
			string text = GroupName(jobId);
			int i;
			for (i = 1; doc.Groups.Add((i == 1) ? text : (text + "_" + i), (IEnumerable<Guid>)list) < 0 && i < 50; i++)
			{
			}
			if (i >= 50)
			{
				RhinoApp.WriteLine("The result could not be grouped (group names are taken); it is still tagged with its job.");
			}
		}
		if (lockThem)
		{
			foreach (Guid item in list)
			{
				doc.Objects.Lock(item, true);
			}
		}
		DocStateUndo.Remember(doc, "Terrain Builder lock", "Terra.Locked." + jobId);
		doc.Strings.SetString("Terra.Locked." + jobId, lockThem ? "1" : "0");
		return list.Count;
	}

	public static int Unlock(RhinoDoc doc, string jobId)
	{
		List<Guid> list = JobObjectIds(doc, jobId).ToList();
		foreach (Guid item in list)
		{
			doc.Objects.Unlock(item, true);
		}
		DocStateUndo.Remember(doc, "Terrain Builder lock", "Terra.Locked." + jobId);
		doc.Strings.SetString("Terra.Locked." + jobId, "0");
		return list.Count;
	}

	public static void Ungroup(RhinoDoc doc, string jobId)
	{
		for (int i = 1; i < 50; i++)
		{
			Group val = doc.Groups.FindName((i == 1) ? GroupName(jobId) : (GroupName(jobId) + "_" + i));
			if (val != null && !((ModelComponent)val).IsDeleted)
			{
				doc.Groups.Delete(((ModelComponent)val).Index);
			}
		}
	}
}
