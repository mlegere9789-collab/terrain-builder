using System;
using System.Collections.Generic;
using System.IO;
using Terra.Core;
using Terra.IO;
using Terra.Style;

namespace Terra.Pipeline;

public static class PhotoMessages
{
	public static IEnumerable<Msg> Check(PhotoReport? rep, IReadOnlyList<GeoImage> ortho, IReadOnlyList<CameraPhoto> cams)
	{
		foreach (GeoImage im in ortho)
		{
			string i = Path.GetFileName(im.Path);
			double? georefRmsMetres = im.GeorefRmsMetres;
			if (georefRmsMetres.HasValue)
			{
				double valueOrDefault = georefRmsMetres.GetValueOrDefault();
				if (valueOrDefault > 2.0 * Math.Max(1E-09, im.GroundPixelSize))
				{
					yield return new Msg("W313", Severity.Warn, System.FormattableString.Invariant($"The control points of {i} fit with an RMS of {valueOrDefault:0.##} m, more than two photo pixels ({im.GroundPixelSize:0.###} m)."), i, "Check the control point pairs, or use the projective model for a distorted scan.");
				}
			}
			if (im.Decimation > 1)
			{
				yield return new Msg("W315", Severity.Warn, $"{i} is larger than the pixel budget and was reduced by {im.Decimation} (box filter).", i, "Crop the photo to the area to keep its full resolution.");
			}
		}
		foreach (CameraPhoto cam in cams)
		{
			double? georefRmsMetres = cam.Camera.RmsPixels;
			if (georefRmsMetres.HasValue)
			{
				double valueOrDefault2 = georefRmsMetres.GetValueOrDefault();
				if (valueOrDefault2 > 3.0)
				{
					yield return new Msg("W314", Severity.Warn, System.FormattableString.Invariant($"The camera of {cam.Name} reproduces its control points with an RMS of {valueOrDefault2:0.#} px."), cam.Name, "Check the control points and the focal length; texture alignment will show the error.");
				}
			}
		}
	}
}
