using System;
using System.Globalization;
using System.IO;
using Terra.Geodesy;

// usage: SweepProbe points.txt out.txt        points.txt lines: "<epsg code> <lon> <lat>" (WGS 84, degrees)
// out.txt lines: "<code> OK <x> <y> <lon back> <lat back> <accuracy m or nan>" or "<code> ERR <message>"
internal static class Program
{
	private static void Main(string[] args)
	{
		CultureInfo inv = CultureInfo.InvariantCulture;
		using StreamWriter w = new StreamWriter(args[1]);
		using StreamReader r = new StreamReader(args[0]);
		string lastCode = null;
		CrsTransformer t = null;
		string err = null;
		string line;
		while ((line = r.ReadLine()) != null)
		{
			string[] f = line.Split(' ');
			string code = f[0];
			double lon = double.Parse(f[1], inv);
			double lat = double.Parse(f[2], inv);
			if (code != lastCode)
			{
				lastCode = code;
				t = null;
				err = null;
				try
				{
					t = CrsTransformer.Create("EPSG:4326", "EPSG:" + code, new TransformOptions { AllowBallpark = true });
				}
				catch (Exception e)
				{
					err = e.Message.Replace('\n', ' ');
				}
			}
			if (t == null)
			{
				w.WriteLine(code + " ERR " + err);
				continue;
			}
			try
			{
				var (x, y, _) = t.Transform(lon, lat);
				var (lon2, lat2, _) = t.Inverse.Transform(x, y);
				double acc = t.AccuracyAt(lon, lat);
				w.WriteLine(string.Join(" ", code, "OK", x.ToString("R", inv), y.ToString("R", inv), lon2.ToString("R", inv), lat2.ToString("R", inv), double.IsNaN(acc) ? "nan" : acc.ToString("R", inv)));
			}
			catch (Exception e)
			{
				w.WriteLine(code + " ERR " + e.Message.Replace('\n', ' '));
			}
		}
	}
}
