using System.Globalization;

namespace Terra.Core;

public sealed class RedetailRegion
{
	public string Name { get; set; } = "region";


	public Aoi? Region { get; set; }

	public double FineError { get; set; } = 0.01;


	public static RedetailRegion Rect(string name, double xmin, double ymin, double xmax, double ymax, double e)
	{
		return new RedetailRegion
		{
			Name = name,
			Region = Aoi.Rect(xmin, ymin, xmax, ymax, name),
			FineError = e
		};
	}

	public static RedetailRegion Circle(string name, double cx, double cy, double r, double e)
	{
		return new RedetailRegion
		{
			Name = name,
			Region = Aoi.Circle(cx, cy, r, name),
			FineError = e
		};
	}

	public static RedetailRegion Polygon(string name, double[] xy, double e)
	{
		return new RedetailRegion
		{
			Name = name,
			Region = Aoi.Polygon(xy, name),
			FineError = e
		};
	}

	public static RedetailRegion From(Aoi shape, string name, double e)
	{
		switch (shape.Shape)
		{
		case AoiShape.Circle:
			return Circle(name, shape.CenterX, shape.CenterY, shape.Radius, e);
		case AoiShape.Polygon:
			if (shape.PolygonXY != null)
			{
				return Polygon(name, shape.PolygonXY, e);
			}
			break;
		}
		return Rect(name, shape.XMin, shape.YMin, shape.XMax, shape.YMax, e);
	}

	public Aoi ToAoi()
	{
		return Region ?? throw new TerraException(TinMessages.E186("region '" + Name + "' has no shape"));
	}

	public override string ToString()
	{
		// the shape word and the number follow the language of the run (French: "polygone", "e = 0,5 m"); the English text is the one 1.0.0 printed
		string shape = Region == null ? Bi.T("no shape", "sans forme") : (Region.Shape == AoiShape.Polygon ? Bi.T("polygon", "polygone") : Region.Shape == AoiShape.Circle ? Bi.T("circle", "cercle") : Bi.T("rectangle", "rectangle"));
		string e = FineError.ToString("R", Localization.French ? FrFormat.Culture : CultureInfo.InvariantCulture);
		return $"{Name}: {shape}, e = {e} m";
	}
}
