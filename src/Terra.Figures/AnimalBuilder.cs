using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Figures;

public sealed class AnimalFigure
{
	public FigureAnimalOptions Spec;

	public FigureDetail Detail;

	public AnimalBody Body;

	public Pose Pose;

	public WorldPose World;

	public FigureMesh Mesh;

	public List<Msg> Messages = new List<Msg>();

	public double Residual;

	public double Airborne;

	public AnimalPose ActualPose;
}

public static class AnimalBuilder
{
	public static FigureAnimalOptions Clone(FigureAnimalOptions s)
	{
		return new FigureAnimalOptions { Species = s.Species, Pose = s.Pose, SizeScale = s.SizeScale, Maturity = s.Maturity, CoatColour = s.CoatColour, SecondaryColour = s.SecondaryColour, Phase = s.Phase, FacingDeg = s.FacingDeg };
	}

	public static FigureAnimalOptions Normalize(FigureAnimalOptions input, List<Msg> messages)
	{
		FigureAnimalOptions s = Clone(input);
		s.SizeScale = Fix(messages, "Figures.Animal.SizeScale", s.SizeScale, 0.4, 1.8);
		s.Maturity = Fix(messages, "Figures.Animal.Maturity", s.Maturity, 0, 1);
		s.Phase = Fix(messages, "Figures.Animal.Phase", s.Phase, 0, 1);
		s.FacingDeg = Fix(messages, "Figures.Animal.FacingDeg", s.FacingDeg, -360, 360);
		if (!FigureColours.TryParse(s.CoatColour, out int _))
		{
			throw new TerraException(FigureMessages.E1320("Figures.Animal.CoatColour", s.CoatColour ?? ""));
		}
		if (!FigureColours.TryParse(s.SecondaryColour, out int _))
		{
			throw new TerraException(FigureMessages.E1320("Figures.Animal.SecondaryColour", s.SecondaryColour ?? ""));
		}
		AnimalPose ok = AnimalCatalog.Allowed(s.Species, s.Pose);
		if (ok != s.Pose)
		{
			messages.Add(FigureMessages.W1331(FigureLabels.Pose(s.Pose) + " (" + FigureLabels.Species(s.Species) + ")", FigureLabels.Pose(ok)));
			s.Pose = ok;
		}
		return s;
	}

	private static double Fix(List<Msg> messages, string setting, double v, double lo, double hi)
	{
		if (double.IsNaN(v) || double.IsInfinity(v))
		{
			throw new TerraException(FigureMessages.E1320(setting, v.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
		}
		double c = M.Clamp(v, lo, hi);
		if (c != v)
		{
			messages.Add(FigureMessages.W1330(setting, v, c));
		}
		return c;
	}

	public static string Key(FigureAnimalOptions s, FigureDetail detail)
	{
		return string.Join("|", "A1", detail, s.Species, s.Pose, M.R(Math.Round(s.SizeScale, 3)), M.R(Math.Round(s.Maturity, 3)), FigureColours.TryParse(s.CoatColour, out int c1) ? FigureColours.Hex(c1) : s.CoatColour, FigureColours.TryParse(s.SecondaryColour, out int c2) ? FigureColours.Hex(c2) : s.SecondaryColour, M.R(Math.Round(s.Phase, 3)));
	}

	public static AnimalFigure Build(FigureAnimalOptions spec, FigureDetail detail = FigureDetail.Medium, long seed = 1)
	{
		AnimalFigure f = new AnimalFigure { Detail = detail };
		f.Spec = Normalize(spec, f.Messages);
		f.ActualPose = f.Spec.Pose;
		f.Body = AnimalRig.Build(f.Spec);
		AnimalPoseResult pr = AnimalPoser.Solve(f.Body, f.Spec.Pose, f.Spec.Phase);
		f.Pose = pr.Pose;
		f.Residual = pr.Residual;
		f.Airborne = pr.Airborne;
		f.World = f.Body.Rig.Forward(f.Pose);
		if (pr.SettleOnMesh)
		{
			FigureMesh low = AnimalMesher.Mesh(f.Body, f.World, f.Spec, FigureDetail.Low, seed);
			low.Bounds(out V3 lo, out V3 hi);
			f.Pose.Root = new V3(f.Pose.Root.X, f.Pose.Root.Y, f.Pose.Root.Z - lo.Z + pr.Airborne);
			f.World = f.Body.Rig.Forward(f.Pose);
		}
		else if (pr.WaterShare > 0)
		{
			FigureMesh low = AnimalMesher.Mesh(f.Body, f.World, f.Spec, FigureDetail.Low, seed);
			ShellInfo body = low.Shells.First(s => s.Name == "Body");
			double bodyMin = double.MaxValue, bodyMax = double.MinValue;
			for (int t = body.FirstTriangle; t < body.FirstTriangle + body.TriangleCount; t++)
			{
				for (int k = 0; k < 3; k++)
				{
					double z = low.Vertex(low.Triangles[t * 3 + k]).Z;
					bodyMin = Math.Min(bodyMin, z);
					bodyMax = Math.Max(bodyMax, z);
				}
			}
			// the waterline is z = 0: lower the bird until WaterShare of the height of its body is under it
			double dz = -(bodyMin + pr.WaterShare * (bodyMax - bodyMin));
			f.Pose.Root = new V3(f.Pose.Root.X, f.Pose.Root.Y, f.Pose.Root.Z + dz);
			f.World = f.Body.Rig.Forward(f.Pose);
		}
		f.Mesh = AnimalMesher.Mesh(f.Body, f.World, f.Spec, detail, seed);
		f.Messages.Add(FigureMessages.I1335(f.Mesh.TriangleCount, f.Mesh.Shells.Count));
		return f;
	}
}
