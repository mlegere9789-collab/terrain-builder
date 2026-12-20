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
		Job job = TerraPlugin.Instance.LoadDefaults();
		while (true)
		{
			GetString val = new GetString();
			((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainSet.1"));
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
			// "TerrainSet Render.Quality Best": the name alone is a setting, and its value is asked next (QC-4 m-1); "Name=value" works as before
			if (text.IndexOf('=') < 0)
			{
				JobOption named = JobOptions.Find(text);
				if (named == null)
				{
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainSet.badform", text));
					return (Result)3;
				}
				GetString valueAsk = new GetString();
				((GetBaseClass)valueAsk).SetCommandPrompt(Terra.Core.Localization.F("cmd.TerrainSet.value", named.Path, named.TypeName, named.GetText(job)));
				((GetBaseClass)valueAsk).AcceptNothing(true);
				GetResult valueResult = valueAsk.GetLiteralString();
				if ((int)valueResult == 2)
				{
					continue;
				}
				if ((int)valueResult != 13)
				{
					return (Result)1;
				}
				text = named.Path + "=" + ((GetBaseClass)valueAsk).StringResult().Trim();
			}
			if (!JobOptions.TryApply(job, new string[1] { text }, out string error))
			{
				RhinoApp.WriteLine(error);
				return (Result)3;
			}
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainSet.2", text));
		}
		TerraPlugin.Instance.SaveDefaults(job);
		return (Result)0;
	}
}
