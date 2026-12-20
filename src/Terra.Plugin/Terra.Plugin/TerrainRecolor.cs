using System;
using System.Collections.Generic;
using System.Drawing;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.Style;

namespace Terra.Plugin;

public sealed class TerrainRecolor : TerraCommand
{
	public override string EnglishName => "TerrainRecolor";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000e: Expected O, but got Unknown
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_0098: Unknown result type (might be due to invalid IL or missing references)
		//IL_009f: Expected O, but got Unknown
		//IL_0124: Unknown result type (might be due to invalid IL or missing references)
		//IL_0129: Unknown result type (might be due to invalid IL or missing references)
		//IL_012b: Unknown result type (might be due to invalid IL or missing references)
		//IL_012e: Invalid comparison between Unknown and I4
		//IL_0133: Unknown result type (might be due to invalid IL or missing references)
		//IL_0136: Invalid comparison between Unknown and I4
		//IL_01d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d8: Expected O, but got Unknown
		//IL_01f7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fd: Invalid comparison between Unknown and I4
		//IL_0304: Unknown result type (might be due to invalid IL or missing references)
		//IL_0309: Unknown result type (might be due to invalid IL or missing references)
		//IL_037a: Unknown result type (might be due to invalid IL or missing references)
		//IL_037f: Unknown result type (might be due to invalid IL or missing references)
		GetObject val = new GetObject
		{
			GeometryFilter = (ObjectType)32
		};
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainRecolor.1"));
		val.EnablePreSelect(true, true);
		val.GetMultiple(1, 0);
		if ((int)((GetBaseClass)val).CommandResult() != 0)
		{
			return ((GetBaseClass)val).CommandResult();
		}
		string jobId;
		Job job = Ui.JobOf(doc, val.Object(0).Object(), out jobId);
		ModelTransform modelTransform = Ui.TransformOf(doc, jobId, val.Object(0).Object());
		StyleOptions styleOptions = ((job != null) ? Job.FromJson(job.ToJson()).Style : new StyleOptions());
		ColorMode result;
		ColorMode colorMode = ((job != null && Enum.TryParse<ColorMode>(job.ColorMode, ignoreCase: true, out result)) ? result : ColorMode.HypsoHillshade);
		GetOption val2 = new GetOption();
		((GetBaseClass)val2).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainRecolor.2"));
		((GetBaseClass)val2).AcceptNothing(true);
		while (true)
		{
			((GetBaseClass)val2).ClearCommandOptions();
			int num = ((GetBaseClass)val2).AddOption(CmdOpt.Pair("Ramp"), CmdOpt.Value(styleOptions.Ramp));
			int num2 = ((GetBaseClass)val2).AddOption(CmdOpt.Pair("Mode"), CmdOpt.Value(colorMode.ToString()));
			int num3 = ((GetBaseClass)val2).AddOption(CmdOpt.Pair("Bands"), CmdOpt.Value(styleOptions.BandInterval.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)));
			int num4 = ((GetBaseClass)val2).AddOption(CmdOpt.Pair("ColorVision"), CmdOpt.Value(styleOptions.ColorVision));
			GetResult val3 = val2.Get();
			if ((int)val3 == 2)
			{
				break;
			}
			if ((int)val3 != 3)
			{
				return (Result)1;
			}
			int index = ((GetBaseClass)val2).Option().Index;
			if (index == num)
			{
				string[] array = new string[6] { "terrain", "hypsometric-soft", "classic-atlas", "gray", "high-contrast", "colorblind-safe" };
				styleOptions.CustomRampJson = null;
				styleOptions.Ramp = array[(Array.IndexOf(array, styleOptions.Ramp) + 1) % array.Length];
			}
			else if (index == num2)
			{
				colorMode = (ColorMode)((int)(colorMode + 1) % Compat.EnumGetValues<ColorMode>().Length);
			}
			else if (index == num3)
			{
				GetNumber val4 = new GetNumber();
				val4.AcceptNothing(true);
				((GetBaseClass)val4).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainRecolor.3"));
				val4.SetLowerLimit(0.0, false);
				if ((int)val4.Get() == 4)
				{
					styleOptions.BandInterval = ((GetBaseClass)val4).Number();
				}
			}
			else if (index == num4)
			{
				string[] array2 = new string[5] { "off", "protanopia", "deuteranopia", "tritanopia", "grayscale" };
				styleOptions.ColorVision = array2[(Array.IndexOf(array2, styleOptions.ColorVision) + 1) % array2.Length];
			}
		}
		uint num5 = doc.BeginUndoRecord(Terra.Core.Localization.T("cmd.undo.recolor"));
		try
		{
			ObjRef[] array3 = val.Objects();
			foreach (ObjRef val5 in array3)
			{
				Mesh val6 = val5.Mesh();
				if (val6 == null)
				{
					continue;
				}
				if (modelTransform.Scale != 0.0)
				{
					_ = modelTransform.Scale;
				}
				if (modelTransform.Exaggeration != 0.0)
				{
					_ = modelTransform.Exaggeration;
				}
				int count = val6.Vertices.Count;
				double[] array4 = new double[count * 3];
				List<int> list = new List<int>();
				for (int j = 0; j < count; j++)
				{
					Point3d val7 = val6.Vertices.Point3dAt(j);
					var (num6, num7, num8) = modelTransform.Invert(val7.X, val7.Y, val7.Z);
					array4[3 * j] = num6;
					array4[3 * j + 1] = num7;
					array4[3 * j + 2] = num8;
				}
				foreach (MeshFace face in val6.Faces)
				{
					MeshFace current = face;
					list.Add(current.A);
					list.Add(current.B);
					list.Add(current.C);
					if (current.IsQuad)
					{
						list.Add(current.A);
						list.Add(current.C);
						list.Add(current.D);
					}
				}
				bool[] array5 = new bool[count];
				for (int k = 0; k < list.Count; k += 3)
				{
					if ((array4[3 * list[k + 1]] - array4[3 * list[k]]) * (array4[3 * list[k + 2] + 1] - array4[3 * list[k] + 1]) - (array4[3 * list[k + 1] + 1] - array4[3 * list[k] + 1]) * (array4[3 * list[k + 2]] - array4[3 * list[k]]) > 0.0)
					{
						int num9 = list[k];
						bool flag;
						array5[list[k + 1]] = (flag = (array5[list[k + 2]] = true));
						array5[num9] = flag;
					}
				}
				double num10 = double.MaxValue;
				double num11 = double.MinValue;
				for (int l = 0; l < count; l++)
				{
					if (array5[l])
					{
						num10 = Math.Min(num10, array4[3 * l + 2]);
						num11 = Math.Max(num11, array4[3 * l + 2]);
					}
				}
				if (!(num10 > num11))
				{
					int[] array6 = VertexColors.Compute(array4, list.ToArray(), styleOptions, colorMode, num10, num11);
					Mesh val8 = val6.DuplicateMesh();
					val8.VertexColors.Clear();
					for (int m = 0; m < count; m++)
					{
						val8.VertexColors.Add(array5[m] ? Color.FromArgb(array6[m]) : Color.FromArgb(-5197648));
					}
					doc.Objects.Replace(val5.ObjectId, val8);
				}
			}
		}
		finally
		{
			if (num5 != 0)
			{
				doc.EndUndoRecord(num5);
			}
		}
		doc.Views.Redraw();
		RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainRecolor.4"));
		return (Result)0;
	}
}
