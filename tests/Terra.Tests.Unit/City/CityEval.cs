using System;
using System.Collections.Generic;
using System.Linq;
using Terra.City;

namespace Terra.Tests.City;

/// <summary>Compares a city result to the truth of a synthetic scene.</summary>
public sealed class CityEval
{
	public sealed class Match
	{
		public TruthObject Truth;
		public CityObject Found;
		public double Iou;
		public double TopError;
		public double BaseError;
		public bool RoofOk;
		public bool KindOk;
	}

	public List<Match> Matches = new List<Match>();
	public List<CityObject> Extra = new List<CityObject>();

	public static CityEval Compare(SynthScene scene, CityModel model, double iouStep = 0.2)
	{
		CityEval ev = new CityEval();
		HashSet<string> used = new HashSet<string>();
		foreach (TruthObject t in scene.Truth)
		{
			Match m = new Match { Truth = t };
			CityObject best = null;
			double bi = 0.0;
			foreach (CityObject o in model.Objects)
			{
				if (used.Contains(o.Id))
				{
					continue;
				}
				double iou = Score(t, o, iouStep);
				if (iou > bi)
				{
					bi = iou;
					best = o;
				}
			}
			if (best != null && bi > 0.2)
			{
				used.Add(best.Id);
				m.Found = best;
				m.Iou = bi;
				m.KindOk = best.Kind == t.Kind;
				m.TopError = best.TopZ - t.TopZ;
				m.BaseError = best.BaseZ - t.BaseZ;
				m.RoofOk = best.Roof.Type == t.Roof;
			}
			ev.Matches.Add(m);
		}
		ev.Extra = model.Objects.Where((CityObject o) => !used.Contains(o.Id)).ToList();
		return ev;
	}

	private static double Score(TruthObject t, CityObject o, double step)
	{
		if (t.Footprint == null)
		{
			if (o.Line == null || o.Line.Length < 2)
			{
				return 0.0;
			}
			double len = t.Line[0].Dist(t.Line[1]);
			double e1 = t.Line[0].Dist(o.Line[0]) + t.Line[1].Dist(o.Line[1]);
			double e2 = t.Line[0].Dist(o.Line[1]) + t.Line[1].Dist(o.Line[0]);
			double e = Math.Min(e1, e2) / 2.0;
			return Math.Max(0.0, 1.0 - e / Math.Max(1.0, len * 0.25));
		}
		Polygon a = t.Footprint ?? LineBox(t);
		return Poly.RasterIou(a, o.Footprint, step);
	}

	public static Polygon LineBox(TruthObject t)
	{
		Pt a = t.Line[0];
		Pt b = t.Line[1];
		double l = a.Dist(b);
		Pt n = new Pt(-(b.Y - a.Y) / l * Math.Max(t.Thickness, 0.5) / 2.0, (b.X - a.X) / l * Math.Max(t.Thickness, 0.5) / 2.0);
		return new Polygon(new Pt[4] { new Pt(a.X - n.X, a.Y - n.Y), new Pt(b.X - n.X, b.Y - n.Y), new Pt(b.X + n.X, b.Y + n.Y), new Pt(a.X + n.X, a.Y + n.Y) });
	}
}
