using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;
using Terra.Core;
using Terra.Flora;
using Terra.RhinoBuild;

namespace Terra.RhinoFlora;

/// <summary>The terrain that trees and lawns stand on: standalone mesh copies (safe to use on worker threads) with their stamp and position on Earth.</summary>
public sealed class FloraTerrain : IDisposable
{
	public List<Mesh> Meshes = new List<Mesh>();

	public BoundingBox Box = BoundingBox.Empty;

	public StampInfo Stamp = StampInfo.Unlinked;

	/// <summary>Latitude of the terrain centre when the model knows its coordinate system; NaN otherwise.</summary>
	public double Latitude = double.NaN;

	/// <summary>Longitude of the terrain centre when the model knows its coordinate system; NaN otherwise (with the latitude it gives the climate class of the place).</summary>
	public double Longitude = double.NaN;

	public void Dispose()
	{
		foreach (Mesh m in Meshes)
		{
			m.Dispose();
		}
		Meshes.Clear();
	}

	/// <summary>Height of the terrain at (x, y) in model units, or NaN where there is no terrain. Thread-safe on the standalone copies.</summary>
	public double HeightAt(double x, double y)
	{
		double top = Box.Max.Z + 1.0 + Math.Abs(Box.Max.Z) * 0.01;
		Ray3d ray = new Ray3d(new Point3d(x, y, top), new Vector3d(0, 0, -1));
		double best = double.MaxValue;
		foreach (Mesh m in Meshes)
		{
			BoundingBox b = m.GetBoundingBox(false);
			if (x < b.Min.X || x > b.Max.X || y < b.Min.Y || y > b.Max.Y)
			{
				continue;
			}
			double t = Intersection.MeshRay(m, ray);
			if (t >= 0 && t < best)
			{
				best = t;
			}
		}
		return best == double.MaxValue ? double.NaN : top - best;
	}
}

public static class FloraGround
{
	private static Mesh MeshOf(RhinoObject o)
	{
		Mesh m = o.Geometry as Mesh;
		if (m != null)
		{
			return (Mesh)m.DuplicateMesh();
		}
		Brep b = o.Geometry as Brep;
		if (b != null)
		{
			Mesh[] ms = Mesh.CreateFromBrep(b, MeshingParameters.Default);
			if (ms != null && ms.Length > 0)
			{
				Mesh joined = new Mesh();
				foreach (Mesh x in ms)
				{
					joined.Append(x);
				}
				return joined;
			}
		}
		return null;
	}

	/// <summary>Terrain made by Terrain Builder (objects of kind "terrain") in the document; null when there is none.</summary>
	public static FloraTerrain FindBuilt(RhinoDoc doc)
	{
		List<RhinoObject> objs = RhinoBuilders.AllObjects(doc).Where((RhinoObject o) => o.Attributes.GetUserString("Terra.Kind") == "terrain").ToList();
		return objs.Count == 0 ? null : FromObjects(doc, objs);
	}

	public static FloraTerrain FromObjects(RhinoDoc doc, IEnumerable<RhinoObject> objects)
	{
		FloraTerrain t = new FloraTerrain();
		RhinoObject first = null;
		foreach (RhinoObject o in objects)
		{
			Mesh m = MeshOf(o);
			if (m == null)
			{
				continue;
			}
			t.Meshes.Add(m);
			t.Box.Union(m.GetBoundingBox(true));
			if (first == null)
			{
				first = o;
			}
		}
		if (t.Meshes.Count == 0)
		{
			t.Dispose();
			return null;
		}
		if (!string.IsNullOrEmpty(first.Attributes.GetUserString("Terra.JobId")))
		{
			t.Stamp = RhinoStamp.FromObject(first);
			(double lon, double lat) = LonLatOf(doc, first.Attributes.GetUserString("Terra.JobId"), t.Box);
			t.Latitude = lat;
			t.Longitude = lon;
		}
		return t;
	}

	private static (double Lon, double Lat) LonLatOf(RhinoDoc doc, string jobId, BoundingBox box)
	{
		try
		{
			string crs = doc.Strings.GetValue("Terra.SourceCrs");
			if (string.IsNullOrEmpty(crs))
			{
				return (double.NaN, double.NaN);
			}
			string json = doc.Strings.GetValue("Terra.Transform." + jobId) ?? doc.Strings.GetValue("Terra.Transform");
			ModelTransform tr = string.IsNullOrEmpty(json) ? new ModelTransform() : System.Text.Json.JsonSerializer.Deserialize<ModelTransform>(json);
			Point3d c = box.Center;
			var (x, y, z) = tr.Invert(c.X, c.Y, c.Z);
			var (lon, lat) = Terra.Geodesy.ModelCrs.ToLonLat(crs, x, y);
			return (Math.Abs(lat) <= 90) ? (lon, lat) : (double.NaN, double.NaN);
		}
		catch (Exception)
		{
			return (double.NaN, double.NaN);
		}
	}

	/// <summary>Longitude to use for a document: terrain location, then the document's earth anchor point; NaN when unknown. With the latitude it gives the climate class of the place (world map).</summary>
	public static double SiteLongitude(RhinoDoc doc, FloraTerrain terrain)
	{
		EarthAnchorPoint anchor = doc.EarthAnchorPoint;
		return FloraSite.Longitude(double.NaN, terrain == null ? double.NaN : terrain.Longitude, anchor.EarthBasepointLongitude, anchor.EarthBasepointLatitude);
	}

	/// <summary>Latitude to use for a document: terrain location, then the document's earth anchor point; NaN when unknown.</summary>
	public static double SiteLatitude(RhinoDoc doc, FloraTerrain terrain, double settingLatitude)
	{
		EarthAnchorPoint anchor = doc.EarthAnchorPoint;
		return FloraSite.Latitude(settingLatitude, terrain == null ? double.NaN : terrain.Latitude, anchor.EarthBasepointLatitude, anchor.EarthBasepointLongitude);
	}
}
