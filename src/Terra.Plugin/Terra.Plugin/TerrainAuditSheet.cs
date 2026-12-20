using System;
using System.Collections.Generic;
using System.IO;
using Rhino;
using Rhino.Commands;
using Terra.Audit;
using Terra.Core;
using Terra.Pipeline;

namespace Terra.Plugin;

public sealed class TerrainAuditSheet : TerraCommand
{
	public override string EnglishName => "TerrainAuditSheet";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_015e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0164: Unknown result type (might be due to invalid IL or missing references)
		string jobId;
		Job job = Ui.CurrentJob(doc, out jobId) ?? TerraPlugin.Instance.LoadDefaults();
		if (job.Sources.Count == 0)
		{
			job.Sources = Ui.PickSources();
		}
		if (job.Sources.Count != 0)
		{
			string text = Ui.SavePath(Terra.Core.Localization.T("cmd.dlg.auditSheet.title"), "html", Terra.Core.Localization.T("cmd.dlg.html.filter"));
			if (text != null)
			{
				try
				{
					(IElevationSource source, AuditReport audit, List<IDisposable> handles) tuple = PipelineRunner.Prepare(job, BuildRunner.AuditOptionsFor(doc));
					AuditReport item = tuple.audit;
					foreach (IDisposable item2 in tuple.handles)
					{
						item2.Dispose();
					}
					AuditSheetInfo info = new AuditSheetInfo
					{
						RhinoVersion = RhinoApp.Version.ToString(),
						Project = (doc.Name ?? ""),
						Operator = Environment.UserName,
						PluginVersion = Terra.Core.ProductVersion.Short,
						Language = (Help.French ? "fr" : "en")
					};
					File.WriteAllText(text, AuditSheet.ToHtml(item, info));
					string text2 = Path.ChangeExtension(text, ".pdf");
					AuditSheet.ToPdf(item, info).Save(text2);
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainAuditSheet.1", text, text2));
					Ui.Open(text);
				}
				catch (TerraException ex)
				{
					RhinoApp.WriteLine(ex.Msg.ToString());
					return (Result)3;
				}
				return (Result)0;
			}
			return (Result)1;
		}
		return (Result)1;
	}
}
