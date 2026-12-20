using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Terra.Core;
using Terra.IO;

namespace Terra.Gh;

public sealed class SourceComponent : TerraComponent
{
	private List<JobOption> _opts = new List<JobOption>();

	private int _first;

	public override Guid ComponentGuid => new Guid("11111111-0000-4000-8000-000000000001");

	public SourceComponent()
		: base("Terrain Source", "Source", "Elevation tiles, point clouds, folders and ZIP archives (type detected from content); every source and format setting is an optional input")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddTextParameter("Paths", "P", "File, folder or ZIP paths (ZIPs and folders are expanded and every file is classified by content, as the wizard does)", (GH_ParamAccess)1);
		_first = 1;
		_opts = GhSettings.Pending("Source");
		TerraComponent.AddSettingInputs(p, _opts);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "Terrain job", (GH_ParamAccess)0);
		p.AddTextParameter("Inventory", "I", "What was found in the inputs (status, name, evidence)", (GH_ParamAccess)1);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		//IL_02be: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c8: Expected O, but got Unknown
		List<string> list = new List<string>();
		if (!da.GetDataList<string>(0, list))
		{
			return;
		}
		Job job = new Job();
		List<string> list2 = new List<string>();
		foreach (string item in list)
		{
			if (Directory.Exists(item) || (File.Exists(item) && Ingest.IsZip(item)))
			{
				try
				{
					IngestResult ingestResult = Ingest.Expand(new string[1] { item });
					foreach (IngestItem item2 in ingestResult.Items)
					{
						InputKind kind = item2.Kind;
						if ((kind == InputKind.Elevation || kind == InputKind.PointCloud) ? true : false)
						{
							job.Sources.Add(new JobSource
							{
								Path = item2.Path,
								Origin = ((item2.Origin == item2.Path) ? "" : item2.Origin)
							});
						}
						else if (item2.Kind == InputKind.Photo)
						{
							job.Images.Add(new JobImage
							{
								Path = item2.Path,
								Origin = ((item2.Origin == item2.Path) ? "" : item2.Origin)
							});
						}
					}
					list2.AddRange(from x in Ingest.Inventory(ingestResult)
						select $"{x.Status}  {x.Name}: {x.Evidence}");
					foreach (Msg item3 in ingestResult.Messages.Where((Msg m) => m.Severity == Severity.Block))
					{
						((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, item3.ToString());
					}
				}
				catch (TerraException ex)
				{
					((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, ex.Msg.ToString());
				}
				catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException || ex2 is InvalidDataException) ? 1 : 0) != 0)
				{
					((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, item + ": " + ex2.Message);
				}
			}
			else
			{
				job.Sources.Add(new JobSource
				{
					Path = item
				});
			}
		}
		GhSettings.Apply(da, _first, _opts, job, delegate(string e)
		{
			((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, e);
		});
		da.SetData(0, (object)new GH_ObjectWrapper((object)job));
		da.SetDataList(1, (IEnumerable)list2);
	}
}
