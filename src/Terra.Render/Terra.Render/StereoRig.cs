using System;

namespace Terra.Render;

/// <summary>
/// The two eyes of a stereo picture: two camera positions half the eye distance to each side of the camera, along its right vector.
/// A perspective view keeps the target, so the two views meet there (what is at the distance of the target looks at the depth of the screen).
/// A panorama only takes its forward direction from the target, which can be a metre away: its eyes look in parallel instead. Two fixed positions give depth when looking forward;
/// it fades to the sides and is reversed straight behind (a true omni-directional stereo panorama is not made).
/// </summary>
public static class StereoRig
{
	public const double DefaultEyeDistanceM = 0.064;

	/// <summary>The largest eye distance that is accepted, in metres.</summary>
	public const double MaxEyeDistanceM = 1.0;

	public static (RenderCamera Left, RenderCamera Right) Eyes(RenderCamera camera, double eyeDistanceM)
	{
		return (Eye(camera, -0.5 * eyeDistanceM), Eye(camera, 0.5 * eyeDistanceM));
	}

	private static RenderCamera Eye(RenderCamera camera, double offset)
	{
		V3 d = camera.Target - camera.Eye;
		V3 forward = d.Length < 1e-6 ? new V3(0, 1, 0) : d.Unit();
		V3 right = V3.Cross(forward, camera.Up.Unit());
		if (right.Length < 1e-9)
		{
			right = V3.Cross(forward, new V3(0, 1, 0));
		}
		V3 shift = right.Unit() * offset;
		RenderCamera c = camera.Clone();
		c.Eye = camera.Eye + shift;
		if (camera.Kind == CameraKind.Panorama)
		{
			c.Target = camera.Target + shift;
		}
		return c;
	}

	/// <summary>Joins two pictures of the same size, three values per pixel: side by side (left eye on the left) or over and under (left eye on top).</summary>
	public static T[] Join<T>(T[] left, T[] right, int width, int height, bool overUnder)
	{
		T[] o = new T[left.Length + right.Length];
		if (overUnder)
		{
			Array.Copy(left, 0, o, 0, left.Length);
			Array.Copy(right, 0, o, left.Length, right.Length);
			return o;
		}
		int row = 3 * width;
		for (int y = 0; y < height; y++)
		{
			Array.Copy(left, y * row, o, 2 * y * row, row);
			Array.Copy(right, y * row, o, (2 * y + 1) * row, row);
		}
		return o;
	}
}
