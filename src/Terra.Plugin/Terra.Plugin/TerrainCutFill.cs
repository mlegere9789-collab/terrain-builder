using System;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.RhinoBuild;
using Terra.Surface;

namespace Terra.Plugin;

public sealed class TerrainCutFill : TerraCommand
{
	public override string EnglishName => "TerrainCutFill";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000e: Expected O, but got Unknown
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Invalid comparison between Unknown and I4
		//IL_04bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_04c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_003f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Expected O, but got Unknown
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_007c: Invalid comparison between Unknown and I4
		//IL_0092: Unknown result type (might be due to invalid IL or missing references)
		//IL_0099: Expected O, but got Unknown
		//IL_00a7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ad: Invalid comparison between Unknown and I4
		//IL_021f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0224: Unknown result type (might be due to invalid IL or missing references)
		//IL_022e: Expected O, but got Unknown
		//IL_023c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0243: Invalid comparison between Unknown and I4
		//IL_00b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ea: Expected O, but got Unknown
		//IL_0127: Unknown result type (might be due to invalid IL or missing references)
		//IL_012d: Invalid comparison between Unknown and I4
		//IL_0151: Unknown result type (might be due to invalid IL or missing references)
		//IL_0159: Unknown result type (might be due to invalid IL or missing references)
		//IL_0161: Unknown result type (might be due to invalid IL or missing references)
		//IL_0137: Unknown result type (might be due to invalid IL or missing references)
		//IL_013c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0176: Unknown result type (might be due to invalid IL or missing references)
		//IL_017b: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0321: Unknown result type (might be due to invalid IL or missing references)
		GetObject val = new GetObject
		{
			GeometryFilter = (ObjectType)48
		};
		((GetBaseClass)val).SetCommandPrompt("Select the terrain");
		val.EnablePreSelect(true, true);
		if ((int)val.Get() != 12)
		{
			return (Result)1;
		}
		Mesh val2 = Mesh(val.Object(0));
		if (val2 == null)
		{
			return (Result)3;
		}
		GetOption val3 = new GetOption();
		((GetBaseClass)val3).SetCommandPrompt("Design surface");
		int num = ((GetBaseClass)val3).AddOption("Plane");
		int num2 = ((GetBaseClass)val3).AddOption("TiltedPlane");
		((GetBaseClass)val3).AddOption("DesignMesh");
		if ((int)val3.Get() != 3)
		{
			return (Result)1;
		}
		int index = ((GetBaseClass)val3).Option().Index;
		DesignSurface design;
		if (index == num)
		{
			GetPoint val4 = new GetPoint();
			((GetBaseClass)val4).SetCommandPrompt("Pick a point at the design level");
			if ((int)val4.Get() != 8)
			{
				return (Result)1;
			}
			Point3d val5 = ((GetBaseClass)val4).Point();
			design = DesignSurface.Plane(((Point3d)(ref val5)).Z);
		}
		else
		{
			if (index == num2)
			{
				Point3d[] array = (Point3d[])(object)new Point3d[3];
				for (int i = 0; i < 3; i++)
				{
					GetPoint val6 = new GetPoint();
					((GetBaseClass)val6).SetCommandPrompt($"Point {i + 1} of 3 on the design plane");
					if ((int)val6.Get() != 8)
					{
						return (Result)1;
					}
					array[i] = ((GetBaseClass)val6).Point();
				}
				Plane val7 = default(Plane);
				((Plane)(ref val7))._002Ector(array[0], array[1], array[2]);
				if (((Plane)(ref val7)).IsValid)
				{
					Vector3d zAxis = ((Plane)(ref val7)).ZAxis;
					if (!(Math.Abs(((Vector3d)(ref zAxis)).Z) < 1E-09))
					{
						zAxis = ((Plane)(ref val7)).ZAxis;
						double num3 = 0.0 - ((Vector3d)(ref zAxis)).X;
						zAxis = ((Plane)(ref val7)).ZAxis;
						double b = num3 / ((Vector3d)(ref zAxis)).Z;
						zAxis = ((Plane)(ref val7)).ZAxis;
						double num4 = 0.0 - ((Vector3d)(ref zAxis)).Y;
						zAxis = ((Plane)(ref val7)).ZAxis;
						double c = num4 / ((Vector3d)(ref zAxis)).Z;
						design = DesignSurface.Tilted(((Point3d)(ref array[0])).Z, b, c, ((Point3d)(ref array[0])).X, ((Point3d)(ref array[0])).Y);
						goto IL_02a8;
					}
				}
				RhinoApp.WriteLine("The three points do not define a usable tilted plane.");
				return (Result)3;
			}
			GetObject val8 = new GetObject
			{
				GeometryFilter = (ObjectType)56
			};
			((GetBaseClass)val8).SetCommandPrompt("Select the design surface");
			if ((int)val8.Get() != 12)
			{
				return (Result)1;
			}
			object obj = val8.Object(0).Mesh();
			if (obj == null)
			{
				Brep val9 = val8.Object(0).Brep();
				obj = ((val9 != null) ? NativeStage.BrepToMesh(val9, "Meshing the design surface") : null);
			}
			Mesh val10 = (Mesh)obj;
			if (val10 == null)
			{
				return (Result)3;
			}
			(double[] v, int[] t) tuple = Meshes.ToArrays(val10);
			double[] item = tuple.v;
			int[] item2 = tuple.t;
			design = DesignSurface.Mesh(item, item2);
		}
		goto IL_02a8;
		IL_02a8:
		var (verts, tris) = Meshes.ToArrays(val2);
		try
		{
			CutFillResult cutFillResult = CutFill.Compute(verts, tris, design);
			string jobId;
			ModelTransform modelTransform = Ui.TransformOf(doc, (Ui.JobOf(doc, val.Object(0).Object(), out jobId) != null) ? jobId : null, val.Object(0).Object());
			double num5 = ((modelTransform.Scale > 0.0) ? modelTransform.Scale : RhinoMath.UnitScale((UnitSystem)4, doc.ModelUnitSystem));
			double num6 = ((modelTransform.Exaggeration > 0.0) ? modelTransform.Exaggeration : 1.0);
			double num7 = 1.0 / num5;
			double num8 = num7 * num7 * num7 / num6;
			double num9 = num7 * num7;
			RhinoApp.WriteLine($"{cutFillResult.Design}: cut {cutFillResult.Cut * num8:F3} m3 over {cutFillResult.CutArea * num9:F2} m2; fill {cutFillResult.Fill * num8:F3} m3 over {cutFillResult.FillArea * num9:F2} m2; net {cutFillResult.Net * num8:F3} m3 ({((cutFillResult.Net >= 0.0) ? "import" : "export")}); area without a design {cutFillResult.UncoveredArea * num9:F2} m2");
		}
		catch (TerraException ex)
		{
			RhinoApp.WriteLine(ex.Msg.ToString());
			return (Result)3;
		}
		return (Result)0;
		static Mesh? Mesh(ObjRef r)
		{
			Mesh? obj2 = r.Mesh();
			if (obj2 == null)
			{
				Brep val11 = r.Brep();
				if (val11 == null)
				{
					return null;
				}
				obj2 = NativeStage.BrepToMesh(val11);
			}
			return obj2;
		}
	}
}
