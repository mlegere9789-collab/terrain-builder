using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Core;

internal static class PhotoCli
{
	private static string[] Vals(string[] a, string name)
	{
		List<string> list = new List<string>();
		for (int i = 0; i + 1 < a.Length; i++)
		{
			if (a[i] == name)
			{
				list.Add(a[i + 1]);
			}
		}
		return list.ToArray();
	}

	private static string? One(string[] a, string name)
	{
		return Vals(a, name).LastOrDefault();
	}

	private static double[] Nums(string s, int expect, string opt)
	{
		double result;
		double[] array = (from x in s.Split(',')
			select (!double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out result)) ? double.NaN : result).ToArray();
		if (array.Length != expect || array.Any(double.IsNaN))
		{
			throw new TerraException(Messages.E201($"{opt} {s}: {expect} comma-separated numbers expected"));
		}
		return array;
	}

	private static T Enum<T>(string s, string opt) where T : struct
	{
		if (!System.Enum.TryParse<T>(s, ignoreCase: true, out var result))
		{
			throw new TerraException(Messages.E201(opt + " " + s + ": unknown value"));
		}
		return result;
	}

	public static void Apply(Job job, string[] a)
	{
		JobImage jobImage = null;
		CameraSpec c = null;
		for (int i = 0; i < a.Length; i++)
		{
			string text = a[i];
			string text2 = ((i + 1 < a.Length) ? a[i + 1] : null);
			switch (text)
			{
			case "--photo":
				jobImage = new JobImage
				{
					Path = Path.GetFullPath(text2 ?? throw new TerraException(Messages.E201("--photo needs a file")))
				};
				c = null;
				job.Images.Add(jobImage);
				i++;
				break;
			case "--camera-photo":
			{
				JobImage obj = new JobImage
				{
					Path = Path.GetFullPath(text2 ?? throw new TerraException(Messages.E201("--camera-photo needs a file"))),
					Role = "Camera"
				};
				c = (obj.Camera = new CameraSpec());
				jobImage = obj;
				job.Images.Add(jobImage);
				i++;
				break;
			}
			case "--photo-bounds":
				Need(jobImage, text).Bounds = Nums(text2, 4, text);
				i++;
				break;
			case "--photo-gcp":
			{
				double[] array3 = Nums(text2, 4, text);
				JobImage jobImage2 = Need(jobImage, text);
				(jobImage2.Gcps ?? (jobImage2.Gcps = new List<GcpSpec>())).Add(new GcpSpec
				{
					Col = array3[0],
					Row = array3[1],
					X = array3[2],
					Y = array3[3]
				});
				i++;
				break;
			}
			case "--photo-gcp-model":
				Need(jobImage, text).GcpModel = text2;
				i++;
				break;
			case "--photo-fit":
				Need(jobImage, text).FitToArea = true;
				break;
			case "--photo-crs":
				Need(jobImage, text).Crs = text2;
				i++;
				break;
			case "--photo-nodata":
			{
				double[] source = Nums(text2, 3, text);
				Need(jobImage, text).NoDataColor = source.Select((double x) => (int)x).ToArray();
				i++;
				break;
			}
			case "--camera-focal-px":
				Cam(c, text).FocalPx = Nums(text2, 1, text)[0];
				i++;
				break;
			case "--camera-focal-mm":
				Cam(c, text).FocalMm = Nums(text2, 1, text)[0];
				i++;
				break;
			case "--camera-sensor-mm":
				Cam(c, text).SensorWidthMm = Nums(text2, 1, text)[0];
				i++;
				break;
			case "--camera-pos":
				Cam(c, text).Position = Nums(text2, 3, text);
				i++;
				break;
			case "--camera-ypr":
			{
				double[] array2 = Nums(text2, 3, text);
				CameraSpec cameraSpec = Cam(c, text);
				cameraSpec.YawDeg = array2[0];
				cameraSpec.PitchDeg = array2[1];
				cameraSpec.RollDeg = array2[2];
				i++;
				break;
			}
			case "--camera-gcp":
			{
				double[] array = Nums(text2, 5, text);
				Cam(c, text).Gcps.Add(new GcpSpec
				{
					Col = array[0],
					Row = array[1],
					X = array[2],
					Y = array[3],
					Z = array[4]
				});
				i++;
				break;
			}
			case "--photo-mode":
				job.Texture.Mode = Enum<PhotoMode>(text2, text);
				i++;
				break;
			case "--photo-opacity":
				job.Texture.Opacity = Nums(text2, 1, text)[0];
				i++;
				break;
			case "--photo-overlap":
			{
				TextureOptions texture3 = job.Texture;
				string text3 = text2.ToLowerInvariant();
				OverlapPolicy overlap = ((!(text3 == "first")) ? ((text3 == "last") ? OverlapPolicy.LastWins : Enum<OverlapPolicy>(text2, text)) : OverlapPolicy.FirstWins);
				texture3.Overlap = overlap;
				i++;
				break;
			}
			case "--photo-feather":
				job.Texture.FeatherPixels = Nums(text2, 1, text)[0];
				i++;
				break;
			case "--photo-uncovered":
			{
				TextureOptions texture2 = job.Texture;
				UncoveredPolicy uncovered = ((!(text2.ToLowerInvariant() == "elevation")) ? Enum<UncoveredPolicy>(text2, text) : UncoveredPolicy.ElevationColors);
				texture2.Uncovered = uncovered;
				i++;
				break;
			}
			case "--texture-pixel":
				job.Texture.TexturePixelSize = Nums(text2, 1, text)[0];
				i++;
				break;
			case "--texture-max":
				job.Texture.MaxTextureSize = (int)Nums(text2, 1, text)[0];
				i++;
				break;
			case "--texture-format":
				job.Texture.TextureFormat = text2;
				i++;
				break;
			case "--texture-jpeg-quality":
				job.Texture.JpegQuality = (int)Nums(text2, 1, text)[0];
				i++;
				break;
			case "--texture-output":
			{
				TextureOptions texture = job.Texture;
				TextureOutput output = ((text2.ToLowerInvariant() == "source") ? TextureOutput.SourceImage : Enum<TextureOutput>(text2, text));
				texture.Output = output;
				i++;
				break;
			}
			case "--no-photo-hillshade":
				job.Texture.ModulateHillshade = false;
				break;
			case "--ign-imagery":
				job.Texture.IgnImagery = true;
				break;
			case "--imagery-resolution":
				job.Texture.ImageryResolution = Nums(text2, 1, text)[0];
				i++;
				break;
			case "--imagery-layer":
				job.Texture.ImageryLayer = text2 ?? throw new TerraException(Messages.E201("--imagery-layer needs a layer name"));
				i++;
				break;
			case "--imagery-offline":
				job.Texture.ImageryOffline = true;
				break;
			case "--imagery-cache":
				job.Texture.ImageryCacheDir = Path.GetFullPath(text2 ?? throw new TerraException(Messages.E201("--imagery-cache needs a folder")));
				i++;
				break;
			case "--imagery-service":
				job.Texture.ImageryService = text2 ?? throw new TerraException(Messages.E201("--imagery-service needs an https address"));
				i++;
				break;
			}
		}
	}

	private static JobImage Need(JobImage? j, string opt)
	{
		return j ?? throw new TerraException(Messages.E201(opt + " must follow --photo"));
	}

	private static CameraSpec Cam(CameraSpec? c, string opt)
	{
		return c ?? throw new TerraException(Messages.E201(opt + " must follow --camera-photo"));
	}
}
