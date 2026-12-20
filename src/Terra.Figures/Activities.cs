using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Figures;

public sealed class ActivityResult
{
	public Pose Pose;

	public List<Prop> Props = new List<Prop>();

	/// <summary>Largest remaining error of any goal the solver was asked to meet, in metres.</summary>
	public double Residual;

	/// <summary>Height of the lowest foot above the ground in flight phases (0 on the ground).</summary>
	public double Airborne;

	/// <summary>Contact markers that carry the body in a static pose (used by the balance check).</summary>
	public List<string> Supports = new List<string>();

	/// <summary>True for poses that are held still (so the centre of mass must lie over the support).</summary>
	public bool Static;

	/// <summary>True when the body rests on its own surface (lying, sitting on the ground): the figure is lowered until it touches the floor.</summary>
	public bool SettleOnMesh;

	/// <summary>Finger curl per hand, 0 = open, 1 = fist (index 0 right, 1 left).</summary>
	public double[] Curl = { 0.25, 0.25 };

	/// <summary>Index finger stretched out (pointing).</summary>
	public bool[] IndexOut = { false, false };

	/// <summary>Number of goals and how many the solver reached within 5 mm.</summary>
	public int Goals;

	public string Note = "";
}

public static class ActivityRules
{
	/// <summary>Activities a figure of this age can plausibly do; others are replaced (with a message) by the nearest possible one.</summary>
	public static FigureActivity Allowed(double age, FigureActivity a)
	{
		if (age < 1.0)
		{
			switch (a)
			{
			case FigureActivity.LieBack:
			case FigureActivity.SitGround:
				return a;
			default:
				return FigureActivity.LieBack;
			}
		}
		if (age < 2.0)
		{
			switch (a)
			{
			case FigureActivity.Run:
			case FigureActivity.Jog:
			case FigureActivity.Jump:
			case FigureActivity.Dance:
			case FigureActivity.YogaTree:
			case FigureActivity.TypeLaptop:
			case FigureActivity.PhoneText:
			case FigureActivity.PhoneCall:
			case FigureActivity.Photograph:
			case FigureActivity.TieShoe:
			case FigureActivity.CarryBag:
			case FigureActivity.KickBall:
			case FigureActivity.ThrowBall:
			case FigureActivity.CatchBall:
			case FigureActivity.Stretch:
			case FigureActivity.ArmsCrossed:
			case FigureActivity.HandsInPockets:
			case FigureActivity.ReadSitting:
			case FigureActivity.ReadStanding:
				return FigureActivity.SitGround;
			case FigureActivity.SitChair:
			case FigureActivity.SitBench:
				return FigureActivity.SitGround;
			}
		}
		if (age < 4.0)
		{
			switch (a)
			{
			case FigureActivity.TypeLaptop:
			case FigureActivity.PhoneText:
			case FigureActivity.YogaTree:
				return FigureActivity.Stand;
			}
		}
		return a;
	}

	public static string Label(FigureActivity a, bool french)
	{
		string key = "fig.activity." + a;
		IReadOnlyDictionary<string, string> t = Localization.Table(french ? "fr" : "en");
		return t.TryGetValue(key, out string v) && v.Length > 0 ? v : a.ToString();
	}

	/// <summary>Activities that hold the figure still (a balance check applies).</summary>
	public static bool IsStatic(FigureActivity a)
	{
		switch (a)
		{
		case FigureActivity.Walk:
		case FigureActivity.Run:
		case FigureActivity.Jog:
		case FigureActivity.KickBall:
		case FigureActivity.ThrowBall:
		case FigureActivity.CatchBall:
		case FigureActivity.Jump:
		case FigureActivity.Dance:
			return false;
		default:
			return true;
		}
	}
}
