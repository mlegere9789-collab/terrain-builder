using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Flora;

/// <summary>Everything the planting command collected, in metres.</summary>
public sealed class PlantingInput
{
	public FloraSettings Settings;

	/// <summary>Outline of the area (random and grid patterns) or the line to plant along (row pattern); empty in point mode.</summary>
	public List<Vec2> Outline = new List<Vec2>();

	public List<List<Vec2>> Holes = new List<List<Vec2>>();

	/// <summary>Individual points (point mode); each becomes one tree.</summary>
	public List<Vec2> Points = new List<Vec2>();

	/// <summary>Ground height in metres at (x, y); NaN = no terrain there; null = flat.</summary>
	public Func<double, double, double> Ground;

	/// <summary>NaN = not given (refused: no place is assumed).</summary>
	public double Latitude = double.NaN;

	/// <summary>NaN = not given: the climate check then needs the zone setting (the zone is never guessed from the latitude).</summary>
	public double Longitude = double.NaN;

	public DateTime Today = DateTime.Today;

	public ulong Seed = 1;
}

public sealed class PlantingPlan
{
	public List<PlantRequest> Requests = new List<PlantRequest>();

	public BlockPlan Blocks;

	public BlockSettings BlockSettings;

	public List<Msg> Messages = new List<Msg>();

	/// <summary>Trees asked for that were not placed (no room or no ground).</summary>
	public int Skipped;
}

public static class Planting
{
	public static PlantingPlan Plan(PlantingInput input)
	{
		FloraSettings s = input.Settings;
		TreeSpecies sp = SpeciesLibrary.Find(s.Get("Tree.Species"));
		if (sp == null)
		{
			throw FloraErrors.Of(FloraMessages.UnknownSpecies(s.Get("Tree.Species")));
		}
		double height = s.Num("Tree.Height");
		PlantingPlan plan = new PlantingPlan();
		string pattern = s.Get("Tree.Pattern");
		int count = s.Int("Tree.Count");
		int max = s.Int("Tree.MaxInstances");
		TreePlacer.Mix mix = new TreePlacer.Mix().Add(sp.Id, 1.0);
		mix.BaseHeight = height;
		bool varied = input.Points.Count == 0 && count > 1;
		mix.HeightFactorMin = varied ? 0.85 : 1.0;
		mix.HeightFactorMax = varied ? 1.1 : 1.0;
		IList<IList<Vec2>> holes = input.Holes.Select((List<Vec2> h) => (IList<Vec2>)h).ToList();
		if (input.Points.Count > 0)
		{
			Rng rng = new Rng(input.Seed);
			foreach (Vec2 p in input.Points)
			{
				double z = input.Ground == null ? 0.0 : input.Ground(p.X, p.Y);
				if (!FM.Finite(z))
				{
					plan.Skipped++;
					continue;
				}
				PlantRequest r = new PlantRequest();
				r.SpeciesId = sp.Id;
				r.Position = new Vec3(p.X, p.Y, z);
				r.Height = height;
				r.RotationDeg = rng.Range(0, 360);
				r.Tag = "point";
				plan.Requests.Add(r);
			}
			if (plan.Requests.Count == 0)
			{
				throw FloraErrors.Of(FloraMessages.NoGround("tree"));
			}
		}
		else
		{
			TreePlacer.Result res;
			if (pattern == "row")
			{
				res = TreePlacer.Row(input.Outline, s.Num("Tree.Spacing"), mix, input.Seed, input.Ground);
			}
			else if (pattern == "grid")
			{
				res = TreePlacer.Grid(input.Outline, holes, s.Num("Tree.Spacing"), mix, input.Seed, input.Ground);
			}
			else
			{
				res = TreePlacer.Scatter(input.Outline, holes, count, mix, input.Seed, s.Num("Tree.MinSpacingFactor"), input.Ground);
			}
			plan.Requests.AddRange(res.Trees);
			plan.Skipped = res.Skipped;
			if (plan.Requests.Count == 0)
			{
				throw FloraErrors.Of(FloraMessages.NoGround("area"));
			}
			if (pattern == "random" && res.Skipped > 0)
			{
				plan.Messages.Add(FloraMessages.SkippedOverlap(res.Skipped));
			}
		}
		if (plan.Requests.Count > max)
		{
			throw FloraErrors.Of(FloraMessages.TooManyInstances(plan.Requests.Count, max));
		}
		if (!FM.Finite(input.Latitude) || Math.Abs(input.Latitude) > 90.0)
		{
			throw FloraErrors.Of(FloraMessages.NoLatitude());
		}
		if (s.Bool("Tree.ClimateCheck"))
		{
			string zone = FloraSite.Zone(s.Get("Lawn.ClimateZone"), input.Latitude, input.Longitude);
			if (SpeciesAdvisor.Rate(sp, zone) == Suitability.None)
			{
				plan.Messages.Add(FloraMessages.Unsuitable(sp, zone));
			}
		}
		if (height > sp.HeightMax * 1.1 || height < sp.HeightMin * 0.1)
		{
			plan.Messages.Add(FloraMessages.HeightUnusual(sp, height));
		}
		int crowded = TreePlacer.CountCrowded(plan.Requests);
		if (crowded > 0)
		{
			plan.Messages.Add(FloraMessages.CrowdWarning(crowded));
		}
		plan.BlockSettings = s.ToBlockSettings(input.Latitude, input.Today);
		plan.BlockSettings.BaseSeed = input.Seed;
		plan.Blocks = BlockPlanner.Plan(plan.Requests, plan.BlockSettings);
		plan.Messages.AddRange(plan.Blocks.Messages);
		plan.Messages.Add(FloraMessages.BlocksReused(plan.Requests.Count, plan.Blocks.Blocks.Count));
		return plan;
	}
}
