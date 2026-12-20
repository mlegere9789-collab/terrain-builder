using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Grasshopper.Kernel;
using Rhino.Geometry;
using Terra.Core;

namespace Terra.Gh;

public sealed class VerifyComponent : TerraBackgroundComponent<VerifyOutputs>
{
	private List<JobOption> _opts = new List<JobOption>();

	private int _first;

	public override Guid ComponentGuid => new Guid("11111111-0000-4000-8000-00000000000a");

	public VerifyComponent()
		: base("Terrain Verify", "Verify", "Re-measure terrain meshes against the source (AC-1..AC-10), one mesh per model part in order")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddGenericParameter("Job", "J", "Terrain job that made the meshes", (GH_ParamAccess)0);
		p.AddMeshParameter("Mesh", "M", "Terrain meshes, one per part in build order", (GH_ParamAccess)1);
		p.AddTextParameter("Transform", "X", "Transform output of the Build component", (GH_ParamAccess)0);
		p.AddBooleanParameter("Run", "R", "Verify when true", (GH_ParamAccess)0, false);
		p.AddNumberParameter("EffectiveError", "B", "EffectiveError output of the Build component (m); empty = the job's MaxError", (GH_ParamAccess)0, -1.0);
		_first = 5;
		_opts = GhSettings.Pending("Verify");
		TerraComponent.AddSettingInputs(p, _opts);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddBooleanParameter("Verified", "V", "true when every part passes", (GH_ParamAccess)0);
		p.AddNumberParameter("MaxError", "E", "max |dz| at source nodes (m)", (GH_ParamAccess)0);
		p.AddTextParameter("Guarantees", "G", "AC-1..AC-10 per part", (GH_ParamAccess)1);
		p.AddTextParameter("Report", "RP", "The verification report of each mesh as HTML", (GH_ParamAccess)1);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		//IL_0167: Unknown result type (might be due to invalid IL or missing references)
		//IL_016c: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bf: Unknown result type (might be due to invalid IL or missing references)
		if (!TerraComponent.GetJob(da, 0, out Job job))
		{
			return;
		}
		List<Mesh> list = new List<Mesh>();
		string text = "";
		bool flag = false;
		double effErr = -1.0;
		da.GetDataList<Mesh>(1, list);
		da.GetData<string>(2, ref text);
		da.GetData<bool>(3, ref flag);
		da.GetData<double>(4, ref effErr);
		GhSettings.Apply(da, _first, _opts, job, delegate(string msg)
		{
			((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, msg);
		});
		if (!flag || list.Count == 0)
		{
			StopWork();
			return;
		}
		ModelTransform xf;
		try
		{
			xf = JsonSerializer.Deserialize<ModelTransform>(text) ?? throw new JsonException("empty");
		}
		catch (JsonException)
		{
			((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, "The Transform input must be the Transform output of the Build component.");
			return;
		}
		if (job.Aoi == null)
		{
			((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, "The job has no area.");
			return;
		}
		List<(double[] v, int[] t)> arrays = new List<(double[], int[])>();
		StringBuilder stringBuilder = new StringBuilder(job.ToJson()).Append('|').Append(text).Append('|')
			.Append(effErr.ToString("R", CultureInfo.InvariantCulture));
		foreach (Mesh item in list)
		{
			int count = item.Vertices.Count;
			double[] array = new double[count * 3];
			List<int> list2 = new List<int>();
			for (int i = 0; i < count; i++)
			{
				Point3d val = item.Vertices.Point3dAt(i);
				array[3 * i] = ((Point3d)(ref val)).X;
				array[3 * i + 1] = ((Point3d)(ref val)).Y;
				array[3 * i + 2] = ((Point3d)(ref val)).Z;
			}
			foreach (MeshFace face in item.Faces)
			{
				MeshFace current2 = face;
				list2.Add(((MeshFace)(ref current2)).A);
				list2.Add(((MeshFace)(ref current2)).B);
				list2.Add(((MeshFace)(ref current2)).C);
				if (((MeshFace)(ref current2)).IsQuad)
				{
					list2.Add(((MeshFace)(ref current2)).A);
					list2.Add(((MeshFace)(ref current2)).C);
					list2.Add(((MeshFace)(ref current2)).D);
				}
			}
			int[] array2 = list2.ToArray();
			arrays.Add((array, array2));
			stringBuilder.Append('|').Append(Hashing.GeometryHash(array, array2));
		}
		Job work = TerraComponent.Copy(job);
		if (TryGetResult(stringBuilder.ToString(), (WorkContext ctx) => VerifyOutputs.Compute(work, arrays, xf, effErr, ctx), null, out VerifyOutputs result))
		{
			da.SetData(0, (object)result.All);
			da.SetData(1, (object)result.Worst);
			da.SetDataList(2, (IEnumerable)result.Lines);
			da.SetDataList(3, (IEnumerable)result.Reports);
		}
	}
}
