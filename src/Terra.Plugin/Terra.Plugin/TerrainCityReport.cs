using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Commands;
using Terra.City;
using Terra.Core;
using Terra.RhinoBuild;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Prints the report of the city of the model: objects by kind, roof forms, areas, volume and the geometry hash.</summary>
public sealed class TerrainCityReport : TerraCommand
{
	public override string EnglishName => "TerrainCityReport";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		CityModel model = CityCommands.RequireModel(doc);
		if (model == null)
		{
			return Result.Failure;
		}
		CityResult r = new CityResult
		{
			Model = model,
			Report = CityBuilder.ReportOf(model)
		};
		RhinoApp.WriteLine(CityReportText.Render(r, CityCommands.French));
		return Result.Success;
	}
}
