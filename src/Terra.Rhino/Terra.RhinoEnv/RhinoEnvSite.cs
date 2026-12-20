using System;
using System.IO;
using System.Text.Json;
using Rhino;
using Rhino.DocObjects;
using Terra.Core;
using Terra.Env;

namespace Terra.RhinoSite;

/// <summary>Reads the facts about the place out of a Rhino document: the Earth anchor point, the position a Terrain Builder model stamped, the time zone and the name of the file (compile-only shell: the decisions are made by EnvPlaceResolver).</summary>
public static class RhinoEnvSite
{
	public static EnvSiteInputs Read(RhinoDoc doc, EnvOptions options)
	{
		EnvSiteInputs i = new EnvSiteInputs { Options = options };
		try
		{
			EarthAnchorPoint a = doc.EarthAnchorPoint;
			if (a != null && a.EarthLocationIsSet())
			{
				i.AnchorSet = true;
				i.AnchorLatitude = a.EarthBasepointLatitude;
				i.AnchorLongitude = a.EarthBasepointLongitude;
				i.AnchorElevationM = a.EarthBasepointElevation; // metres, as RhinoCommon documents it
			}
		}
		catch (Exception ex) when (ex is InvalidOperationException || ex is NullReferenceException)
		{
			i.AnchorSet = false;
		}
		string crs = Get(doc, "Terra.SourceCrs");
		string transform = Get(doc, "Terra.Transform");
		if (!string.IsNullOrWhiteSpace(crs) && !string.IsNullOrWhiteSpace(transform))
		{
			try
			{
				ModelTransform t = JsonSerializer.Deserialize<ModelTransform>(transform);
				if (t != null)
				{
					i.HasStamp = true;
					i.StampCrs = crs.Trim().Length > 0 && char.IsDigit(crs.Trim()[0]) ? "EPSG:" + crs.Trim() : crs.Trim();
					i.StampOriginX = t.OriginX;
					i.StampOriginY = t.OriginY;
				}
			}
			catch (JsonException)
			{
				i.HasStamp = false;
			}
		}
		string zone = Get(doc, EnvDocSummary.ZoneKey);
		i.DocumentTimeZone = zone ?? "";
		try
		{
			i.DocumentName = string.IsNullOrEmpty(doc.Path) ? "" : Path.GetFileNameWithoutExtension(doc.Path);
		}
		catch (ArgumentException)
		{
			i.DocumentName = "";
		}
		return i;
	}

	private static string Get(RhinoDoc doc, string key)
	{
		try
		{
			return doc.Strings.GetValue(key);
		}
		catch (InvalidOperationException)
		{
			return null;
		}
	}

	/// <summary>The folder reports are written to: the one of the settings, else a folder next to the Rhino file, else the temporary folder for a file that is not saved.</summary>
	public static string OutputFolder(RhinoDoc doc, EnvOptions o)
	{
		if (!string.IsNullOrWhiteSpace(o.ReportFolder))
		{
			return o.ReportFolder;
		}
		string baseDir = !string.IsNullOrEmpty(doc.Path) ? Path.GetDirectoryName(doc.Path) : Path.Combine(Path.GetTempPath(), "TerrainBuilder");
		return Path.Combine(baseDir, "TerrainBuilder-site");
	}
}
