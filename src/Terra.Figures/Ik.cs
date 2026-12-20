using System;
using System.Collections.Generic;

namespace Terra.Figures;

/// <summary>A condition the pose solver tries to satisfy; residuals are in metres (or unitless for directions) times the weight.</summary>
public abstract class IkGoal
{
	public double Weight = 1.0;

	public abstract int Dimension { get; }

	public abstract void Residual(WorldPose w, double[] r, int offset);
}

/// <summary>A marker reaches a point (axes may be switched off to constrain only the height or only the plan position).</summary>
public sealed class PositionGoal : IkGoal
{
	private readonly int _marker;

	private readonly V3 _target;

	private readonly bool _x, _y, _z;

	/// <summary>A soft goal only guides the pose (it is not counted as a missed target).</summary>
	public bool Soft;

	public PositionGoal(int marker, V3 target, double weight = 1.0, bool x = true, bool y = true, bool z = true)
	{
		_marker = marker;
		_target = target;
		Weight = weight;
		_x = x;
		_y = y;
		_z = z;
	}

	public override int Dimension => 3;

	public override void Residual(WorldPose w, double[] r, int o)
	{
		V3 d = w.Marker(_marker) - _target;
		r[o] = _x ? d.X * Weight : 0;
		r[o + 1] = _y ? d.Y * Weight : 0;
		r[o + 2] = _z ? d.Z * Weight : 0;
	}
}

/// <summary>A local axis of a joint points at a target point (head looking at a book).</summary>
public sealed class AimGoal : IkGoal
{
	private readonly int _joint;

	private readonly V3 _axis;

	private readonly V3 _target;

	public AimGoal(int joint, V3 localAxis, V3 target, double weight = 0.3)
	{
		_joint = joint;
		_axis = localAxis.Normalized();
		_target = target;
		Weight = weight;
	}

	public override int Dimension => 3;

	public override void Residual(WorldPose w, double[] r, int o)
	{
		V3 a = w.Rot[_joint].Rotate(_axis);
		V3 dir = (_target - w.Pos[_joint]).Normalized();
		V3 d = a - dir;
		r[o] = d.X * Weight;
		r[o + 1] = d.Y * Weight;
		r[o + 2] = d.Z * Weight;
	}
}

/// <summary>A local axis of a joint is parallel to a world direction (palm facing up, foot flat).</summary>
public sealed class AxisGoal : IkGoal
{
	private readonly int _joint;

	private readonly V3 _axis;

	private readonly V3 _dir;

	public AxisGoal(int joint, V3 localAxis, V3 worldDir, double weight = 0.3)
	{
		_joint = joint;
		_axis = localAxis.Normalized();
		_dir = worldDir.Normalized();
		Weight = weight;
	}

	public override int Dimension => 3;

	public override void Residual(WorldPose w, double[] r, int o)
	{
		V3 d = w.Rot[_joint].Rotate(_axis) - _dir;
		r[o] = d.X * Weight;
		r[o + 1] = d.Y * Weight;
		r[o + 2] = d.Z * Weight;
	}
}

/// <summary>A marker is not allowed below a height (zero while above it): a foot may not sink into the ground.</summary>
public sealed class FloorGoal : IkGoal
{
	private readonly int _marker;

	private readonly double _z;

	public FloorGoal(int marker, double z = 0.0, double weight = 3.0)
	{
		_marker = marker;
		_z = z;
		Weight = weight;
	}

	public override int Dimension => 1;

	public override void Residual(WorldPose w, double[] r, int o)
	{
		double d = _z - w.Marker(_marker).Z;
		r[o] = d > 0 ? d * Weight : 0;
	}
}

public sealed class IkResult
{
	public double Residual;

	public int Iterations;

	public bool Converged;
}

public static class IkSolver
{
	/// <summary>
	/// Damped least squares with box limits. Only the listed joints (and optionally the root position) move; every angle stays inside its limits,
	/// and a small prior keeps the pose close to where it started so that recipes keep their character.
	/// </summary>
	public static IkResult Solve(Rig rig, Pose pose, IList<IkGoal> goals, IList<int> freeJoints, bool rootFree, int maxIterations = 80, double prior = 0.02, double tolerance = 5e-5, double maxDeviationDeg = 70.0, double pelvisDeviationDeg = 20.0)
	{
		IkResult res = SolveOnce(rig, pose, goals, freeJoints, rootFree, maxIterations, prior, tolerance, maxDeviationDeg, pelvisDeviationDeg);
		// a fresh damping state often escapes a stall: repeat while it still improves
		for (int pass = 0; pass < 2 && res.Residual > Math.Max(tolerance * 4, 1e-3); pass++)
		{
			double before = res.Residual;
			IkResult next = SolveOnce(rig, pose, goals, freeJoints, rootFree, maxIterations, prior, tolerance, maxDeviationDeg, pelvisDeviationDeg);
			next.Iterations += res.Iterations;
			res = next;
			if (before - res.Residual < 1e-6)
			{
				break;
			}
		}
		return res;
	}

	private static IkResult SolveOnce(Rig rig, Pose pose, IList<IkGoal> goals, IList<int> freeJoints, bool rootFree, int maxIterations, double prior, double tolerance, double maxDeviationDeg, double pelvisDeviationDeg)
	{
		// variable list: (joint, axis) with room to move, then root x y z
		List<int> vj = new List<int>();
		List<int> va = new List<int>();
		foreach (int j in freeJoints)
		{
			Joint jt = rig.Joints[j];
			for (int a = 0; a < 3; a++)
			{
				if (jt.Max[a] > jt.Min[a])
				{
					vj.Add(j);
					va.Add(a);
				}
			}
		}
		int nv = vj.Count + (rootFree ? 3 : 0);
		int nr = 0;
		foreach (IkGoal g in goals)
		{
			nr += g.Dimension;
		}
		IkResult result = new IkResult();
		if (nv == 0 || nr == 0)
		{
			result.Residual = Cost(rig, pose, goals, nr);
			result.Converged = result.Residual < tolerance;
			return result;
		}
		double[] theta0 = new double[nv];
		double[] theta = new double[nv];
		Read(pose, vj, va, rootFree, theta0);
		Array.Copy(theta0, theta, nv);
		// no angle may wander far from the recipe (the pelvis least of all), so that a hand goal cannot tip the whole body
		double[] devLim = new double[nv];
		for (int i = 0; i < vj.Count; i++)
		{
			devLim[i] = rig.Joints[vj[i]].Parent < 0 ? pelvisDeviationDeg : maxDeviationDeg;
		}
		double[] r = new double[nr];
		double[] r2 = new double[nr];
		double[][] jac = new double[nv][];
		double mu = 1e-3;
		double cost = Eval(rig, pose, goals, r);
		double p2 = prior * prior;
		for (int it = 0; it < maxIterations; it++)
		{
			result.Iterations = it + 1;
			if (cost < tolerance * tolerance)
			{
				break;
			}
			// numeric Jacobian (columns)
			for (int c = 0; c < nv; c++)
			{
				double step = c < vj.Count ? 0.05 : 1e-4;
				double old = theta[c];
				theta[c] = old + step;
				Write(pose, vj, va, rootFree, theta);
				Eval(rig, pose, goals, r2);
				double[] col = new double[nr];
				for (int k = 0; k < nr; k++)
				{
					col[k] = (r2[k] - r[k]) / step;
				}
				jac[c] = col;
				theta[c] = old;
			}
			Write(pose, vj, va, rootFree, theta);
			double[,] ata = new double[nv, nv];
			double[] atb = new double[nv];
			for (int a = 0; a < nv; a++)
			{
				for (int b = a; b < nv; b++)
				{
					double s = 0;
					double[] ca = jac[a];
					double[] cb = jac[b];
					for (int k = 0; k < nr; k++)
					{
						s += ca[k] * cb[k];
					}
					ata[a, b] = s;
					ata[b, a] = s;
				}
				double g = 0;
				for (int k = 0; k < nr; k++)
				{
					g += jac[a][k] * r[k];
				}
				// prior pulls toward the start (angles in degrees, so scale to keep it gentle)
				double scale = a < vj.Count ? M.Deg : 1.0;
				double dev = (theta[a] - theta0[a]) * scale;
				atb[a] = -g - p2 * dev * scale;
			}
			bool improved = false;
			for (int attempt = 0; attempt < 8; attempt++)
			{
				double[,] m = (double[,])ata.Clone();
				for (int a = 0; a < nv; a++)
				{
					double sc = a < vj.Count ? M.Deg : 1.0;
					m[a, a] += mu * (1.0 + ata[a, a]) + p2 * sc * sc;
				}
				double[] delta = SolveSpd(m, atb, nv);
				if (delta == null)
				{
					mu *= 10;
					continue;
				}
				double[] trial = new double[nv];
				for (int a = 0; a < nv; a++)
				{
					double v = theta[a] + delta[a];
					if (a < vj.Count)
					{
						Joint jt = rig.Joints[vj[a]];
						v = M.Clamp(v, Math.Max(jt.Min[va[a]], theta0[a] - devLim[a]), Math.Min(jt.Max[va[a]], theta0[a] + devLim[a]));
					}
					trial[a] = v;
				}
				Write(pose, vj, va, rootFree, trial);
				double c2 = Eval(rig, pose, goals, r2);
				if (c2 < cost)
				{
					Array.Copy(trial, theta, nv);
					Array.Copy(r2, r, nr);
					double gain = cost - c2;
					cost = c2;
					mu = Math.Max(mu * 0.4, 1e-9);
					improved = true;
					if (gain < 1e-14)
					{
						attempt = 99;
					}
					break;
				}
				mu *= 4;
			}
			if (!improved)
			{
				break;
			}
		}
		Write(pose, vj, va, rootFree, theta);
		result.Residual = Math.Sqrt(Eval(rig, pose, goals, r));
		result.Converged = result.Residual < Math.Max(tolerance * 4, 2e-4);
		return result;
	}

	private static double Cost(Rig rig, Pose pose, IList<IkGoal> goals, int nr)
	{
		double[] r = new double[nr];
		return Math.Sqrt(Eval(rig, pose, goals, r));
	}

	private static double Eval(Rig rig, Pose pose, IList<IkGoal> goals, double[] r)
	{
		WorldPose w = WorldPose.Compute(rig, pose);
		int o = 0;
		foreach (IkGoal g in goals)
		{
			g.Residual(w, r, o);
			o += g.Dimension;
		}
		double s = 0;
		for (int i = 0; i < r.Length; i++)
		{
			s += r[i] * r[i];
		}
		return s;
	}

	private static void Read(Pose p, List<int> vj, List<int> va, bool root, double[] t)
	{
		for (int i = 0; i < vj.Count; i++)
		{
			t[i] = p.A[vj[i] * 3 + va[i]];
		}
		if (root)
		{
			t[vj.Count] = p.Root.X;
			t[vj.Count + 1] = p.Root.Y;
			t[vj.Count + 2] = p.Root.Z;
		}
	}

	private static void Write(Pose p, List<int> vj, List<int> va, bool root, double[] t)
	{
		for (int i = 0; i < vj.Count; i++)
		{
			p.A[vj[i] * 3 + va[i]] = t[i];
		}
		if (root)
		{
			p.Root = new V3(t[vj.Count], t[vj.Count + 1], t[vj.Count + 2]);
		}
	}

	/// <summary>Cholesky solve of a symmetric positive-definite system; null when the matrix is not positive definite.</summary>
	internal static double[] SolveSpd(double[,] a, double[] b, int n)
	{
		double[,] l = new double[n, n];
		for (int i = 0; i < n; i++)
		{
			for (int j = 0; j <= i; j++)
			{
				double s = a[i, j];
				for (int k = 0; k < j; k++)
				{
					s -= l[i, k] * l[j, k];
				}
				if (i == j)
				{
					if (s <= 1e-18)
					{
						return null;
					}
					l[i, i] = Math.Sqrt(s);
				}
				else
				{
					l[i, j] = s / l[j, j];
				}
			}
		}
		double[] y = new double[n];
		for (int i = 0; i < n; i++)
		{
			double s = b[i];
			for (int k = 0; k < i; k++)
			{
				s -= l[i, k] * y[k];
			}
			y[i] = s / l[i, i];
		}
		double[] x = new double[n];
		for (int i = n - 1; i >= 0; i--)
		{
			double s = y[i];
			for (int k = i + 1; k < n; k++)
			{
				s -= l[k, i] * x[k];
			}
			x[i] = s / l[i, i];
		}
		return x;
	}
}
