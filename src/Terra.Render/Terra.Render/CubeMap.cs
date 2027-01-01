using System;
using System.Collections.Generic;

namespace Terra.Render;

/// <summary>One face of a cube-map set: its name (used in the file name) and its camera.</summary>
public sealed class CubeFace
{
	public string Name { get; set; }

	public RenderCamera Camera { get; set; }
}

/// <summary>
/// The six square 90 degree views that together see everything from one point (mono). The forward and right directions are those of the equirectangular panorama of the same camera
/// (<see cref="CameraKind.Panorama"/>), so the front face is the middle of the panorama. The up face has the back of the scene at its top edge, the down face the front.
/// </summary>
public static class CubeMap
{
	public static readonly string[] Names = { "front", "right", "back", "left", "up", "down" };

	public static List<CubeFace> Faces(RenderCamera panorama)
	{
		V3 up = panorama.Up.Unit();
		V3 d = panorama.Target - panorama.Eye;
		V3 f = d.Length < 1e-6 ? new V3(0, 1, 0) : d.Unit();
		// a cube stands upright: the forward direction is made horizontal
		V3 h = f - up * V3.Dot(f, up);
		if (h.Length < 1e-6)
		{
			h = V3.Cross(up, new V3(1, 0, 0));
		}
		f = h.Unit();
		V3 r = V3.Cross(f, up).Unit();
		(V3 Look, V3 Top)[] axes = { (f, up), (r, up), (-f, up), (-r, up), (up, -f), (-up, f) };
		List<CubeFace> faces = new List<CubeFace>();
		for (int i = 0; i < axes.Length; i++)
		{
			RenderCamera c = panorama.Clone();
			c.Kind = CameraKind.Perspective;
			c.FovDeg = 90.0;
			c.LensRadius = 0.0;
			c.Target = panorama.Eye + axes[i].Look;
			c.Up = axes[i].Top;
			faces.Add(new CubeFace { Name = Names[i], Camera = c });
		}
		return faces;
	}
}
