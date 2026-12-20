using System;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;

namespace Terra.Plugin;

public sealed class TerrainSet : TerraCommand
{
	public override string EnglishName => "TerrainSet";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Expected O, but got Unknown
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_002a: Unknown result type (might be due to invalid IL or missing references)
		//IL_002c: Invalid comparison between Unknown and I4
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Invalid comparison between Unknown and I4
		Job job = TerraPlugin.Instance.LoadDefaults();
		while (true)
		{
			GetString val = new GetString();
			((GetBaseClass)val).SetCommandPrompt("Setting=value (for example Surface.MaxError=0.05), List to show all, Enter to finish");
			((GetBaseClass)val).AcceptNothing(true);
			GetResult literalString = val.GetLiteralString();
			if ((int)literalString == 2)
			{
				break;
			}
			if ((int)literalString != 13)
			{
				return (Result)1;
			}
			string text = ((GetBaseClass)val).StringResult().Trim();
			if (text.Equals("List", StringComparison.OrdinalIgnoreCase))
			{
				RhinoApp.WriteLine(JobOptions.Describe(job));
				continue;
			}
			if (!JobOptions.TryApply(job, new string[1] { text }, out string error))
			{
				RhinoApp.WriteLine(error);
				return (Result)3;
			}
			RhinoApp.WriteLine("OK " + text);
		}
		TerraPlugin.Instance.SaveDefaults(job);
		return (Result)0;
	}
}
