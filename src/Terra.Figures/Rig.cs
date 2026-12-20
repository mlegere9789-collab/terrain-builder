using System;
using System.Collections.Generic;
using System.Globalization;

namespace Terra.Figures;

/// <summary>
/// One joint of a rig. Angles are degrees about the joint's local axes: pitch (X), roll (Y) and yaw (Z).
/// Pitch is the raw rotation about the lateral X axis (a downward bone swings forward, an upward bone swings backward, a forward foot tips up).
/// Positive roll moves a limb away from the body and positive yaw is external rotation, on both sides (left joints are mirrored).
/// On the centre line positive roll leans to the figure's right and positive yaw turns to its left (counter-clockwise seen from above).
/// </summary>
public sealed class Joint
{
	public string Name;

	public int Parent;

	/// <summary>Position of the joint in the parent's frame in the rest (bind) pose; the rest pose has every local rotation at zero.</summary>
	public V3 Offset;

	/// <summary>+1 right, -1 left, 0 on the centre line. Left joints mirror roll and yaw so that one set of limits serves both sides.</summary>
	public int Side;

	public double[] Min = { -180, -180, -180 };

	public double[] Max = { 180, 180, 180 };

	/// <summary>Joints that carry no movement of their own (end points) have all three limits at zero.</summary>
	public bool Fixed => Min[0] == 0 && Max[0] == 0 && Min[1] == 0 && Max[1] == 0 && Min[2] == 0 && Max[2] == 0;
}

/// <summary>A named point rigidly attached to a joint (a sole, a palm, an eye).</summary>
public sealed class Marker
{
	public string Name;

	public int Joint;

	public V3 Local;
}

public sealed class Rig
{
	private readonly Dictionary<string, int> _index = new Dictionary<string, int>(StringComparer.Ordinal);

	private readonly Dictionary<string, int> _markerIndex = new Dictionary<string, int>(StringComparer.Ordinal);

	public List<Joint> Joints { get; } = new List<Joint>();

	public List<Marker> Markers { get; } = new List<Marker>();

	public int Count => Joints.Count;

	public int Add(string name, string parent, V3 offset, int side, double[] min, double[] max)
	{
		int p = parent == null ? -1 : Index(parent);
		if (_index.ContainsKey(name))
		{
			throw new ArgumentException("duplicate joint " + name);
		}
		Joint j = new Joint { Name = name, Parent = p, Offset = offset, Side = side };
		if (min != null)
		{
			j.Min = min;
		}
		if (max != null)
		{
			j.Max = max;
		}
		Joints.Add(j);
		_index[name] = Joints.Count - 1;
		return Joints.Count - 1;
	}

	public void AddMarker(string name, string joint, V3 local)
	{
		Markers.Add(new Marker { Name = name, Joint = Index(joint), Local = local });
		_markerIndex[name] = Markers.Count - 1;
	}

	public int Index(string name)
	{
		if (!_index.TryGetValue(name, out int i))
		{
			throw new ArgumentException("unknown joint " + name);
		}
		return i;
	}

	public bool TryIndex(string name, out int i) => _index.TryGetValue(name, out i);

	public int MarkerIndex(string name)
	{
		if (!_markerIndex.TryGetValue(name, out int i))
		{
			throw new ArgumentException("unknown marker " + name);
		}
		return i;
	}

	public Pose NewPose() => new Pose(this);

	public WorldPose Forward(Pose pose) => WorldPose.Compute(this, pose);

	/// <summary>Length of the bone that ends at joint <paramref name="j"/> (distance to its parent).</summary>
	public double BoneLength(int j) => Joints[j].Parent < 0 ? 0 : Joints[j].Offset.Length;
}

/// <summary>Root position plus three angles (degrees) per joint.</summary>
public sealed class Pose
{
	public V3 Root;

	public double[] A;

	public Pose(Rig rig)
	{
		A = new double[rig.Count * 3];
	}

	private Pose()
	{
	}

	public Pose Clone() => new Pose { Root = Root, A = (double[])A.Clone() };

	public double Get(int joint, int axis) => A[joint * 3 + axis];

	public void Set(int joint, int axis, double deg) => A[joint * 3 + axis] = deg;

	public void Set(int joint, double pitch, double roll, double yaw)
	{
		A[joint * 3] = pitch;
		A[joint * 3 + 1] = roll;
		A[joint * 3 + 2] = yaw;
	}

	public void Add(int joint, double pitch, double roll, double yaw)
	{
		A[joint * 3] += pitch;
		A[joint * 3 + 1] += roll;
		A[joint * 3 + 2] += yaw;
	}

	/// <summary>Clamps every angle into the limits of the rig; returns the number of angles that had to move.</summary>
	public int ClampToLimits(Rig rig)
	{
		int n = 0;
		for (int j = 0; j < rig.Count; j++)
		{
			Joint jt = rig.Joints[j];
			for (int a = 0; a < 3; a++)
			{
				double v = A[j * 3 + a];
				double c = M.Clamp(v, jt.Min[a], jt.Max[a]);
				if (c != v)
				{
					A[j * 3 + a] = c;
					n++;
				}
			}
		}
		return n;
	}

	/// <summary>Largest amount by which any angle is outside its limit (0 when the pose is legal).</summary>
	public double LimitViolation(Rig rig)
	{
		double worst = 0;
		for (int j = 0; j < rig.Count; j++)
		{
			Joint jt = rig.Joints[j];
			for (int a = 0; a < 3; a++)
			{
				double v = A[j * 3 + a];
				worst = Math.Max(worst, Math.Max(jt.Min[a] - v, v - jt.Max[a]));
			}
		}
		return worst;
	}
}

/// <summary>Joint positions and orientations in the figure's frame.</summary>
public sealed class WorldPose
{
	public Rig Rig;

	public V3[] Pos;

	public Q[] Rot;

	public static WorldPose Compute(Rig rig, Pose pose)
	{
		int n = rig.Count;
		WorldPose w = new WorldPose { Rig = rig, Pos = new V3[n], Rot = new Q[n] };
		for (int j = 0; j < n; j++)
		{
			Joint jt = rig.Joints[j];
			Q local = LocalRotation(jt, pose.A[j * 3], pose.A[j * 3 + 1], pose.A[j * 3 + 2]);
			if (jt.Parent < 0)
			{
				w.Pos[j] = pose.Root;
				w.Rot[j] = local;
			}
			else
			{
				w.Pos[j] = w.Pos[jt.Parent] + w.Rot[jt.Parent].Rotate(jt.Offset);
				w.Rot[j] = (w.Rot[jt.Parent] * local).Normalized();
			}
		}
		return w;
	}

	public static Q LocalRotation(Joint jt, double pitchDeg, double rollDeg, double yawDeg)
	{
		double s = jt.Side == 0 ? -1.0 : jt.Side;
		return Q.RotX(pitchDeg * M.Deg) * Q.RotY(-s * rollDeg * M.Deg) * Q.RotZ(-s * yawDeg * M.Deg);
	}

	public V3 Marker(int marker)
	{
		Marker m = Rig.Markers[marker];
		return Pos[m.Joint] + Rot[m.Joint].Rotate(m.Local);
	}

	public V3 Marker(string name) => Marker(Rig.MarkerIndex(name));

	public V3 Point(int joint, V3 local) => Pos[joint] + Rot[joint].Rotate(local);

	public V3 Joint(string name) => Pos[Rig.Index(name)];

	/// <summary>Lowest point among the given markers.</summary>
	public double MinZ(IEnumerable<int> markers)
	{
		double z = double.MaxValue;
		foreach (int m in markers)
		{
			z = Math.Min(z, Marker(m).Z);
		}
		return z;
	}
}
