using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input.Custom;
using Terra.Audit;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;
using Terra.Verify;

namespace Terra.Plugin;

public sealed class TerrainVerify : TerraCommand
{
	public override string EnglishName => "TerrainVerify";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Expected O, but got Unknown
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_01dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a55: Unknown result type (might be due to invalid IL or missing references)
		GetObject val = new GetObject
		{
			GeometryFilter = (ObjectType)48,
			SubObjectSelect = false
		};
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainVerify.1"));
		val.EnablePreSelect(true, true);
		val.GetMultiple(1, 0);
		if ((int)((GetBaseClass)val).CommandResult() != 0)
		{
			return ((GetBaseClass)val).CommandResult();
		}
		List<ObjRef> list = val.Objects().Where(delegate(ObjRef r)
		{
			RhinoObject obj = r.Object();
			return ((obj != null) ? obj.Attributes.GetUserString("Terra.Kind") : null) == "terrain";
		}).ToList();
		if (list.Count == 0)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainVerify.2"));
			return (Result)3;
		}
		string jobId;
		Job job = Ui.JobOf(doc, list[0].Object(), out jobId);
		if (job == null || jobId == null)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainVerify.3"));
			return (Result)3;
		}
		ModelTransform modelTransform = Ui.TransformOf(doc, jobId, list[0].Object());
		AuditReport auditReport = null;
		List<IDisposable> list2 = new List<IDisposable>();
		IElevationSource elevationSource;
		try
		{
			(elevationSource, auditReport, list2) = PipelineRunner.Prepare(job, BuildRunner.AuditOptionsFor(doc));
			if (elevationSource == null)
			{
				throw new TerraException(Messages.E101(Terra.Core.Localization.T("cmd.verify.cantuse")));
			}
		}
		catch (TerraException ex)
		{
			string text = "Terra.Snapshot." + jobId + ".";
			Dictionary<string, string> dictionary = new Dictionary<string, string>();
			for (int j = 0; j < doc.Strings.Count; j++)
			{
				string key = doc.Strings.GetKey(j);
				if (key != null && key.StartsWith(text, StringComparison.Ordinal))
				{
					dictionary[key.Substring(text.Length)] = doc.Strings.GetValue(key);
				}
			}
			if (dictionary.Count == 0)
			{
				foreach (IDisposable item3 in list2)
				{
					item3.Dispose();
				}
				RhinoApp.WriteLine(ex.Msg.ToString());
				RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainVerify.4"));
				return (Result)3;
			}
			elevationSource = SourceSnapshot.Decode(SourceSnapshot.FromUserText(dictionary));
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainVerify.5"));
		}
		int num = 0;
		try
		{
			List<Aoi> list3 = ((job.Aoi == null) ? new List<Aoi>() : PipelineRunner.SplitAois(job.Aoi, elevationSource.Info, job.Solid.SplitCols, job.Solid.SplitRows));
			foreach (ObjRef item4 in list)
			{
				RhinoObject val2 = item4.Object();
				string text2 = val2.Attributes.Name ?? "terrain";
				if (val2.Attributes.GetUserString("Terra.JobId") != jobId)
				{
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainVerify.6", text2));
					continue;
				}
				Mesh val3 = Ui.MeshOf(item4);
				if (val3 == null)
				{
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainVerify.7", text2));
					continue;
				}
				(double[] v, int[] t) tuple2 = Meshes.ToArrays(val3);
				double[] item = tuple2.v;
				int[] item2 = tuple2.t;
				string text3 = val2.Attributes.GetUserString("Terra.Part") ?? "";
				int num2 = text3.LastIndexOf('_');
				int num4;
				if (num2 > 0)
				{
					string text4 = text3;
					int num3 = num2 + 1;
					if (int.TryParse(text4.Substring(num3, text4.Length - num3), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
					{
						num4 = result - 1;
						goto IL_0335;
					}
				}
				num4 = 0;
				goto IL_0335;
				IL_0335:
				int num5 = num4;
				Aoi aoi = ((list3.Count > 0) ? list3[Compat.Clamp((list3.Count > 1) ? num5 : 0, 0, list3.Count - 1)] : job.Aoi);
				string text5 = val2.Attributes.GetUserString("Terra.Mode") ?? "";
				double result2;
				double num6 = (double.TryParse(val2.Attributes.GetUserString("Terra.MaxError"), NumberStyles.Float, CultureInfo.InvariantCulture, out result2) ? result2 : job.Surface.MaxError);
				if (job.Tin.Zones.Count > 0)
				{
					num6 = Math.Max(num6, job.Tin.Zones.Max((DetailZone z) => z.MaxError));
				}
				bool exaggerationStamped = modelTransform.Exaggeration == 1.0 || (val2.Attributes.GetUserString("Terra.Exaggeration") == modelTransform.Exaggeration.ToString("R", CultureInfo.InvariantCulture) && (val2.Attributes.Name ?? "").Contains("EXAG") && doc.Layers[val2.Attributes.LayerIndex].FullPath.Contains("EXAG"));
				int result3;
				int? num7 = ((int.TryParse(val2.Attributes.GetUserString("Terra.TopTriangles"), NumberStyles.Integer, CultureInfo.InvariantCulture, out result3) && result3 > 0) ? new int?(result3) : null);
				long num8 = 0L;
				try
				{
					GridInfo info = elevationSource.Info;
					GridWindow gridWindow = aoi.NodeWindow(info).Intersect(info.Full);
					float[] array = new float[gridWindow.Count];
					elevationSource.Read(gridWindow, array);
					bool[] array2 = aoi.NodeMask(info, gridWindow);
					for (int k = 0; k < array.Length; k++)
					{
						if ((array2 == null || array2[k]) && (array[k] == info.NoData || float.IsNaN(array[k])))
						{
							num8++;
						}
					}
				}
				catch (Exception ex2) when (((ex2 is TerraException || ex2 is IOException || ex2 is InvalidOperationException) ? 1 : 0) != 0)
				{
				}
				(double, double, double, double) tuple3 = ((val2.Attributes.GetUserString("Terra.MeshPrecision") == "single") ? PipelineRunner.SinglePrecisionBounds(item, item2, num7 ?? (item2.Length / 3), modelTransform) : (0.0, 0.0, 0.0, 0.0));
				VerifyContext ctx = new VerifyContext
				{
					Mode = ((text5.Length > 0) ? text5 : "EXACT"),
					Tolerance = job.Verify.Tolerance + tuple3.Item1,
					PrecisionTolerance = tuple3.Item1,
					Slack = tuple3.Item2,
					SnapToNodes = job.SnapToNodes,
					MaxError = num6,
					ExaggerationStamped = exaggerationStamped,
					PlacementDeviation = auditReport?.PlacementDeviation,
					SeamsExact = auditReport?.SeamsExact,
					SeamRatioOk = (auditReport?.SeamRatioOk ?? true),
					SeamDetail = (auditReport?.SeamDetail ?? Terra.Core.Localization.T("cmd.verify.snapshot")),
					NodataNodes = num8,
					ExpectGenusZero = (job.Solid.Enabled && job.Solid.Base != BaseType.Shell && aoi.Shape != AoiShape.Polygon),
					ProductIsGround = !(auditReport?.Items.Any((AuditItem i) => i.Id == "A-06b" && i.Status == "WARN") ?? false),
					TerrainTriangleCount = ((val2.Geometry is Mesh) ? num7 : null)
				};
				VerificationReport verificationReport = Verifier.Verify(elevationSource, aoi, item, item2, modelTransform, ctx, job.Solid.Enabled);
				RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainVerify.8", text2, verificationReport.StatusBadge, verificationReport.Nodes.MaxAbs));
				foreach (Guarantee guarantee in verificationReport.Guarantees)
				{
					RhinoApp.WriteLine($"  {guarantee.Id} {guarantee.Status} {guarantee.Detail}");
				}
				string text6 = Path.Combine(BuildRunner.OutputFolder(doc), $"terrain-verify-{jobId}-{text2.Replace(' ', '_')}.html");
				File.WriteAllText(text6, ReportWriter.ToHtml(verificationReport, job.Verify.EffectiveAttribution()));
				RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.BuildRunner.12", text6));
				if (job.Verify.OpenReport && !Ui.Scripted)
				{
					Ui.Open(text6);
				}
				if (!verificationReport.Verified)
				{
					num++;
				}
			}
		}
		finally
		{
			foreach (IDisposable item5 in list2)
			{
				item5.Dispose();
			}
		}
		List<string> list4 = RhinoBuilders.StampProblems(doc, jobId);
		foreach (string item6 in list4.Take(20))
		{
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainVerify.9", item6));
		}
		RhinoApp.WriteLine((list4.Count == 0) ? Terra.Core.Localization.T("cmd.TerrainVerify.keysOk") : Terra.Core.Localization.F("cmd.TerrainVerify.keysMissing", list4.Count));
		if (list4.Count > 0)
		{
			num++;
		}
		if (num == 0)
		{
			return (Result)0;
		}
		return (Result)3;
	}
}
