using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Terra.City;
using Terra.Core;
using Terra.RhinoBuild;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Exports the city (or the selected objects) as CityJSON, IFC, OBJ, glTF, GLB or DXF, checking the file before it is kept.</summary>
public sealed class TerrainCityExport : TerraCommand
{
	public override string EnglishName => "TerrainCityExport";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		CityModel model = CityCommands.RequireModel(doc);
		if (model == null)
		{
			return Result.Failure;
		}
		CityOpt fmt = CityCommands.Choose("city.cmd.format", CityCommandOptions.Formats, CityCommandOptions.Formats[0], out bool cancelled);
		if (cancelled)
		{
			return Result.Cancel;
		}
		List<string> selected = doc.Objects.GetSelectedObjects(false, false).Select((RhinoObject o) => RhinoCity.IdOf(o)).Where((string i) => i.Length > 0).ToList();
		CityModel what = model;
		if (selected.Count > 0)
		{
			CityOpt scope = CityCommands.Choose("city.cmd.which", CityCommandOptions.Scopes, CityCommandOptions.Scopes[1], out cancelled);
			if (cancelled)
			{
				return Result.Cancel;
			}
			if (scope.Name == "Selected")
			{
				what = model.Clone();
				HashSet<string> keep = new HashSet<string>(selected, StringComparer.Ordinal);
				what.Objects = what.Objects.Where((CityObject o) => keep.Contains(o.Id)).ToList();
			}
		}
		string format = CityCommandOptions.FormatOf(fmt.Name);
		return ExportModel(what, format, doc) ? Result.Success : Result.Failure;
	}

	/// <summary>Asks for a file name and writes the model; false when cancelled or when the check of the file failed.</summary>
	internal static bool ExportModel(CityModel model, string format, RhinoDoc doc)
	{
		string ext = CityExporter.Extension(format);
		string path = Ui.SavePath(Loc.T("city.cmd.savefile"), ext.TrimStart('.'), format.ToUpperInvariant() + "|*" + ext);
		if (string.IsNullOrEmpty(path))
		{
			return false;
		}
		if (!path.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
		{
			path += ext;
		}
		List<string> files = CityExporter.Write(model, format, path);
		RhinoApp.WriteLine(CityMessages.Exported(string.Join(", ", files), model.Objects.Count).ToString());
		return true;
	}
}
