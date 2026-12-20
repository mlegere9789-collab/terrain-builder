using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Cy = Terra.City;
using Terra.Core;

namespace Terra.Render;

/// <summary>What the render commands show.</summary>
public enum SourceKind
{
	/// <summary>The built-in demo scene.</summary>
	Demo,
	/// <summary>A city file written by `terra city --out` (or the city commands), standing on a flat ground.</summary>
	City,
}

/// <summary>Builds a scene from a source for a place, a moment, a quality and a view: the one entry the command line and the Rhino commands share for scenes that do not come from the open document.</summary>
public static class SceneSource
{
	public static RenderScene Build(SourceKind kind, string cityFile, PlaceRequest place, QualityPlan plan, ViewKind view, double azimuthDeg, bool snow, int seed, List<Msg> messages)
	{
		RenderScene scene;
		if (kind == SourceKind.City)
		{
			scene = FromCity(cityFile, place, plan, messages);
		}
		else
		{
			scene = DemoScene.Build(place, plan, new DemoOptions { Seed = seed, Snow = snow }, messages);
		}
		if (scene.Instances.Count > 0)
		{
			if (kind == SourceKind.City)
			{
				SeasonLook.ApplyGrassTint(scene);
				SeasonLook.MatchGround(scene);
				SeasonLook.ApplySnow(scene, snow);
			}
			scene.Camera = CameraPlanner.Frame(scene, view, azimuthDeg, (double)plan.Width / plan.Height);
		}
		return scene;
	}

	private static Cy.Pt? CentreOf(Cy.CityModel model)
	{
		double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
		foreach (Cy.CityObject o in model.Objects)
		{
			foreach (Cy.Pt p in o.Footprint.Outer)
			{
				x0 = Math.Min(x0, p.X);
				y0 = Math.Min(y0, p.Y);
				x1 = Math.Max(x1, p.X);
				y1 = Math.Max(y1, p.Y);
			}
		}
		return x0 > x1 ? (Cy.Pt?)null : new Cy.Pt((x0 + x1) / 2.0, (y0 + y1) / 2.0);
	}

	/// <summary>Reads a city file and puts its buildings on a flat ground that extends 80 metres beyond them.</summary>
	public static RenderScene FromCity(string file, PlaceRequest place, QualityPlan plan, List<Msg> messages)
	{
		RenderScene scene = new RenderScene { Name = Path.GetFileNameWithoutExtension(file) };
		Cy.CityModel model;
		try
		{
			model = Cy.CityModelIo.FromJson(File.ReadAllText(file, Encoding.UTF8));
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Text.Json.JsonException || ex is InvalidDataException)
		{
			throw new TerraException(RenderMessages.E1094(ex.Message));
		}
		// no typed place: the place is found from the coordinate system and the position of the model (nothing is assumed)
		PlaceRequest where = place;
		if (!place.HasPosition)
		{
			where = place.Clone();
			Cy.Pt? c = CentreOf(model);
			if (!string.IsNullOrWhiteSpace(model.Crs) && c.HasValue)
			{
				where.StampCrs = model.Crs;
				double unit = model.HorizontalToMetre > 0.0 ? model.HorizontalToMetre : 1.0;
				where.StampX = (model.OriginX + c.Value.X) / unit;
				where.StampY = (model.OriginY + c.Value.Y) / unit;
				where.NorthFromStamp = !place.NorthTyped;
			}
		}
		if (!where.HasPosition && string.IsNullOrWhiteSpace(where.StampCrs))
		{
			throw new TerraException(RenderInputMessages.E1152(Path.GetFileName(file)));
		}
		SunPlacing sp = SunPlacing.Apply(scene, where);
		if (messages != null)
		{
			messages.AddRange(sp.Messages);
		}
		if (!sp.Ok)
		{
			if (!place.HasPosition)
			{
				// the coordinate system of the file could not give a place
				throw new TerraException(RenderInputMessages.E1152(Path.GetFileName(file) + " (" + model.Crs + ")"));
			}
			return scene;
		}
		SceneBuilder b = new SceneBuilder(scene, Math.Max(16, plan.TextureSize == 0 ? 64 : plan.TextureSize), plan.TextureSize > 0);
		double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue, z0 = double.MaxValue;
		foreach (Cy.CityObject o in model.Objects)
		{
			foreach (Cy.Pt p in o.Footprint.Outer)
			{
				x0 = Math.Min(x0, p.X);
				y0 = Math.Min(y0, p.Y);
				x1 = Math.Max(x1, p.X);
				y1 = Math.Max(y1, p.Y);
			}
			z0 = Math.Min(z0, o.BaseZ);
		}
		if (model.Objects.Count == 0 || x0 > x1)
		{
			return scene;
		}
		double pad = 80.0;
		double cell = Math.Max(4.0, Math.Max(x1 - x0, y1 - y0) / 40.0);
		int nx = (int)Math.Ceiling((x1 - x0 + 2 * pad) / cell), ny = (int)Math.Ceiling((y1 - y0 + 2 * pad) / cell);
		b.AddTerrain("ground", x0 - pad, y0 - pad, cell, nx, ny, (x, y) => z0 - 0.05, "grass-lawn");
		b.AddGroundPlane(z0 - 0.07, 20000.0);
		b.AddCity(model, new CityLook { Windows = plan.Windows });
		return scene;
	}
}
