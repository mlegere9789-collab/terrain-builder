using System;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Core;
using Terra.Flora;
using Terra.RhinoFlora;

namespace Terra.RhinoPlants;

/// <summary>Where the model is on Earth, for the garden tools. The terrain itself is read by the Flora shell (standalone mesh copies that are safe on worker threads).</summary>
public static class PlantsGround
{
	/// <summary>Latitude and longitude of the model: the terrain centre when the model knows its coordinate system, else the document's earth anchor point; NaN when neither is known (the dialog then asks).</summary>
	public static void SitePosition(RhinoDoc doc, FloraTerrain terrain, out double latitude, out double longitude)
	{
		latitude = double.NaN;
		longitude = double.NaN;
		if (terrain != null && FM.Finite(terrain.Latitude))
		{
			latitude = terrain.Latitude;
			longitude = LongitudeOf(doc, terrain);
		}
		if (!FM.Finite(latitude))
		{
			EarthAnchorPoint anchor = doc.EarthAnchorPoint;
			double la = anchor.EarthBasepointLatitude;
			double lo = anchor.EarthBasepointLongitude;
			if (FM.Finite(la) && FM.Finite(lo) && Math.Abs(la) <= 90 && !(la == 0.0 && lo == 0.0))
			{
				latitude = la;
				longitude = lo;
			}
		}
	}

	private static double LongitudeOf(RhinoDoc doc, FloraTerrain terrain)
	{
		try
		{
			string crs = doc.Strings.GetValue("Terra.SourceCrs");
			string jobId = doc.Strings.GetValue("Terra.JobId");
			if (string.IsNullOrEmpty(crs))
			{
				return double.NaN;
			}
			string json = (string.IsNullOrEmpty(jobId) ? null : doc.Strings.GetValue("Terra.Transform." + jobId)) ?? doc.Strings.GetValue("Terra.Transform");
			ModelTransform tr = string.IsNullOrEmpty(json) ? new ModelTransform() : System.Text.Json.JsonSerializer.Deserialize<ModelTransform>(json);
			Point3d c = terrain.Box.Center;
			var (x, y, z) = tr.Invert(c.X, c.Y, c.Z);
			var (lon, lat) = Terra.Geodesy.ModelCrs.ToLonLat(crs, x, y);
			return Math.Abs(lon) <= 180 ? lon : double.NaN;
		}
		catch (Exception)
		{
			return double.NaN;
		}
	}
}
