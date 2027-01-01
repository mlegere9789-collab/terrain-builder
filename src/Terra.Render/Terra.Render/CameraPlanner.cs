using System;

namespace Terra.Render;

/// <summary>The ready-made views of the dialog.</summary>
public enum ViewKind
{
	/// <summary>From the south-west and above, as a drone would see the whole scene.</summary>
	Aerial,
	/// <summary>Straight down.</summary>
	Top,
	/// <summary>From the edge of the scene at eye height of a person.</summary>
	Street,
	/// <summary>A 360 degree panorama from the middle of the scene at eye height.</summary>
	Panorama,
}

public static class CameraPlanner
{
	/// <summary>The eye height of a standing person, in metres.</summary>
	private const double EyeHeight = 1.7;

	/// <summary>A camera that frames the scene's bounding box for a view. The azimuth turns the aerial and street views around the scene (degrees, 0 = looking north).</summary>
	public static RenderCamera Frame(RenderScene scene, ViewKind kind, double azimuthDeg = 225.0, double aspect = 16.0 / 9.0)
	{
		scene.Bounds(out V3 min, out V3 max);
		V3 centre = (min + max) * 0.5;
		double radius = Math.Max(1.0, 0.5 * (max - min).Length);
		double az = (azimuthDeg - scene.NorthAngleDeg) * Rm.DegToRad;
		// the camera stands on the side of the given bearing: bearing 0 is north, so the camera at 225 stands south-west of the scene
		V3 toCamera = new V3(Math.Sin(az), Math.Cos(az), 0.0);
		RenderCamera c = new RenderCamera { Up = V3.UnitZ };
		switch (kind)
		{
			case ViewKind.Top:
				c.Kind = CameraKind.Perspective;
				c.FovDeg = 40.0;
				c.Target = centre;
				double h = radius / Math.Tan(c.FovDeg * 0.5 * Rm.DegToRad) * 1.05;
				c.Eye = new V3(centre.X, centre.Y, max.Z + h);
				c.Up = new V3(0, 1, 0);
				break;
			case ViewKind.Street:
				c.Kind = CameraKind.Perspective;
				c.FovDeg = 60.0;
				c.Target = Above(scene, centre.X, centre.Y, min.Z, 3.0);
				V3 eye = centre + toCamera * (radius * 0.9);
				c.Eye = Above(scene, eye.X, eye.Y, min.Z, EyeHeight);
				break;
			case ViewKind.Panorama:
				c.Kind = CameraKind.Panorama;
				c.Eye = Above(scene, centre.X, centre.Y, min.Z, EyeHeight);
				c.Target = c.Eye - toCamera;
				break;
			default:
				c.Kind = CameraKind.Perspective;
				c.FovDeg = 40.0;
				c.Target = centre;
				double dist = radius / Math.Sin(Math.Min(c.FovDeg * 0.5, 40.0 * 0.5 * Math.Min(1.0, aspect)) * Rm.DegToRad) * 1.0;
				double elev = 32.0 * Rm.DegToRad;
				c.Eye = centre + new V3(toCamera.X * Math.Cos(elev), toCamera.Y * Math.Cos(elev), Math.Sin(elev)) * dist;
				break;
		}
		return c;
	}

	/// <summary>The camera of one frame of a turntable: it circles the target at the same distance and height, starting at the base camera.</summary>
	public static RenderCamera Orbit(RenderCamera baseCam, double angleDeg)
	{
		RenderCamera c = baseCam.Clone();
		V3 rel = baseCam.Eye - baseCam.Target;
		double a = angleDeg * Rm.DegToRad;
		double ca = Math.Cos(a), sa = Math.Sin(a);
		c.Eye = baseCam.Target + new V3(rel.X * ca - rel.Y * sa, rel.X * sa + rel.Y * ca, rel.Z);
		return c;
	}

	/// <summary>The point a given height above the terrain at (x, y); where there is no terrain, or it is lower than the scene's lowest point, above that point.</summary>
	private static V3 Above(RenderScene scene, double x, double y, double lowest, double height) => new V3(x, y, Math.Max(lowest, GroundAt(scene, x, y)) + height);

	/// <summary>The height of the highest terrain surface at a point, or minus infinity where there is none.</summary>
	private static double GroundAt(RenderScene scene, double x, double y)
	{
		double top = double.NegativeInfinity;
		foreach (SceneInstance i in scene.Instances)
		{
			SceneMesh m = scene.Meshes[i.Mesh];
			if (m.Kind != SceneKind.Terrain)
			{
				continue;
			}
			V3 P(int v) => i.Transform.Point(new V3(m.Pos[3 * v], m.Pos[3 * v + 1], m.Pos[3 * v + 2]));
			for (int t = 0; t + 2 < m.Indices.Length; t += 3)
			{
				V3 p = P(m.Indices[t]), q = P(m.Indices[t + 1]), r = P(m.Indices[t + 2]);
				double d = (q.Y - r.Y) * (p.X - r.X) + (r.X - q.X) * (p.Y - r.Y);
				if (Math.Abs(d) < 1e-12)
				{
					continue;
				}
				double u = ((q.Y - r.Y) * (x - r.X) + (r.X - q.X) * (y - r.Y)) / d;
				double v = ((r.Y - p.Y) * (x - r.X) + (p.X - r.X) * (y - r.Y)) / d;
				if (u >= -1e-9 && v >= -1e-9 && u + v <= 1.0 + 1e-9)
				{
					top = Math.Max(top, u * p.Z + v * q.Z + (1.0 - u - v) * r.Z);
				}
			}
		}
		return top;
	}
}
