using System;
using System.Collections.Generic;

namespace Terra.Flora;

/// <summary>A parametric L-system symbol: a letter and up to three numeric parameters.</summary>
public struct Sym
{
	public char C;

	public double A;

	public double B;

	public double D;

	public Sym(char c, double a = 0, double b = 0, double d = 0)
	{
		C = c;
		A = a;
		B = b;
		D = d;
	}

	public override string ToString()
	{
		return C + "(" + FM.Inv(A) + "," + FM.Inv(B) + "," + FM.Inv(D) + ")";
	}
}

public delegate void LRule(Sym s, Rng rng, List<Sym> output);

/// <summary>Parametric stochastic L-system: symbols without a rule are copied unchanged.</summary>
public sealed class LSystem
{
	private readonly Dictionary<char, LRule> _rules = new Dictionary<char, LRule>();

	public int MaxSymbols { get; set; } = 400000;

	public LSystem Rule(char c, LRule rule)
	{
		_rules[c] = rule;
		return this;
	}

	public List<Sym> Derive(IEnumerable<Sym> axiom, int iterations, Rng rng)
	{
		List<Sym> cur = new List<Sym>(axiom);
		for (int it = 0; it < iterations; it++)
		{
			List<Sym> next = new List<Sym>(cur.Count * 2);
			bool changed = false;
			foreach (Sym s in cur)
			{
				LRule r;
				if (_rules.TryGetValue(s.C, out r))
				{
					r(s, rng, next);
					changed = true;
				}
				else
				{
					next.Add(s);
				}
				if (next.Count > MaxSymbols)
				{
					throw new InvalidOperationException("L-system exceeded " + MaxSymbols.ToString(System.Globalization.CultureInfo.InvariantCulture) + " symbols");
				}
			}
			cur = next;
			if (!changed)
			{
				break;
			}
		}
		return cur;
	}

	/// <summary>Renders the symbols as text (letters only with parameters), used for tests and debugging.</summary>
	public static string Text(IEnumerable<Sym> syms)
	{
		System.Text.StringBuilder sb = new System.Text.StringBuilder();
		foreach (Sym s in syms)
		{
			sb.Append(s.C);
		}
		return sb.ToString();
	}
}

/// <summary>3D turtle interpretation of an L-system string into a tree skeleton.
/// F(length): grow a segment; f(length): move without growing; +/- yaw, &amp;/^ pitch, \ and / roll (A = degrees);
/// [ ] push/pop; T(e): bend the heading towards gravity by e (droop); U(e): bend upwards; L: foliage point; P(size, side): palm leaflet marker (frond nodes).</summary>
public static class Turtle
{
	private sealed class State
	{
		public Vec3 P;

		public Vec3 H;

		public Vec3 L;

		public Vec3 U;

		public int Node;

		public bool Frond;
	}

	public static TreeSkeleton Interpret(IEnumerable<Sym> syms, Vec3 start)
	{
		TreeSkeleton sk = new TreeSkeleton();
		State st = new State();
		st.P = start;
		st.H = Vec3.UnitZ;
		st.L = new Vec3(-1, 0, 0);
		st.U = new Vec3(0, 1, 0);
		st.Node = sk.Add(start, -1);
		Stack<State> stack = new Stack<State>();
		foreach (Sym s in syms)
		{
			switch (s.C)
			{
				case 'F':
					st.P = st.P + st.H * s.A;
					st.Node = sk.Add(st.P, st.Node, st.Frond);
					break;
				case 'f':
					st.P = st.P + st.H * s.A;
					break;
				case '+':
					Rot(st, st.U, s.A * FM.Deg);
					break;
				case '-':
					Rot(st, st.U, -s.A * FM.Deg);
					break;
				case '&':
					Rot(st, st.L, s.A * FM.Deg);
					break;
				case '^':
					Rot(st, st.L, -s.A * FM.Deg);
					break;
				case '\\':
					Rot(st, st.H, s.A * FM.Deg);
					break;
				case '/':
					Rot(st, st.H, -s.A * FM.Deg);
					break;
				case 'T':
				case 'U':
					{
						double e = (s.C == 'T') ? -s.A : s.A;
						Vec3 nh = (st.H + new Vec3(0, 0, e)).Unit();
						Vec3 axis = Vec3.Cross(st.H, nh);
						double ang = Math.Asin(FM.Clamp(axis.Length, 0, 1));
						if (ang > 1e-9)
						{
							Rot(st, axis.Unit(), ang);
						}
						break;
					}
				case '[':
					{
						State c = new State();
						c.P = st.P;
						c.H = st.H;
						c.L = st.L;
						c.U = st.U;
						c.Node = st.Node;
						c.Frond = st.Frond;
						stack.Push(c);
						break;
					}
				case ']':
					if (stack.Count > 0)
					{
						st = stack.Pop();
					}
					break;
				case 'Q':
					st.Frond = s.A > 0;
					break;
				case 'L':
					{
						FoliagePoint fp = new FoliagePoint();
						fp.P = st.P;
						fp.Dir = st.H;
						fp.Depth = (int)s.A;
						fp.Node = st.Node;
						sk.Foliage.Add(fp);
						break;
					}
			}
		}
		return sk;
	}

	private static void Rot(State st, Vec3 axis, double a)
	{
		st.H = Vec3.Rotate(st.H, axis, a).Unit();
		st.L = Vec3.Rotate(st.L, axis, a).Unit();
		st.U = Vec3.Rotate(st.U, axis, a).Unit();
	}
}

/// <summary>Grammars for the form-specific species: conifers and columnar trees (monopodial trunk with whorls of laterals) and palms.</summary>
public static class TreeGrammars
{
	public sealed class Options
	{
		public int Internodes = 18;

		public int SubDepth = 2;

		public int LateralsPerWhorl = 4;

		public int Fronds = 18;

		public int FrondSegments = 9;
	}

	/// <summary>Conifer / columnar / umbrella-pine skeleton of total height H.</summary>
	public static TreeSkeleton Monopodial(TreeSpecies sp, double H, double crownScale, Rng rng, Options opt)
	{
		double crownBase = Math.Max(0.02, sp.ClearTrunk) * H;
		double crownLen = H - crownBase;
		double R = 0.5 * sp.CrownRatio * H * crownScale;
		int n = Math.Max(6, opt.Internodes);
		double trunkSeg = crownBase / 4.0;
		double l0 = crownLen / n;
		double angle = sp.BranchAngle;
		double droop = sp.Droop;
		int whorl = Math.Max(2, opt.LateralsPerWhorl + ((sp.Form == GrowthForm.Columnar) ? 1 : 0));
		int subDepth = opt.SubDepth;
		LSystem ls = new LSystem();
		// A(i) apex: internode i of n
		ls.Rule('A', delegate(Sym s, Rng r, List<Sym> o)
		{
			int i = (int)s.A;
			double t = (double)i / n;
			o.Add(new Sym('/', r.Range(0, 360)));
			o.Add(new Sym('&', Math.Abs(r.Gauss()) * 2.0));
			o.Add(new Sym('F', l0 * (0.96 + 0.08 * r.Next())));
			o.Add(new Sym('U', 0.5));
			{
				double rad = R * CrownProfile.Radius(sp.Form, t);
				// the apex of an umbrella form only carries laterals in its top part; others all the way up
				if (rad > 0.02 * R)
				{
					double rot = r.Range(0, 360);
					for (int k = 0; k < whorl; k++)
					{
						o.Add(new Sym('['));
						o.Add(new Sym('/', rot + 360.0 * k / whorl + r.Gauss() * 8.0));
						o.Add(new Sym('&', angle + r.Gauss() * 6.0));
						o.Add(new Sym('B', rad * (0.85 + 0.3 * r.Next()), 0, 0));
						o.Add(new Sym(']'));
					}
				}
			}
			if (i < n - 1)
			{
				o.Add(new Sym('A', i + 1));
			}
			else
			{
				o.Add(new Sym('L', 0));
			}
		});
		// B(len, level): lateral branch, divided into 4 internodes with side twigs
		ls.Rule('B', delegate(Sym s, Rng r, List<Sym> o)
		{
			double len = s.A;
			int level = (int)s.B;
			int segs = (level == 0) ? 4 : 3;
			double seg = len / segs;
			for (int k = 0; k < segs; k++)
			{
				o.Add(new Sym('F', seg * (0.9 + 0.2 * r.Next())));
				o.Add(new Sym('T', droop * 0.25 * (level + 1)));
				if (level < subDepth && (level == 0 ? k >= 1 : k == 1))
				{
					double rest = len * (1.0 - (double)(k + 1) / segs) + seg;
					o.Add(new Sym('['));
					o.Add(new Sym('+', 45 + r.Gauss() * 8));
					o.Add(new Sym('B', rest * 0.55, level + 1));
					o.Add(new Sym(']'));
					o.Add(new Sym('['));
					o.Add(new Sym('-', 45 + r.Gauss() * 8));
					o.Add(new Sym('B', rest * 0.55, level + 1));
					o.Add(new Sym(']'));
				}
				if (level >= subDepth || k == segs - 1)
				{
					o.Add(new Sym('L', level >= subDepth ? 0 : 1));
				}
			}
		});
		List<Sym> axiom = new List<Sym>();
		int trunkSegs = 4;
		for (int i = 0; i < trunkSegs; i++)
		{
			axiom.Add(new Sym('F', trunkSeg));
		}
		axiom.Add(new Sym('A', 0));
		List<Sym> str = ls.Derive(axiom, n + 6, rng);
		TreeSkeleton sk = Turtle.Interpret(str, Vec3.Zero);
		sk.AssignOrders();
		return sk;
	}

	/// <summary>Palm: straight (slightly bowed) trunk and a crown of arching fronds. Frond nodes are flagged so the mesh builder can attach leaflets.</summary>
	public static TreeSkeleton Palm(TreeSpecies sp, double H, double crownScale, Rng rng, Options opt)
	{
		double frondLen = Math.Min(sp.LeafSize * (H / sp.HeightTypical > 0.3 ? 1.0 : 0.4), H * 0.45) * crownScale;
		double trunkH = H - frondLen * 0.25;
		int trunkSegs = 12;
		List<Sym> o = new List<Sym>();
		double bow = rng.Range(-1.0, 1.0);
		for (int i = 0; i < trunkSegs; i++)
		{
			o.Add(new Sym('+', bow * 0.9));
			o.Add(new Sym('F', trunkH / trunkSegs));
		}
		int fronds = Math.Max(6, opt.Fronds);
		int segs = Math.Max(4, opt.FrondSegments);
		double golden = 137.5;
		for (int f = 0; f < fronds; f++)
		{
			double age = (double)f / fronds; // 0 = young central frond, 1 = oldest outer frond
			double pitch = FM.Lerp(18.0, 128.0, Math.Pow(age, 0.8)) + rng.Gauss() * 4.0;
			o.Add(new Sym('['));
			o.Add(new Sym('/', golden * f + rng.Gauss() * 5.0));
			o.Add(new Sym('&', pitch));
			o.Add(new Sym('Q', 1));
			for (int k = 0; k < segs; k++)
			{
				o.Add(new Sym('F', frondLen / segs));
				o.Add(new Sym('T', (0.08 + sp.Droop * 0.5) * (1.0 + age)));
				o.Add(new Sym('L', 0));
			}
			o.Add(new Sym('Q', 0));
			o.Add(new Sym(']'));
		}
		TreeSkeleton sk = Turtle.Interpret(o, Vec3.Zero);
		sk.IsPalm = true;
		sk.AssignOrders();
		return sk;
	}
}
