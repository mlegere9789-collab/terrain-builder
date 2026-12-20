namespace Terra.Geodesy;

public static class AxisMapping
{
	public static bool NeedsSwap(string dirs)
	{
		if (dirs.Length >= 2 && dirs[0] == 'N')
		{
			return dirs[1] == 'E';
		}
		return false;
	}

	public static void ToEN(string dirs, double v1, double v2, out double e, out double n)
	{
		e = (n = 0.0);
		Set(dirs[0], v1, ref e, ref n);
		Set(dirs[1], v2, ref e, ref n);
	}

	private static void Set(char d, double v, ref double e, ref double n)
	{
		switch (d)
		{
		case 'E':
			e = v;
			break;
		case 'W':
			e = 0.0 - v;
			break;
		case 'N':
			n = v;
			break;
		case 'S':
			n = 0.0 - v;
			break;
		}
	}

	public static void FromEN(string dirs, double e, double n, out double v1, out double v2)
	{
		v1 = Get(dirs[0], e, n);
		v2 = Get(dirs[1], e, n);
	}

	private static double Get(char d, double e, double n)
	{
		return d switch
		{
			'E' => e, 
			'W' => 0.0 - e, 
			'N' => n, 
			_ => 0.0 - n, 
		};
	}
}
