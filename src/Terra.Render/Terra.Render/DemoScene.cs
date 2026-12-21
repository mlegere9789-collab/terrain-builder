using System;
using System.Collections.Generic;
using Cy = Terra.City;
using Fg = Terra.Figures;
using Fl = Terra.Flora;
using Terra.Core;

namespace Terra.Render;

/// <summary>What the built-in demo scene contains: a rolling terrain with a road, a few buildings, trees that suit the climate of the place, and people. It works for any latitude and is what the render commands show when nothing is selected.</summary>
public sealed class DemoOptions
{
	public int Seed { get; set; } = 1;

	public double SizeMetres { get; set; } = 240.0;

	public int Buildings { get; set; } = 6;

	public int Trees { get; set; } = 36;

	public int People { get; set; } = 8;

	/// <summary>Terrain cell size in metres; 0 chooses from the quality.</summary>
	public double Cell { get; set; }

	public bool Snow { get; set; } = true;
}

public static class DemoScene
{
	public static double Hill(double x, double y)
	{
		double r2 = (x * x + y * y) / (70.0 * 70.0);
		return 7.0 * Math.Exp(-r2) + 1.2 * Math.Sin(x * 0.045 + 1.0) * Math.Cos(y * 0.05) + 0.4 * Math.Sin(x * 0.17) * Math.Sin(y * 0.13);
	}

	/// <summary>The ground of the demo: the hill, tapering to level ground at the edge so that the terrain joins the far ground without a step.</summary>
	public static double Ground(double x, double y, double half)
	{
		double edge = Math.Max(Math.Abs(x), Math.Abs(y));
		double w = 1.0 - Rm.Smooth(0.62 * half, 0.98 * half, edge);
		return Hill(x, y) * w;
	}

	/// <summary>Builds the demo scene for a place and moment at the quality plan. Messages are returned in <paramref name="messages"/>.</summary>
	public static RenderScene Build(PlaceRequest place, QualityPlan plan, DemoOptions o, List<Msg> messages)
	{
		o = o ?? new DemoOptions();
		RenderScene scene = new RenderScene { Name = "Demo scene" };
		SunPlacing sp = SunPlacing.Apply(scene, place);
		if (messages != null)
		{
			messages.AddRange(sp.Messages);
		}
		if (!sp.Ok)
		{
			return scene;
		}
		SceneBuilder b = new SceneBuilder(scene, Math.Max(16, plan.TextureSize == 0 ? 64 : plan.TextureSize), plan.TextureSize > 0);
		Rng rng = new Rng((ulong)o.Seed, 77);
		double half = o.SizeMetres * 0.5;
		Func<double, double, double> H = (px, py) => Ground(px, py, half);
		double cell = o.Cell > 0 ? o.Cell : (plan.Preset == QualityPreset.Draft ? 6.0 : (plan.Preset == QualityPreset.Good ? 3.0 : 2.0));
		int n = (int)Math.Round(o.SizeMetres / cell);
		b.AddTerrain("terrain", -half, -half, cell, n, n, H, "grass-lawn");
		b.AddGroundPlane(-0.03, 20000.0);
		// a road across the middle, a little above the ground so the two never fight
		double roadHalf = 3.5;
		int rm = b.Bank.FromLibrary("asphalt-new");
		SceneMesh road = Prims.HeightField("road", -half, -roadHalf - 40.0, Math.Min(cell, 3.0), (int)Math.Round(o.SizeMetres / Math.Min(cell, 3.0)), (int)Math.Round(2 * roadHalf / Math.Min(cell, 3.0)), (x, y) => H(x, y) + 0.04, rm, SceneKind.Other);
		scene.AddObject(road, "road");
		// buildings south of the road, on the gentle slope
		Cy.CityModel city = new Cy.CityModel { Name = "demo" };
		RoofKind[] kinds = { RoofKind.Gable, RoofKind.Hip, RoofKind.Flat, RoofKind.Gable, RoofKind.Shed, RoofKind.Flat };
		for (int i = 0; i < o.Buildings; i++)
		{
			double w = 9.0 + 8.0 * rng.NextDouble(), d = 8.0 + 6.0 * rng.NextDouble();
			double cx = -half * 0.7 + (i + 0.5) * (o.SizeMetres * 0.7 / Math.Max(1, o.Buildings)) + 8.0 * (rng.NextDouble() - 0.5);
			double cy = -62.0 - 14.0 * rng.NextDouble();
			double baseZ = H(cx, cy) - 0.3;
			double h = 6.0 + 9.0 * rng.NextDouble();
			Cy.Polygon fp = new Cy.Polygon(new[] { new Cy.Pt(cx - w / 2, cy - d / 2), new Cy.Pt(cx + w / 2, cy - d / 2), new Cy.Pt(cx + w / 2, cy + d / 2), new Cy.Pt(cx - w / 2, cy + d / 2) });
			RoofKind rk = kinds[i % kinds.Length];
			Cy.RoofSpec roof = rk == RoofKind.Flat ? Cy.RoofSpec.Flat(baseZ + h, "parametric") : Cy.RoofFactory.Make(rk == RoofKind.Gable ? Cy.RoofType.Gable : (rk == RoofKind.Hip ? Cy.RoofType.Hip : Cy.RoofType.Shed), fp, baseZ + h, 30.0);
			city.Objects.Add(new Cy.CityObject { Id = "B" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), Kind = Cy.CityKind.Building, Footprint = fp, BaseZ = baseZ, Roof = roof });
		}
		b.AddCity(city, new CityLook { Windows = plan.Windows });
		// trees that suit the climate
		string zone = Fl.Koppen.ZoneAt(place.Latitude, place.Longitude);   // "" (open sea or no longitude): no class, every species of the list is offered (fix round Q: the class is never guessed from the latitude)
		List<Fl.TreeSpecies> species = Fl.SpeciesAdvisor.Recommend(zone, null, 40.0);
		if (species.Count == 0)
		{
			species = new List<Fl.TreeSpecies>(Fl.SpeciesLibrary.All);
		}
		int pick = Math.Min(4, species.Count);
		for (int i = 0; i < o.Trees; i++)
		{
			double x = (rng.NextDouble() * 2 - 1) * half * 0.9, y = (rng.NextDouble() * 2 - 1) * half * 0.9;
			if (Math.Abs(y + 40.0) < 14.0 || (y < -50.0 && y > -90.0 && Math.Abs(x) < half * 0.75))
			{
				y = 20.0 + rng.NextDouble() * half * 0.7;
			}
			Fl.TreeSpecies sp0 = species[(int)(rng.NextDouble() * pick) % pick];
			double height = sp0.HeightTypical * (0.6 + 0.5 * rng.NextDouble());
			double dist = Math.Sqrt(x * x + y * y);
			Fl.TreeLod lod = plan.Preset == QualityPreset.Draft ? (dist < 50 ? Fl.TreeLod.Low : Fl.TreeLod.Proxy) : (plan.Preset == QualityPreset.Good ? (dist < 60 ? Fl.TreeLod.Medium : Fl.TreeLod.Low) : (dist < 60 ? Fl.TreeLod.High : Fl.TreeLod.Medium));
			Fl.TreeSpec spec = new Fl.TreeSpec { SpeciesId = sp0.Id, Height = Math.Round(height, 1), Seed = (ulong)(1 + i % 4), Lod = lod, Date = place.Local.Date, Latitude = place.Latitude };
			b.AddTree(spec, x, y, H(x, y), 360.0 * rng.NextDouble());
		}
		// people on the road edge and in front of the first building
		for (int i = 0; i < o.People; i++)
		{
			FigurePersonOptions po = new FigurePersonOptions { Age = 8 + 70 * rng.NextDouble(), SkinShade = rng.NextDouble(), Activity = i % 3 == 0 ? FigureActivity.Walk : FigureActivity.Stand, TopColour = new[] { "Blue", "Red", "Green", "Yellow" }[i % 4] };
			Fg.PersonFigure pf = Fg.PersonBuilder.Build(po, FigureDetail.Low);
			int mesh = b.FigureMesh(pf.Mesh, "person" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
			double x = -30.0 + i * 8.0 + 3.0 * rng.NextDouble(), y = -roadHalf - 1.5 - 3.0 * rng.NextDouble() - 40.0 + 40.0 * 0.0;
			b.AddFigure(mesh, x, y, H(x, y), 360.0 * rng.NextDouble(), 1.0);
		}
		SeasonLook.ApplyGrassTint(scene);
		SeasonLook.MatchGround(scene);
		if (o.Snow)
		{
			SeasonLook.ApplySnow(scene, true);
		}
		scene.Camera = CameraPlanner.Frame(scene, ViewKind.Aerial, 215.0, (double)plan.Width / plan.Height);
		return scene;
	}

	private enum RoofKind
	{
		Flat,
		Gable,
		Hip,
		Shed,
	}
}
