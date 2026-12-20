using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Core;
using Terra.Pipeline;

namespace Terra.RhinoBuild;

public static class RhinoStamp
{
	public static readonly string[] UserDrawnKinds = new string[3] { "section", "profile", "probe" };

	public static bool IsUserDrawn(string? kind)
	{
		if (kind != null)
		{
			return Array.IndexOf<string>(UserDrawnKinds, kind) >= 0;
		}
		return false;
	}

	private static string R(double v)
	{
		return v.ToString("R", CultureInfo.InvariantCulture);
	}

	public static StampInfo From(PipelineResult res, string jobId)
	{
		List<string> list = res.Parts.Select((ModelPart p) => p.Surface.ModeLabel).Distinct().ToList();
		double v = ((res.Parts.Count == 0) ? res.Job.Surface.MaxError : res.Parts.Max((ModelPart p) => p.EffectiveError));
		string status = ((res.Parts.Count == 0 || res.Parts.Any((ModelPart p) => p.Verification == null)) ? "UNVERIFIED" : (res.Parts.All((ModelPart p) => p.Verification.Verified) ? "VERIFIED" : "FAILED VERIFICATION"));
		return new StampInfo(jobId, string.Join(",", res.Source.Provenance.Sha256), (list.Count == 0) ? "" : string.Join("/", list), R(v), res.Job.Surface.Diagonal.ToString(), R(res.Transform.Exaggeration), status, res.Job.Verify.EffectiveAttribution());
	}

	public static StampInfo ForPart(PipelineResult res, ModelPart part, string jobId)
	{
		return From(res, jobId)with
		{
			Mode = part.Surface.ModeLabel,
			MaxError = R(part.EffectiveError),
			Status = (part.Verification?.StatusBadge ?? "UNVERIFIED")
		};
	}

	public static StampInfo FromObject(RhinoObject terrain)
	{
		RhinoObject terrain2 = terrain;
		string text = Get("Terra.Verification");
		int num = text.IndexOf(" (", StringComparison.Ordinal);
		if (num > 0)
		{
			text = text.Substring(0, num);
		}
		return new StampInfo(Get("Terra.JobId"), Get("Terra.SourceHashes"), Get("Terra.Mode"), Get("Terra.MaxError"), Get("Terra.DiagonalRule"), Get("Terra.Exaggeration"), (text.Length > 0) ? text : "UNVERIFIED", Get("Terra.Attribution"));
		string Get(string k)
		{
			return terrain2.Attributes.GetUserString(k) ?? "";
		}
	}

	public static StampInfo FromDocument(RhinoDoc doc, string? jobId)
	{
		string jobId2 = jobId;
		if (string.IsNullOrEmpty(jobId2))
		{
			return StampInfo.Unlinked;
		}
		RhinoObject val = RhinoBuilders.AllObjects(doc).FirstOrDefault((Func<RhinoObject, bool>)((RhinoObject o) => o.Attributes.GetUserString("Terra.JobId") == jobId2 && o.Attributes.GetUserString("Terra.Kind") == "terrain"));
		if (val == null)
		{
			return StampInfo.Minimal(jobId2);
		}
		return FromObject(val);
	}

	public static ObjectAttributes Apply(ObjectAttributes a, StampInfo s, string kind)
	{
		ObjectAttributes a2 = a;
		foreach (KeyValuePair<string, string> item in StampKeys.Complete((string k) => a2.GetUserString(k), s.ToValues(), kind))
		{
			bool num;
			if (!(item.Key == "Terra.Kind"))
			{
				num = string.IsNullOrEmpty(a2.GetUserString(item.Key));
			}
			else
			{
				if (kind.Length > 0)
				{
					goto IL_0086;
				}
				num = string.IsNullOrEmpty(a2.GetUserString(item.Key));
			}
			if (!num)
			{
				continue;
			}
			goto IL_0086;
			IL_0086:
			a2.SetUserString(item.Key, item.Value);
		}
		return a2;
	}

	private static ObjectAttributes Prepared(ObjectAttributes? a, StampInfo s, string kind)
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		return Apply((ObjectAttributes)(((object)a) ?? ((object)new ObjectAttributes())), s, kind);
	}

	public static Guid AddMesh(RhinoDoc doc, Mesh m, ObjectAttributes? a, StampInfo s, string kind, HistoryRecord? history = null)
	{
		if (history == null)
		{
			return doc.Objects.AddMesh(m, Prepared(a, s, kind));
		}
		return doc.Objects.AddMesh(m, Prepared(a, s, kind), history, false);
	}

	public static Guid AddBrep(RhinoDoc doc, Brep b, ObjectAttributes? a, StampInfo s, string kind)
	{
		return doc.Objects.AddBrep(b, Prepared(a, s, kind));
	}

	public static Guid AddCurve(RhinoDoc doc, Curve c, ObjectAttributes? a, StampInfo s, string kind)
	{
		return doc.Objects.AddCurve(c, Prepared(a, s, kind));
	}

	public static Guid AddPolyline(RhinoDoc doc, IEnumerable<Point3d> pts, ObjectAttributes? a, StampInfo s, string kind)
	{
		return doc.Objects.AddPolyline(pts, Prepared(a, s, kind));
	}

	public static Guid AddLine(RhinoDoc doc, Point3d from, Point3d to, ObjectAttributes? a, StampInfo s, string kind)
	{
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		return doc.Objects.AddLine(from, to, Prepared(a, s, kind));
	}

	public static Guid AddPoint(RhinoDoc doc, Point3d p, ObjectAttributes? a, StampInfo s, string kind)
	{
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		return doc.Objects.AddPoint(p, Prepared(a, s, kind));
	}

	public static Guid AddText(RhinoDoc doc, string text, Plane plane, double height, string font, TextJustification j, ObjectAttributes? a, StampInfo s, string kind)
	{
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		return doc.Objects.AddText(text, plane, height, font, false, false, j, Prepared(a, s, kind));
	}
}
