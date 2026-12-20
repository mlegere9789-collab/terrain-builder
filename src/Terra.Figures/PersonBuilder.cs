using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Figures;

/// <summary>A built person: settings, size, skeleton, solved pose and mesh.</summary>
public sealed class PersonFigure
{
	public FigurePersonOptions Spec;

	public FigureDetail Detail;

	public BodyMeasures Measures;

	public HumanBody Body;

	public Pose Pose;

	public WorldPose World;

	public List<Prop> Props = new List<Prop>();

	public FigureMesh Mesh;

	public List<Msg> Messages = new List<Msg>();

	public double IkResidual;

	public double Airborne;

	public ActivityResult Activity;
}

public static class PersonBuilder
{
	public static PersonFigure Build(FigurePersonOptions spec, FigureDetail detail = FigureDetail.Medium, bool bare = false, bool includeProps = true)
	{
		PersonFigure f = new PersonFigure { Detail = detail };
		f.Spec = PersonSpecs.Normalize(spec, f.Messages);
		f.Measures = Anthropometry.Measure(f.Spec.Age, f.Spec.Sex, f.Spec.HeightCm, f.Spec.HeightPercentile, f.Spec.BuildPercentile, f.Spec.PopulationScale);
		f.Body = HumanRig.Build(f.Measures);
		ActivityResult act = ActivitySolver.Solve(f.Body, f.Spec);
		f.Activity = act;
		f.Pose = act.Pose;
		f.IkResidual = act.Residual;
		f.Airborne = act.Airborne;
		f.World = f.Body.Rig.Forward(f.Pose);
		if (act.SettleOnMesh)
		{
			// the body rests on itself (lying, sitting on the floor): lower it until its surface touches z = 0
			FigureMesh low = HumanMesher.Mesh(f.Body, f.World, f.Spec, FigureDetail.Low, null, true);
			low.Bounds(out V3 lo, out V3 hi);
			f.Pose.Root = new V3(f.Pose.Root.X, f.Pose.Root.Y, f.Pose.Root.Z - lo.Z);
			f.World = f.Body.Rig.Forward(f.Pose);
		}
		if (includeProps)
		{
			f.Props = act.Props;
		}
		f.Mesh = HumanMesher.Mesh(f.Body, f.World, f.Spec, detail, f.Props, bare, act);
		f.Messages.Add(FigureMessages.I1335(f.Mesh.TriangleCount, f.Mesh.Shells.Count));
		return f;
	}
}
