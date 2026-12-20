using System.Collections.Generic;
using Terra.Core;

namespace Terra.Style;

public static class ColorVisionSim
{
	private static readonly double[,] MachadoProtan = new double[3, 3]
	{
		{ 0.152286, 1.052583, -0.204868 },
		{ 0.114503, 0.786281, 0.099216 },
		{ -0.003882, -0.048116, 1.051998 }
	};

	private static readonly double[,] MachadoDeutan = new double[3, 3]
	{
		{ 0.367322, 0.860646, -0.227968 },
		{ 0.280085, 0.672501, 0.047413 },
		{ -0.01182, 0.04294, 0.968881 }
	};

	private static readonly double[,] MachadoTritan = new double[3, 3]
	{
		{ 1.255528, -0.076749, -0.178779 },
		{ -0.078411, 0.930809, 0.147602 },
		{ 0.004733, 0.691367, 0.3039 }
	};

	private static readonly double[,] VienotProtan = new double[3, 3]
	{
		{ 0.11238, 0.88762, 0.0 },
		{ 0.11238, 0.88762, 0.0 },
		{ 0.00401, -0.00401, 1.0 }
	};

	private static readonly double[,] VienotDeutan = new double[3, 3]
	{
		{ 0.29275, 0.70725, 0.0 },
		{ 0.29275, 0.70725, 0.0 },
		{ -0.02234, 0.02234, 1.0 }
	};

	private static readonly double[,] VienotTritan = new double[3, 3]
	{
		{ 1.0, 0.15236, -0.15236 },
		{ 0.0, 0.86717, 0.13283 },
		{ 0.0, 0.12781, 0.87219 }
	};

	public static IEnumerable<Deficiency> All { get; } = new Deficiency[5]
	{
		Deficiency.Protanopia,
		Deficiency.Deuteranopia,
		Deficiency.Tritanopia,
		Deficiency.Achromatopsia,
		Deficiency.Grayscale
	};


	public static bool TryParse(string name, out Deficiency d)
	{
		d = Deficiency.None;
		switch ((name ?? "").Trim().ToLowerInvariant())
		{
		case "none":
		case "normal":
		case "off":
		case "":
			return true;
		case "protan":
		case "protanopia":
		case "protanomaly":
			d = Deficiency.Protanopia;
			return true;
		case "deutan":
		case "deuteranopia":
		case "deuteranomaly":
			d = Deficiency.Deuteranopia;
			return true;
		case "tritan":
		case "tritanopia":
		case "tritanomaly":
			d = Deficiency.Tritanopia;
			return true;
		case "monochromacy":
		case "achromatopsia":
			d = Deficiency.Achromatopsia;
			return true;
		case "gray":
		case "grey":
		case "grayscale":
		case "greyscale":
			d = Deficiency.Grayscale;
			return true;
		default:
			return false;
		}
	}

	public static string Name(Deficiency d)
	{
		if (d == Deficiency.None)
		{
			return "off";
		}
		return d.ToString().ToLowerInvariant();
	}

	public static double[,]? Matrix(Deficiency d, CvdModel model = CvdModel.Machado2009)
	{
		return d switch
		{
			Deficiency.Protanopia => (model == CvdModel.Machado2009) ? MachadoProtan : VienotProtan, 
			Deficiency.Deuteranopia => (model == CvdModel.Machado2009) ? MachadoDeutan : VienotDeutan, 
			Deficiency.Tritanopia => (model == CvdModel.Machado2009) ? MachadoTritan : VienotTritan, 
			_ => null, 
		};
	}

	public static Rgb Simulate(Rgb c, Deficiency d, double severity = 1.0, CvdModel model = CvdModel.Machado2009)
	{
		if (d == Deficiency.None)
		{
			return c;
		}
		var (num, num2, num3) = ColorSpaces.ToLinear(c);
		if (d == Deficiency.Achromatopsia || d == Deficiency.Grayscale)
		{
			double num4 = 0.2126729 * num + 0.7151522 * num2 + 0.072175 * num3;
			double num5 = Compat.Clamp(severity, 0.0, 1.0);
			return ColorSpaces.FromLinear(num + (num4 - num) * num5, num2 + (num4 - num2) * num5, num3 + (num4 - num3) * num5);
		}
		double[,] array = Matrix(d, model);
		double num6 = Compat.Clamp(severity, 0.0, 1.0);
		double[] array2 = new double[3] { num, num2, num3 };
		double[] array3 = new double[3];
		for (int i = 0; i < 3; i++)
		{
			double num7 = array[i, 0] * array2[0] + array[i, 1] * array2[1] + array[i, 2] * array2[2];
			array3[i] = array2[i] + (num7 - array2[i]) * num6;
		}
		return ColorSpaces.FromLinear(array3[0], array3[1], array3[2]);
	}
}
